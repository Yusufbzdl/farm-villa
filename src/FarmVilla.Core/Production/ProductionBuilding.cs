using FarmVilla.Core.Inventory;
using FarmVilla.Data.Models;

namespace FarmVilla.Core.Production;

public enum ProductionStatus
{
    Idle,
    Running,
    MissingInput,
    QueueFullOrBusy,
    OutputWarehouseFull,
    Disconnected
}

public sealed class ProductionJob
{
    public required RecipeDefinition Recipe { get; init; }
    public double ElapsedSeconds { get; set; }
    public bool IsCompleted => ElapsedSeconds >= Recipe.DurationSeconds;
    public bool OutputDelivered { get; set; }
}

public sealed class ProductionBuilding
{
    private readonly List<ProductionJob> _queue = new();

    public required BuildingDefinition Definition { get; init; }
    public int Level { get; private set; } = 1;
    public int EffectiveMaxQueueSlots => Definition.MaxQueueSlots + (Level - 1);
    public double SpeedMultiplier => 1.0 + (Level - 1) * 0.25;
    public bool HasRoadAndWaterConnection { get; set; } = true;
    public ProductionStatus LastStatus { get; private set; } = ProductionStatus.Idle;
    public int LastCompletedXp { get; private set; }
    public IReadOnlyList<ProductionJob> Queue => _queue;

    public bool CanUpgrade => Level < Definition.MaxLevel;
    public int NextUpgradeCostGold => Level * 120;

    public bool TryUpgrade(Economy.PlayerProgression progression)
    {
        if (!CanUpgrade) return false;
        if (!progression.TrySpendGold(NextUpgradeCostGold)) return false;
        Level++;
        return true;
    }

    public void RestoreLevel(int level)
    {
        Level = Math.Clamp(level, 1, Math.Max(1, Definition.MaxLevel));
    }

    public void RestoreQueueJob(RecipeDefinition recipe, double elapsedSeconds)
    {
        if (!recipe.BuildingId.Equals(Definition.Id, StringComparison.OrdinalIgnoreCase))
            return;
        if (_queue.Count >= EffectiveMaxQueueSlots)
            return;
        _queue.Add(new ProductionJob
        {
            Recipe = recipe,
            ElapsedSeconds = Math.Clamp(elapsedSeconds, 0, recipe.DurationSeconds)
        });
        LastStatus = ProductionStatus.Running;
    }

    public string GetReadableStatusMessage() => LastStatus switch
    {
        ProductionStatus.MissingInput => "Ambarda yeterli girdi yok",
        ProductionStatus.QueueFullOrBusy => "Sıra dolu / yapı meşgul",
        ProductionStatus.OutputWarehouseFull => "Ambar dolu; çıktı korunuyor",
        ProductionStatus.Disconnected => "Su veya yol bağlantısı yok",
        ProductionStatus.Running => "Üretim devam ediyor",
        _ => "Hazır"
    };

    public bool TryEnqueue(RecipeDefinition recipe, Warehouse warehouse)
    {
        if (!HasRoadAndWaterConnection)
        {
            LastStatus = ProductionStatus.Disconnected;
            return false;
        }

        if (_queue.Count >= EffectiveMaxQueueSlots)
        {
            LastStatus = ProductionStatus.QueueFullOrBusy;
            return false;
        }

        // Verify all ingredients exist in Warehouse before consuming any
        foreach (var input in recipe.Inputs)
        {
            if (warehouse.GetQuantity(input.ItemId) < input.Quantity)
            {
                LastStatus = ProductionStatus.MissingInput;
                return false;
            }
        }

        foreach (var input in recipe.Inputs)
        {
            warehouse.TryConsume(input.ItemId, input.Quantity);
        }

        _queue.Add(new ProductionJob { Recipe = recipe });
        LastStatus = ProductionStatus.Running;
        return true;
    }

    public int Tick(double deltaSeconds, Warehouse warehouse)
    {
        LastCompletedXp = 0;
        if (!HasRoadAndWaterConnection)
        {
            LastStatus = ProductionStatus.Disconnected;
            return 0;
        }

        if (_queue.Count == 0)
        {
            LastStatus = ProductionStatus.Idle;
            return 0;
        }

        var remainingScaled = Math.Max(0, deltaSeconds) * SpeedMultiplier;
        var deliveredCount = 0;

        while (_queue.Count > 0)
        {
            var head = _queue[0];
            if (!head.IsCompleted && remainingScaled > 0)
            {
                var needed = head.Recipe.DurationSeconds - head.ElapsedSeconds;
                var used = Math.Min(needed, remainingScaled);
                head.ElapsedSeconds += used;
                remainingScaled -= used;
            }

            if (!head.IsCompleted)
                break;

            var result = warehouse.TryAddAll(head.Recipe.OutputItemId, head.Recipe.OutputQuantity);
            if (!result.Success)
            {
                // Safe pause: output is never lost when Warehouse is full
                LastStatus = ProductionStatus.OutputWarehouseFull;
                return deliveredCount;
            }

            head.OutputDelivered = true;
            LastCompletedXp += head.Recipe.XpReward;
            _queue.RemoveAt(0);
            deliveredCount++;
        }

        LastStatus = _queue.Count > 0 ? ProductionStatus.Running : ProductionStatus.Idle;
        return deliveredCount;
    }
}
