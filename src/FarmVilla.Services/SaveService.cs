using System.Text.Json;

namespace FarmVilla.Services;

public sealed class PlotSaveState
{
    public string PlotId { get; set; } = string.Empty;
    public bool IsTilled { get; set; }
    public string? CropId { get; set; }
    public double GrowthElapsedSeconds { get; set; }
    public double Moisture { get; set; }
    public string? CompostId { get; set; }
}

public sealed class AnimalSaveState
{
    public string AnimalId { get; set; } = string.Empty;
    public double Hunger { get; set; } = 100;
    public double Cleanliness { get; set; } = 100;
    public double ProgressSeconds { get; set; }
    public int PendingOutput { get; set; }
    public int PendingWaste { get; set; }
    public int AnimalCount { get; set; } = 1;
}

public sealed class DecorationSaveState
{
    public string Kind { get; set; } = string.Empty;
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
}

public sealed class ProductionJobSaveState
{
    public string BuildingId { get; set; } = string.Empty;
    public string RecipeId { get; set; } = string.Empty;
    public double ElapsedSeconds { get; set; }
}

public sealed class OrderRequirementSaveState
{
    public string ItemId { get; set; } = string.Empty;
    public int Quantity { get; set; }
}

public sealed class OrderSaveState
{
    public string OrderId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<OrderRequirementSaveState> Requirements { get; set; } = new();
    public int RewardGold { get; set; }
    public int RewardXp { get; set; }
    public bool IsCompleted { get; set; }
}

public sealed class SavedVector3
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
}

public sealed class FriendSaveState
{
    public string FriendCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int Level { get; set; } = 1;
    public int EarnedXp { get; set; }
    public int FarmValue { get; set; }
    public int LikesCount { get; set; }
}

public sealed class FarmSaveData
{
    public int SchemaVersion { get; set; } = 6;
    public long SaveVersion { get; set; } = 1;
    public string LastDeviceId { get; set; } = Environment.MachineName;
    public DateTimeOffset LastVerifiedServerUtc { get; set; } = DateTimeOffset.UtcNow;
    public int Gold { get; set; } = 150;
    public int Diamonds { get; set; } = 5;
    public int EarnedXp { get; set; } = 0;
    public int BackpackCapacity { get; set; } = 20;
    public int WarehouseCapacity { get; set; } = 100;
    public int ExtraPlotsUnlocked { get; set; }
    public double ReservoirStoredWater { get; set; } = 200;
    public string ActiveRoofTheme { get; set; } = "terracotta";
    public List<string> UnlockedRegionIds { get; set; } = new() { "eski_kaynak" };
    public Dictionary<string, int> BackpackItems { get; set; } = new();
    public Dictionary<string, int> WarehouseItems { get; set; } = new();
    public List<string> CompletedOrderIds { get; set; } = new();
    public List<OrderSaveState> ActiveOrders { get; set; } = new();
    public List<string> ConnectedPlotWaterIds { get; set; } = new() { "plot_water_0", "plot_water_1" };
    public List<PlotSaveState> Plots { get; set; } = new();
    public List<AnimalSaveState> Animals { get; set; } = new();
    public int CompostActiveBatches { get; set; }
    public int CompostReadyStandard { get; set; }
    public double CompostBatchElapsedSeconds { get; set; }
    public List<ProductionJobSaveState> ProductionJobs { get; set; } = new();
    public bool MainValveOpen { get; set; } = true;
    public bool WaterPumpBuilt { get; set; }
    public int SeasonIndex { get; set; }
    public int OrderSequence { get; set; } = 4;
    public int NeighborLikesGiven { get; set; }
    public int FarmhouseLevel { get; set; } = 1;
    public Dictionary<string, int> BuildingLevels { get; set; } = new();
    public int LeaguePoints { get; set; }
    public int FestivalEventPoints { get; set; }
    public List<int> ClaimedFestivalTiers { get; set; } = new();
    public Dictionary<string, int> QuestProgress { get; set; } = new();
    public List<string> ClaimedQuestIds { get; set; } = new();
    public List<DecorationSaveState> PlacedDecorations { get; set; } = new();
    // Schema v6 fields (Profile, Wardrobe, Store/Billing, Friends, Building Move, Daily/Weekly Quests, Floating Islands)
    public string PlayerName { get; set; } = "Çiftçi";
    public string FriendCode { get; set; } = string.Empty;
    public string EquippedOutfitId { get; set; } = "pink_dress";
    public string EquippedHatId { get; set; } = "straw_pink";
    public string EquippedShoesId { get; set; } = "magenta_heels";
    public string EquippedAccessoryId { get; set; } = "none";
    public List<string> OwnedCosmeticIds { get; set; } = new() { "pink_dress", "straw_pink", "magenta_heels", "none" };
    public List<string> OwnedPremiumAnimalIds { get; set; } = new();
    public List<string> UnlockedIslandIds { get; set; } = new();
    public List<string> RepairedIslandHouseIds { get; set; } = new();
    public List<FriendSaveState> Friends { get; set; } = new();
    public Dictionary<string, SavedVector3> MovedBuildingPositions { get; set; } = new();
    public DateTimeOffset DailyQuestResetUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset WeeklyQuestResetUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<string> SandboxBillingReceipts { get; set; } = new();
}

