using FarmVilla.Data.Models;

namespace FarmVilla.Core.Economy;

public static class RegionService
{
    public static bool CanUnlock(
        RegionDefinition region,
        PlayerProgression progression,
        ISet<string> unlockedRegionIds,
        out string? reason)
    {
        if (unlockedRegionIds.Contains(region.Id))
        {
            reason = "Bu bölge zaten açık.";
            return false;
        }
        if (progression.Level < region.UnlockLevel)
        {
            reason = $"Seviye {region.UnlockLevel} gerekir.";
            return false;
        }
        if (progression.Gold < region.UnlockCostGold)
        {
            reason = $"{region.UnlockCostGold} Altın gerekir.";
            return false;
        }
        reason = null;
        return true;
    }

    public static bool TryUnlock(
        RegionDefinition region,
        PlayerProgression progression,
        ISet<string> unlockedRegionIds,
        out string? reason)
    {
        if (!CanUnlock(region, progression, unlockedRegionIds, out reason))
            return false;

        if (region.UnlockCostGold > 0 && !progression.TrySpendGold(region.UnlockCostGold))
        {
            reason = $"{region.UnlockCostGold} Altın gerekir.";
            return false;
        }

        unlockedRegionIds.Add(region.Id);
        reason = null;
        return true;
    }
}
