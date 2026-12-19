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
        // StringComparer.GetHashCode is intentionally randomized between processes. A
        // save loaded in another session could therefore show different market prices
        // for the same rotation. Use a small stable, case-insensitive hash instead.
        var hash = 2166136261u;
        AddToHash(itemId, ref hash);
        AddToHash(season, ref hash);
        AddToHash(rotationTick.ToString(System.Globalization.CultureInfo.InvariantCulture), ref hash);
        var step = (int)(hash % 10); // 0..9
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

    private static void AddToHash(string value, ref uint hash)
    {
        foreach (var character in value)
        {
            hash ^= char.ToUpperInvariant(character);
            hash *= 16777619u;
        }

        // Keep field boundaries distinct without relying on separator characters in IDs.
        hash ^= 0xFFu;
        hash *= 16777619u;
    }
}