public static class LocalSaveService
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static void Save(string filePath, FarmSaveData data)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(data, Options);
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException("Serialized save payload cannot be empty.");

        var tempPath = filePath + ".tmp";
        var backupPath = filePath + ".bak";
        File.WriteAllText(tempPath, json);

        // Only promote current primary file to .bak if it parses cleanly, protecting .bak from corrupt partial files
        if (File.Exists(filePath) && TryReadAndMigrate(filePath) is not null)
            File.Copy(filePath, backupPath, overwrite: true);

        File.Move(tempPath, filePath, overwrite: true);
    }

    public static FarmSaveData? Load(string filePath)
    {
        var primary = TryReadAndMigrate(filePath);
        if (primary is not null) return primary;

        var backupPath = filePath + ".bak";
        return TryReadAndMigrate(backupPath);
    }

    private static FarmSaveData? TryReadAndMigrate(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var json = File.ReadAllText(path);
            var data = JsonSerializer.Deserialize<FarmSaveData>(json, Options);
            return data is null ? null : MigrateIfNeeded(data);
        }
        catch
        {
            return null;
        }
    }

    public static FarmSaveData MigrateIfNeeded(FarmSaveData data)
    {
        if (data.SchemaVersion < 4)
        {
            data.LastDeviceId = string.IsNullOrWhiteSpace(data.LastDeviceId) ? Environment.MachineName : data.LastDeviceId;
            data.ReservoirStoredWater = data.ReservoirStoredWater <= 0 ? 200 : data.ReservoirStoredWater;
        }
        if (data.SchemaVersion < 5)
        {
            data.ActiveOrders ??= new();
            data.ProductionJobs ??= new();
            data.SchemaVersion = 5;
        }
        if (data.SchemaVersion < 6)
        {
            data.PlayerName = string.IsNullOrWhiteSpace(data.PlayerName) ? "Çiftçi" : data.PlayerName;
            data.EquippedOutfitId = string.IsNullOrWhiteSpace(data.EquippedOutfitId) ? "pink_dress" : data.EquippedOutfitId;
            data.EquippedHatId = string.IsNullOrWhiteSpace(data.EquippedHatId) ? "straw_pink" : data.EquippedHatId;
            data.EquippedShoesId = string.IsNullOrWhiteSpace(data.EquippedShoesId) ? "magenta_heels" : data.EquippedShoesId;
            data.EquippedAccessoryId = string.IsNullOrWhiteSpace(data.EquippedAccessoryId) ? "none" : data.EquippedAccessoryId;
            data.OwnedCosmeticIds ??= new() { "pink_dress", "straw_pink", "magenta_heels", "none" };
            data.OwnedPremiumAnimalIds ??= new();
            data.UnlockedIslandIds ??= new();
            data.RepairedIslandHouseIds ??= new();
            data.Friends ??= new();
            data.MovedBuildingPositions ??= new();
            data.SandboxBillingReceipts ??= new();
            data.SchemaVersion = 6;
        }
        foreach (var a in data.Animals)
        {
            if (a.AnimalCount < 1) a.AnimalCount = 1;
        }
        return data;
    }
}
