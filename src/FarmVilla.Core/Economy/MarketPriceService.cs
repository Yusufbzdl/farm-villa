using FarmVilla.Data.Models;

namespace FarmVilla.Core.Economy;

/// <summary>
/// Controlled market demand multipliers (bounded between 0.85x and 1.30x)
/// matching GDD Section 10 ("Ürünlerin piyasa değerinde kontrollü değişimler").
/// </summary>
public static class MarketPriceService
{
    public static double GetDemandMultiplier(string itemId, string season, int rotationTick)
    {
        var hash = Math.Abs(StringComparer.OrdinalIgnoreCase.GetHashCode($"{itemId}:{season}:{rotationTick}"));
        var step = hash % 10; // 0..9
        return step switch
        {
            0 => 0.85,
            1 => 0.90,
            7 => 1.15,
            8 => 1.25,
            9 => 1.30,
            _ => 1.00
        };
    }

    public static int GetAdjustedSellPrice(ItemDefinition item, string season, int rotationTick)
    {
        var mult = GetDemandMultiplier(item.Id, season, rotationTick);
        return Math.Max(1, (int)Math.Round(item.BaseSellGold * mult));
    }
}
