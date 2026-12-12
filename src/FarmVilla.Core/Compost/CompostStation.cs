using FarmVilla.Core.Inventory;
using FarmVilla.Data.Models;

namespace FarmVilla.Core.Compost;

public sealed class CompostStation
{
    public int Capacity { get; private set; } = 10;
    public int ActiveBatches { get; private set; }
    public double BatchElapsedSeconds { get; private set; }
    public double BatchDurationSeconds { get; init; } = 30;
    public int ReadyStandardCompost { get; private set; }

    public bool TryStartStandardBatch(Warehouse warehouse, int wasteCost = 2)
    {
        if (ActiveBatches + ReadyStandardCompost >= Capacity) return false;
        if (!warehouse.TryConsume("animal_waste", wasteCost)) return false;

        ActiveBatches++;
        return true;
    }

    public void Tick(double deltaSeconds)
    {
        if (ActiveBatches <= 0 || deltaSeconds <= 0) return;

        BatchElapsedSeconds += deltaSeconds;
        while (ActiveBatches > 0 && BatchElapsedSeconds >= BatchDurationSeconds)
        {
            BatchElapsedSeconds -= BatchDurationSeconds;
            ActiveBatches--;
            ReadyStandardCompost++;
        }
    }

    public bool TryCollectToWarehouse(Warehouse warehouse)
    {
        if (ReadyStandardCompost <= 0) return false;
        if (!warehouse.CanFitAll(ReadyStandardCompost)) return false;

        warehouse.TryAddAll("compost_standard", ReadyStandardCompost);
        ReadyStandardCompost = 0;
        return true;
    }

    public bool TryCraftEnrichedCompost(Warehouse warehouse)
    {
        if (!warehouse.TryConsume("compost_standard", 1)) return false;
        if (!warehouse.TryConsume("wheat", 1))
        {
            warehouse.TryAddAll("compost_standard", 1);
            return false;
        }
        warehouse.TryAddAll("compost_enriched", 1);
        return true;
    }

    public bool TryCraftGoldCompost(Warehouse warehouse)
    {
        if (!warehouse.TryConsume("compost_enriched", 1)) return false;
        if (!warehouse.TryConsume("honey", 1) && !warehouse.TryConsume("truffle_byproduct", 1))
        {
            warehouse.TryAddAll("compost_enriched", 1);
            return false;
        }
        warehouse.TryAddAll("compost_gold", 1);
        return true;
    }

    public void RestoreState(int activeBatches, int readyStandard, double batchElapsedSeconds = 0)
    {
        ActiveBatches = Math.Clamp(activeBatches, 0, Capacity);
        ReadyStandardCompost = Math.Clamp(readyStandard, 0, Capacity);
        BatchElapsedSeconds = ActiveBatches > 0
            ? Math.Clamp(batchElapsedSeconds, 0, BatchDurationSeconds)
            : 0;
    }

    public static double GetCappedGrowthBonus(CompostTierDefinition tier) =>
        Math.Min(tier.GrowthSpeedBonusRatio, tier.MaxCapRatio);

    public static double GetCappedYieldBonus(CompostTierDefinition tier) =>
        Math.Min(tier.YieldBonusRatio, tier.MaxCapRatio);
}
