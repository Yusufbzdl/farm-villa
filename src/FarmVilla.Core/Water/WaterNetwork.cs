namespace FarmVilla.Core.Water;

public enum WaterNodeKind
{
    Source,
    Reservoir,
    Channel,
    Valve,
    Pump,
    PlotEndpoint
}

public enum WaterIndicatorColor
{
    Blue,   // Sufficient water & active connection
    Yellow, // Low capacity, slow flow, or approaching moisture loss
    Red     // Disconnected, broken, closed valve, or elevation blocked
}

public sealed class WaterNode
{
    public required string Id { get; init; }
    public required WaterNodeKind Kind { get; init; }
    public int Elevation { get; init; }
    public double Capacity { get; init; }
    public double StoredWater { get; set; }
    public bool IsValveOpen { get; set; } = true;
    public bool IsBroken { get; set; }
    public int PumpMaxLift { get; init; } = 2;
    public List<string> ConnectedTo { get; } = new();
}

public sealed record WaterReachabilityResult(
    bool HasWaterAccess,
    WaterIndicatorColor Indicator,
    double AvailableFlowPerMinute,
    string Reason);

public sealed class WaterNetwork
{
    private readonly Dictionary<string, WaterNode> _nodes = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, WaterNode> Nodes => _nodes;

    public void AddNode(WaterNode node) => _nodes[node.Id] = node;

    public void Connect(string fromNodeId, string toNodeId)
    {
        if (!_nodes.TryGetValue(fromNodeId, out var from) || !_nodes.ContainsKey(toNodeId))
            return;
        if (!from.ConnectedTo.Contains(toNodeId))
            from.ConnectedTo.Add(toNodeId);
    }

    public void Disconnect(string fromNodeId, string toNodeId)
    {
        if (_nodes.TryGetValue(fromNodeId, out var from))
            from.ConnectedTo.Remove(toNodeId);
    }

    public WaterReachabilityResult EvaluateTarget(string targetNodeId)
    {
        if (!_nodes.TryGetValue(targetNodeId, out var target))
            return new WaterReachabilityResult(false, WaterIndicatorColor.Red, 0, "Hedef su düğümü bulunamadı.");

        // BFS from all active Sources / non-empty Reservoirs
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<(string NodeId, double FlowRatio, bool HadLowCapacity, string? BlockReason)>();

        foreach (var node in _nodes.Values)
        {
            if (node.IsBroken) continue;

            if (node.Kind == WaterNodeKind.Source)
            {
                visited.Add(node.Id);
                queue.Enqueue((node.Id, 1.0, false, null));
            }
            else if (node.Kind == WaterNodeKind.Reservoir && node.StoredWater > 0.01)
            {
                var lowCap = node.Capacity > 0 && (node.StoredWater / node.Capacity) < 0.25;
                visited.Add(node.Id);
                queue.Enqueue((node.Id, lowCap ? 0.5 : 1.0, lowCap, null));
            }
        }

        string? lastFailure = "Su kaynağına veya rezervuara bağlantı yok.";

        while (queue.Count > 0)
        {
            var (currentId, flowRatio, lowCap, _) = queue.Dequeue();
            var current = _nodes[currentId];

            if (currentId.Equals(targetNodeId, StringComparison.OrdinalIgnoreCase))
            {
                var indicator = lowCap ? WaterIndicatorColor.Yellow : WaterIndicatorColor.Blue;
                var reason = lowCap ? "Düşük rezervuar kapasitesi veya yavaş akış." : "Yeterli su ve aktif bağlantı.";
                return new WaterReachabilityResult(true, indicator, 10.0 * flowRatio, reason);
            }

            if (current.Kind == WaterNodeKind.Valve && !current.IsValveOpen)
            {
                lastFailure = $"Vana ({current.Id}) kapalı.";
                continue;
            }

            if (current.Kind == WaterNodeKind.Reservoir && current.StoredWater <= 0.01)
            {
                lastFailure = $"Rezervuar ({current.Id}) boş.";
                continue;
            }

            foreach (var nextId in current.ConnectedTo)
            {
                if (!_nodes.TryGetValue(nextId, out var next)) continue;
                if (next.IsBroken)
                {
                    lastFailure = $"Arızalı hat ({next.Id}).";
                    continue;
                }

                // Elevation check: water flows downhill or level unless current is a working Pump
                var elevationDiff = next.Elevation - current.Elevation;
                if (elevationDiff > 0)
                {
                    if (current.Kind != WaterNodeKind.Pump || elevationDiff > current.PumpMaxLift)
                    {
                        lastFailure = $"Yükselti farkı nedeniyle su ({current.Id} -> {next.Id}) ulaşmıyor.";
                        continue;
                    }
                }

                var nextLowCap = lowCap || (next.Kind == WaterNodeKind.Reservoir && next.Capacity > 0 && (next.StoredWater / next.Capacity) < 0.25);
                var nextFlow = nextLowCap ? Math.Min(flowRatio, 0.5) : flowRatio;

                if (visited.Add(next.Id))
                {
                    queue.Enqueue((next.Id, nextFlow, nextLowCap, null));
                }
            }
        }

        return new WaterReachabilityResult(false, WaterIndicatorColor.Red, 0, lastFailure);
    }

    /// <summary>
    /// Updates reservoir stored volume from well/creek inflow minus connected plot demand.
    /// Ensures healthy starter wells keep baseline starter plots supplied rather than starving at zero.
    /// </summary>
    public double StepReservoirBalance(string reservoirId, int activeConnectedPlots, double sourceInflowPerSecond, double deltaSeconds)
    {
        if (!_nodes.TryGetValue(reservoirId, out var res) || res.Kind != WaterNodeKind.Reservoir || deltaSeconds <= 0)
            return 0;

        var demandPerSecond = Math.Max(0, activeConnectedPlots) * 0.08;
        res.StoredWater = Math.Clamp(res.StoredWater + (sourceInflowPerSecond - demandPerSecond) * deltaSeconds, 0, res.Capacity);
        return res.StoredWater;
    }
}
