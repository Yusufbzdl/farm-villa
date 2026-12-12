using FarmVilla.Data.Models;

namespace FarmVilla.Core.Economy;

public sealed class FarmQuest
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public int TargetCount { get; init; }
    public int CurrentCount { get; set; }
    public int RewardGold { get; init; }
    public int RewardXp { get; init; }
    public bool IsClaimed { get; set; }

    public bool IsReadyToClaim => !IsClaimed && CurrentCount >= TargetCount;
}

public static class QuestService
{
    public static List<FarmQuest> CreateStarterQuests() => new()
    {
        new FarmQuest { Id = "q_harvest_3", Title = "İlk Hasatlar (3 Ürün Hasat Et)", TargetCount = 3, RewardGold = 45, RewardXp = 20 },
        new FarmQuest { Id = "q_canal_1", Title = "Su Mühendisi (1 Kanal Bağla)", TargetCount = 1, RewardGold = 40, RewardXp = 20 },
        new FarmQuest { Id = "q_order_1", Title = "Pazar Tüccarı (1 Sipariş Teslim Et)", TargetCount = 1, RewardGold = 60, RewardXp = 30 },
        new FarmQuest { Id = "q_decor_2", Title = "Çiftlik Mimarı (2 Dekor Yerleştir)", TargetCount = 2, RewardGold = 50, RewardXp = 25 },
        new FarmQuest { Id = "q_animals_3", Title = "Hayvan Dostu (3 Hayvansal Ürün Topla)", TargetCount = 3, RewardGold = 70, RewardXp = 35 },
        new FarmQuest { Id = "q_region_2", Title = "Vadi Kaşifi (2 Bölge Aç)", TargetCount = 2, RewardGold = 110, RewardXp = 50 }
    };

    public static void RecordProgress(IEnumerable<FarmQuest> quests, string questId, int delta = 1)
    {
        if (delta <= 0) return;
        foreach (var q in quests)
        {
            if (q.Id.Equals(questId, StringComparison.OrdinalIgnoreCase) && !q.IsClaimed)
            {
                q.CurrentCount = Math.Min(q.TargetCount, q.CurrentCount + delta);
            }
        }
    }

    public static bool TryClaimReward(
        FarmQuest quest,
        PlayerProgression progression,
        IReadOnlyList<LevelDefinition> levels,
        Func<string, bool> tryClaimIdempotent)
    {
        if (!quest.IsReadyToClaim) return false;
        if (!tryClaimIdempotent($"quest_{quest.Id}")) return false;

        quest.IsClaimed = true;
        if (quest.RewardGold > 0) progression.AddGold(quest.RewardGold);
        if (quest.RewardXp > 0) progression.AddEarnedXp(quest.RewardXp, levels);
        return true;
    }
}
