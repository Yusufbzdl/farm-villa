namespace FarmVilla.Data.Models;

public enum ItemCategory
{
    Crop,
    AnimalProduct,
    ProcessedFood,
    ProcessedMaterial,
    Compost,
    ToolOrSeed
}

public sealed record ItemDefinition
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required ItemCategory Category { get; init; }
    public int BaseSellGold { get; init; }
    public int BaseXp { get; init; }
    public string? IconKey { get; init; }
}

public enum CropRhythm
{
    Short,
    ShortMedium,
    Medium,
    Long
}

public sealed record CropDefinition
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string HarvestItemId { get; init; }
    public required CropRhythm Rhythm { get; init; }
    /// <summary>TEST VALUE — final duration tuned via playtest.</summary>
    public double GrowthDurationSeconds { get; init; }
    public double WaterConsumptionPerMinute { get; init; }
    public int HarvestQuantity { get; init; } = 1;
    public int SeedCostGold { get; init; }
    public int HarvestXp { get; init; }
    public int UnlockLevel { get; init; } = 1;
    public IReadOnlyList<string> PreferredSeasons { get; init; } = Array.Empty<string>();
}

public sealed record AnimalDefinition
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string OutputItemId { get; init; }
    public required string FeedItemId { get; init; }
    public int FeedQuantity { get; init; } = 1;
    /// <summary>TEST VALUE — final duration tuned via playtest.</summary>
    public double ProductionIntervalSeconds { get; init; }
    public int OutputQuantity { get; init; } = 1;
    public int WasteOutputQuantity { get; init; } = 1;
    public int UnlockLevel { get; init; } = 1;
    public int PurchaseGold { get; init; }
}

public sealed record BuildingDefinition
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Category { get; init; }
    public required string RegionId { get; init; }
    public int UnlockLevel { get; init; } = 1;
    public int BuildCostGold { get; init; }
    public int MaxQueueSlots { get; init; } = 3;
    public int MaxLevel { get; init; } = 3;
}

public sealed record RecipeIngredient
{
    public required string ItemId { get; init; }
    public required int Quantity { get; init; }
}

public sealed record RecipeDefinition
{
    public required string Id { get; init; }
    public required string BuildingId { get; init; }
    public required string OutputItemId { get; init; }
    public int OutputQuantity { get; init; } = 1;
    /// <summary>TEST VALUE — final duration tuned via playtest.</summary>
    public double DurationSeconds { get; init; }
    public int XpReward { get; init; }
    public IReadOnlyList<RecipeIngredient> Inputs { get; init; } = Array.Empty<RecipeIngredient>();
}

public sealed record RegionDefinition
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Role { get; init; }
    public required string Landmark { get; init; }
    public int UnlockLevel { get; init; } = 1;
    public int UnlockCostGold { get; init; }
    public string AccentColorHex { get; init; } = "#2F5D3A";
}

public sealed record LevelDefinition
{
    public int Level { get; init; }
    public int RequiredTotalXp { get; init; }
    public string Theme { get; init; } = string.Empty;
    public IReadOnlyList<string> UnlockedIds { get; init; } = Array.Empty<string>();
}

public enum CompostTier
{
    StandardOrganic = 1,
    Enriched = 2,
    Gold = 3
}

public sealed record CompostTierDefinition
{
    public CompostTier Tier { get; init; }
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public double GrowthSpeedBonusRatio { get; init; }
    public double YieldBonusRatio { get; init; }
    public double MaxCapRatio { get; init; }
    public bool PurchasableWithRealMoney { get; init; } = false;
}
