using FarmVilla.Core.Inventory;
using FarmVilla.Data.Models;

namespace FarmVilla.Core.Economy;

public sealed record FestivalMilestone(int Tier, string Title, int RequiredPoints, int RewardGold, int RewardDiamonds, bool GrantsGoldCompost);

public sealed class FestivalProgress
{
    public string EventName { get; init; } = "Hasat Festivali";
    public int EventPoints { get; private set; }
    private readonly HashSet<int> _claimedTiers = new();

    public static IReadOnlyList<FestivalMilestone> Milestones { get; } = new[]
    {
        new FestivalMilestone(1, "Bronz Sepet", 30, 50, 2, false),
        new FestivalMilestone(2, "Gümüş Hasat", 80, 120, 4, false),
        new FestivalMilestone(3, "Altın Vadi", 150, 220, 6, true)
    };

    public IReadOnlyCollection<int> ClaimedTiers => _claimedTiers;

    public void AddPoints(int points)
    {
        if (points > 0) EventPoints += points;
    }

    public bool CanClaimTier(int tier)
    {
        var m = Milestones.FirstOrDefault(x => x.Tier == tier);
        return m is not null && !_claimedTiers.Contains(tier) && EventPoints >= m.RequiredPoints;
    }

    public bool TryClaimTier(
        int tier,
        PlayerProgression progression,
        Warehouse warehouse,
        Func<string, bool> tryClaimIdempotent)
    {
        if (!CanClaimTier(tier)) return false;
        var m = Milestones.First(x => x.Tier == tier);
        if (!tryClaimIdempotent($"festival_tier_{tier}")) return false;

        _claimedTiers.Add(tier);
        if (m.RewardGold > 0) progression.AddGold(m.RewardGold);
        if (m.RewardDiamonds > 0) progression.AddDiamonds(m.RewardDiamonds);
        if (m.GrantsGoldCompost) warehouse.TryAddAll("compost_gold", 1);
        return true;
    }

    public void Restore(int points, IEnumerable<int> claimedTiers)
    {
        EventPoints = Math.Max(0, points);
        foreach (var t in claimedTiers) _claimedTiers.Add(t);
    }
}
