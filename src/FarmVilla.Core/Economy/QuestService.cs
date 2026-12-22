using FarmVilla.Data.Models;

namespace FarmVilla.Core.Economy;

public enum QuestFrequency
{
    Starter = 0,
    Daily = 1,
    Weekly = 2
}

public sealed class FarmQuest
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public QuestFrequency Frequency { get; init; } = QuestFrequency.Starter;
    public int TargetCount { get; init; }
    public int CurrentCount { get; set; }
    public int RewardGold { get; init; }
    public int RewardXp { get; init; }
    public int RewardDiamonds { get; init; }
    public bool IsClaimed { get; set; }

    public bool IsReadyToClaim => !IsClaimed && CurrentCount >= TargetCount;
}

public static class QuestService
{
    public static List<FarmQuest> CreateStarterQuests() => new()
    {
        new FarmQuest { Id = "q_harvest_3", Title = "İlk Hasatlar (3 Ürün Hasat Et)", Frequency = QuestFrequency.Starter, TargetCount = 3, RewardGold = 45, RewardXp = 20 },
        new FarmQuest { Id = "q_canal_1", Title = "Su Mühendisi (1 Kanal Bağla)", Frequency = QuestFrequency.Starter, TargetCount = 1, RewardGold = 40, RewardXp = 20 },
        new FarmQuest { Id = "q_order_1", Title = "Pazar Tüccarı (1 Sipariş Teslim Et)", Frequency = QuestFrequency.Starter, TargetCount = 1, RewardGold = 60, RewardXp = 30 },
        new FarmQuest { Id = "q_decor_2", Title = "Çiftlik Mimarı (2 Dekor Yerleştir)", Frequency = QuestFrequency.Starter, TargetCount = 2, RewardGold = 50, RewardXp = 25 },
        new FarmQuest { Id = "q_animals_3", Title = "Hayvan Dostu (3 Hayvansal Ürün Topla)", Frequency = QuestFrequency.Starter, TargetCount = 3, RewardGold = 70, RewardXp = 35 },
        new FarmQuest { Id = "q_region_2", Title = "Vadi Kaşifi (2 Bölge Aç)", Frequency = QuestFrequency.Starter, TargetCount = 2, RewardGold = 110, RewardXp = 50 }
    };

    public static List<FarmQuest> CreateDailyQuests() => new()
    {
        new FarmQuest { Id = "d_harvest_5", Title = "Günlük Hasat (5 Ürün)", Frequency = QuestFrequency.Daily, TargetCount = 5, RewardGold = 65, RewardXp = 30, RewardDiamonds = 1 },
        new FarmQuest { Id = "d_fish_2", Title = "Günlük Balıkçı (2 Balık Tut)", Frequency = QuestFrequency.Daily, TargetCount = 2, RewardGold = 55, RewardXp = 25, RewardDiamonds = 1 },
        new FarmQuest { Id = "d_care_2", Title = "Hayvan Bakımı (2 Bakım Yap)", Frequency = QuestFrequency.Daily, TargetCount = 2, RewardGold = 50, RewardXp = 24, RewardDiamonds = 1 }
    };

    public static List<FarmQuest> CreateWeeklyQuests() => new()
    {
        new FarmQuest { Id = "w_harvest_25", Title = "Haftalık Bereket (25 Ürün Hasat)", Frequency = QuestFrequency.Weekly, TargetCount = 25, RewardGold = 240, RewardXp = 120, RewardDiamonds = 5 },
        new FarmQuest { Id = "w_order_5", Title = "Usta Tüccar (5 Sipariş Teslim)", Frequency = QuestFrequency.Weekly, TargetCount = 5, RewardGold = 220, RewardXp = 110, RewardDiamonds = 4 },
        new FarmQuest { Id = "w_fish_8", Title = "Göl Ustası (8 Balık Tut)", Frequency = QuestFrequency.Weekly, TargetCount = 8, RewardGold = 190, RewardXp = 95, RewardDiamonds = 4 }
    };

    public static bool ShouldResetDaily(DateTimeOffset lastResetUtc, DateTimeOffset nowUtc) =>
        nowUtc.UtcDateTime.Date > lastResetUtc.UtcDateTime.Date;

    public static bool ShouldResetWeekly(DateTimeOffset lastResetUtc, DateTimeOffset nowUtc) =>
        (nowUtc - lastResetUtc).TotalDays >= 7.0;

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
        if (quest.RewardDiamonds > 0) progression.AddDiamonds(quest.RewardDiamonds);
        return true;
    }
}
