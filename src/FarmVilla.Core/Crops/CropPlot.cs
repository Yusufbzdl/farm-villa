using FarmVilla.Core.Inventory;
using FarmVilla.Core.Water;
using FarmVilla.Data.Models;

namespace FarmVilla.Core.Crops;

public enum CropStage
{
    Empty,
    Planted,
    Sprout,
    Growing,
    ReadyToHarvest
}

public sealed record HarvestResult(bool Success, int HarvestedQuantity, string? Reason);

public sealed class CropPlot
{
    public required string Id { get; init; }
    public string? WaterNodeId { get; set; }
    public double Moisture { get; private set; } // 0..100
    public CropDefinition? ActiveCrop { get; private set; }
    public double GrowthElapsedSeconds { get; private set; }
    public CompostTierDefinition? AppliedCompost { get; private set; }

    public bool IsReadyToHarvest =>
        ActiveCrop is not null && GrowthElapsedSeconds >= EffectiveGrowthDurationSeconds;

    public double EffectiveGrowthDurationSeconds
    {
        get
        {
            if (ActiveCrop is null) return 0;
            var speedBonus = AppliedCompost is null
                ? 0
                : Math.Min(AppliedCompost.GrowthSpeedBonusRatio, AppliedCompost.MaxCapRatio);
            return ActiveCrop.GrowthDurationSeconds / (1.0 + speedBonus);
        }
    }

    public CropStage VisualStage
    {
        get
        {
            if (ActiveCrop is null) return CropStage.Empty;
            if (IsReadyToHarvest) return CropStage.ReadyToHarvest;
            var ratio = GrowthElapsedSeconds / Math.Max(0.01, EffectiveGrowthDurationSeconds);
            return ratio switch
            {
                < 0.25 => CropStage.Planted,
                < 0.65 => CropStage.Sprout,
                _ => CropStage.Growing
            };
        }
    }

    public bool TryPlant(CropDefinition crop)
    {
        if (ActiveCrop is not null) return false;
        ActiveCrop = crop;
        GrowthElapsedSeconds = 0;
        return true;
    }

    public void WaterManually(double amount = 40.0)
    {
        Moisture = Math.Clamp(Moisture + Math.Max(0, amount), 0, 100);
    }

    public bool TryApplyCompost(CompostTierDefinition compost)
    {
        if (ActiveCrop is null || AppliedCompost is not null) return false;
        AppliedCompost = compost;
        return true;
    }

    public void RestoreProgress(double moisture, double growthElapsedSeconds, CompostTierDefinition? compost)
    {
        Moisture = Math.Clamp(moisture, 0, 100);
        if (ActiveCrop is not null)
        {
            AppliedCompost = compost;
            GrowthElapsedSeconds = Math.Clamp(growthElapsedSeconds, 0, EffectiveGrowthDurationSeconds);
        }
    }

    public WaterIndicatorColor Tick(double deltaSeconds, WaterNetwork? network = null, string? currentSeason = null)
    {
        if (deltaSeconds <= 0) return WaterIndicatorColor.Yellow;

        var waterResult = (network is not null && !string.IsNullOrWhiteSpace(WaterNodeId))
            ? network.EvaluateTarget(WaterNodeId)
            : new WaterReachabilityResult(false, WaterIndicatorColor.Red, 0, "Manuel sulama gerekli.");

        // Moisture refills only when connected and receiving water
        if (waterResult.HasWaterAccess)
        {
            var refill = (waterResult.AvailableFlowPerMinute / 60.0) * deltaSeconds;
            Moisture = Math.Clamp(Moisture + refill, 0, 100);
        }

        if (ActiveCrop is not null && !IsReadyToHarvest)
        {
            // Moisture decays over time
            var drainPerSecond = Math.Max(0, ActiveCrop.WaterConsumptionPerMinute / 60.0);
            var drain = drainPerSecond * deltaSeconds;
            if (Moisture > 0)
            {
                var moistureAtStart = Moisture;
                var wateredSeconds = drainPerSecond > 0
                    ? Math.Min(deltaSeconds, moistureAtStart / drainPerSecond)
                    : deltaSeconds;
                var seasonMultiplier = (currentSeason is not null && ActiveCrop.PreferredSeasons.Contains(currentSeason, StringComparer.OrdinalIgnoreCase))
                    ? 1.15
                    : 1.0;

                GrowthElapsedSeconds = Math.Min(
                    EffectiveGrowthDurationSeconds,
                    GrowthElapsedSeconds + wateredSeconds * seasonMultiplier);

                Moisture = Math.Max(0, Moisture - drain);
            }
        }

        if (!waterResult.HasWaterAccess && Moisture > 25)
            return WaterIndicatorColor.Yellow;

        return waterResult.Indicator;
    }

    /// <summary>
    /// Harvests into Backpack. If Backpack is full, harvest pauses safely and crop is never deleted.
    /// </summary>
    public HarvestResult TryHarvest(Backpack backpack)
    {
        if (ActiveCrop is null || !IsReadyToHarvest)
            return new HarvestResult(false, 0, "Ürün henüz hasada hazır değil.");

        var yieldBonus = AppliedCompost is null
            ? 0
            : Math.Min(AppliedCompost.YieldBonusRatio, AppliedCompost.MaxCapRatio);
        var totalQty = ActiveCrop.HarvestQuantity + (int)Math.Floor(ActiveCrop.HarvestQuantity * yieldBonus);

        if (!backpack.CanFitAll(totalQty))
            return new HarvestResult(false, 0, "Sırt çantası dolu; hasat duraklatıldı ve ürün korundu.");

        var addResult = backpack.TryAddAll(ActiveCrop.HarvestItemId, totalQty);
        if (!addResult.Success)
            return new HarvestResult(false, 0, addResult.Reason);

        ActiveCrop = null;
        GrowthElapsedSeconds = 0;
        AppliedCompost = null;
        return new HarvestResult(true, totalQty, null);
    }
}
