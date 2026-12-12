namespace FarmVilla.Core.Social;

public sealed record PlayerLeaderboardProfile
{
    public required string PlayerId { get; init; }
    public required string DisplayName { get; init; }
    public int EarnedXp { get; init; }
    public int FarmValue { get; init; }
    public int LeaguePoints { get; init; }
    public int EventPoints { get; init; }
    // Tracked separately and MUST NEVER affect leaderboard ranking
    public int PremiumCurrencySpent { get; init; }
    public int DiamondsBalance { get; init; }
}

public static class LeaderboardService
{
    public static IReadOnlyList<PlayerLeaderboardProfile> RankByEarnedXp(IEnumerable<PlayerLeaderboardProfile> profiles) =>
        profiles.OrderByDescending(p => p.EarnedXp).ThenBy(p => p.PlayerId, StringComparer.Ordinal).ToList();

    public static IReadOnlyList<PlayerLeaderboardProfile> RankByFarmValue(IEnumerable<PlayerLeaderboardProfile> profiles) =>
        profiles.OrderByDescending(p => p.FarmValue).ThenBy(p => p.PlayerId, StringComparer.Ordinal).ToList();

    public static IReadOnlyList<PlayerLeaderboardProfile> RankByLeaguePoints(IEnumerable<PlayerLeaderboardProfile> profiles) =>
        profiles.OrderByDescending(p => p.LeaguePoints).ThenBy(p => p.PlayerId, StringComparer.Ordinal).ToList();

    public static int CalculateFarmValue(
        int earnedXp,
        int farmhouseLevel,
        int unlockedRegionCount,
        int totalBuildingLevels,
        int decorationCount,
        bool hasWaterPump)
    {
        return Math.Max(0,
            earnedXp
            + farmhouseLevel * 120
            + unlockedRegionCount * 150
            + totalBuildingLevels * 80
            + decorationCount * 35
            + (hasWaterPump ? 100 : 0));
    }
}

public sealed record FarmVisitSnapshot(
    string OwnerPlayerId,
    string OwnerName,
    int Level,
    int FarmValue,
    int LikesCount,
    bool IsReadOnly);

public enum StoreItemKind
{
    CosmeticSkin,
    Decoration,
    AvatarOutfit,
    BoundedConvenience,
    PayToWinMultiplier // Forbidden
}

public sealed record StoreItemDefinition(
    string Id,
    string DisplayName,
    StoreItemKind Kind,
    int DiamondPrice,
    double PermanentYieldMultiplier = 0,
    bool UnlocksBestAutomation = false,
    int BonusLeaguePoints = 0);

public static class StoreFairnessValidator
{
    public static bool IsAllowed(StoreItemDefinition item)
    {
        if (item.Kind == StoreItemKind.PayToWinMultiplier) return false;
        if (item.PermanentYieldMultiplier > 0) return false;
        if (item.UnlocksBestAutomation) return false;
        if (item.BonusLeaguePoints > 0) return false;
        return true;
    }
}
