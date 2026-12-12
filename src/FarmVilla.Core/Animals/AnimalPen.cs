using FarmVilla.Core.Economy;
using FarmVilla.Core.Inventory;
using FarmVilla.Data.Models;

namespace FarmVilla.Core.Animals;

public enum AnimalHealthState
{
    Happy,
    NeedsCareWarning,
    SlowedNoLoss
}

public sealed class AnimalPen
{
    public required string Id { get; init; }
    public required AnimalDefinition Definition { get; init; }

    public int AnimalCount { get; private set; } = 1;
    public int MaxAnimalCount => 4;
    public double Hunger { get; private set; } = 100;      // 0..100
    public double Cleanliness { get; private set; } = 100; // 0..100
    public double ProgressSeconds { get; private set; }
    public int PendingOutput { get; private set; }
    public int PendingWaste { get; private set; }

    public int RequiredFeedCount => Math.Max(1, Definition.FeedQuantity + (AnimalCount - 1));

    public AnimalHealthState State
    {
        get
        {
            if (Hunger >= 40 && Cleanliness >= 40) return AnimalHealthState.Happy;
            if (Hunger >= 15 && Cleanliness >= 15) return AnimalHealthState.NeedsCareWarning;
            return AnimalHealthState.SlowedNoLoss;
        }
    }

    public bool TryBuyExtraAnimal(PlayerProgression progression)
    {
        if (AnimalCount >= MaxAnimalCount) return false;
        if (!progression.TrySpendGold(Definition.PurchaseGold)) return false;
        AnimalCount++;
        return true;
    }

    public bool TryFeed(Warehouse warehouse)
    {
        if (!warehouse.TryConsume(Definition.FeedItemId, RequiredFeedCount))
            return false;

        Hunger = 100;
        return true;
    }

    public void Clean()
    {
        Cleanliness = 100;
    }

    public void RestoreState(double hunger, double cleanliness, double progressSeconds, int pendingOutput, int pendingWaste, int animalCount = 1)
    {
        AnimalCount = Math.Clamp(animalCount, 1, MaxAnimalCount);
        Hunger = Math.Clamp(hunger, 0, 100);
        Cleanliness = Math.Clamp(cleanliness, 0, 100);
        ProgressSeconds = Math.Max(0, progressSeconds);
        PendingOutput = Math.Max(0, pendingOutput);
        PendingWaste = Math.Max(0, pendingWaste);
    }

    /// <summary>
    /// Advances animal production. Neglect slows or pauses production safely — animals are never deleted.
    /// </summary>
    public void Tick(double deltaSeconds)
    {
        if (deltaSeconds <= 0) return;

        Hunger = Math.Max(0, Hunger - (deltaSeconds / 60.0) * 4.0);
        Cleanliness = Math.Max(0, Cleanliness - (deltaSeconds / 60.0) * 3.0);

        if (PendingOutput > 0) return; // Waiting to be collected

        var speedMultiplier = State switch
        {
            AnimalHealthState.Happy => 1.0,
            AnimalHealthState.NeedsCareWarning => 0.5,
            AnimalHealthState.SlowedNoLoss => 0.0,
            _ => 0.0
        };

        if (speedMultiplier <= 0) return;

        ProgressSeconds += deltaSeconds * speedMultiplier;
        if (ProgressSeconds >= Definition.ProductionIntervalSeconds)
        {
            ProgressSeconds = 0;
            PendingOutput += Definition.OutputQuantity * AnimalCount;
            PendingWaste += Definition.WasteOutputQuantity * AnimalCount;
        }
    }

    public bool TryCollect(Backpack backpack, out string? reason)
    {
        if (PendingOutput <= 0 && PendingWaste <= 0)
        {
            reason = "Toplanacak ürün yok.";
            return false;
        }

        var needed = PendingOutput + PendingWaste;
        if (!backpack.CanFitAll(needed))
        {
            reason = "Sırt çantası dolu; ürün korunuyor.";
            return false;
        }

        if (PendingOutput > 0)
            backpack.TryAddAll(Definition.OutputItemId, PendingOutput);
        if (PendingWaste > 0)
            backpack.TryAddAll("animal_waste", PendingWaste);

        PendingOutput = 0;
        PendingWaste = 0;
        reason = null;
        return true;
    }
}
