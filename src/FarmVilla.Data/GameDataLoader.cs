using System.Text.Json;
using System.Text.Json.Serialization;
using FarmVilla.Data.Models;

namespace FarmVilla.Data;

public sealed record DataValidationIssue(string FileName, string EntryId, string Message);

public sealed class GameDataCatalog
{
    public IReadOnlyDictionary<string, ItemDefinition> Items { get; init; } = new Dictionary<string, ItemDefinition>();
    public IReadOnlyDictionary<string, CropDefinition> Crops { get; init; } = new Dictionary<string, CropDefinition>();
    public IReadOnlyDictionary<string, AnimalDefinition> Animals { get; init; } = new Dictionary<string, AnimalDefinition>();
    public IReadOnlyDictionary<string, BuildingDefinition> Buildings { get; init; } = new Dictionary<string, BuildingDefinition>();
    public IReadOnlyDictionary<string, RecipeDefinition> Recipes { get; init; } = new Dictionary<string, RecipeDefinition>();
    public IReadOnlyDictionary<string, RegionDefinition> Regions { get; init; } = new Dictionary<string, RegionDefinition>();
    public IReadOnlyList<LevelDefinition> Levels { get; init; } = Array.Empty<LevelDefinition>();
    public IReadOnlyDictionary<CompostTier, CompostTierDefinition> CompostTiers { get; init; } = new Dictionary<CompostTier, CompostTierDefinition>();
}

public static class GameDataLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static (GameDataCatalog Catalog, IReadOnlyList<DataValidationIssue> Issues) LoadFromDirectory(string dataDirectory)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var fileName in RequiredFiles)
        {
            var path = Path.Combine(dataDirectory, fileName);
            if (File.Exists(path))
                files[fileName] = File.ReadAllText(path);
        }
        return LoadFromJsonMap(files);
    }

    public static readonly string[] RequiredFiles =
    {
        "items.json", "crops.json", "animals.json", "buildings.json",
        "recipes.json", "regions.json", "levels.json", "compost.json"
    };

    public static (GameDataCatalog Catalog, IReadOnlyList<DataValidationIssue> Issues) LoadFromJsonMap(
        IReadOnlyDictionary<string, string> jsonByFileName)
    {
        var issues = new List<DataValidationIssue>();

        var itemsList = ReadListFromMap<ItemDefinition>(jsonByFileName, "items.json", issues);
        var cropsList = ReadListFromMap<CropDefinition>(jsonByFileName, "crops.json", issues);
        var animalsList = ReadListFromMap<AnimalDefinition>(jsonByFileName, "animals.json", issues);
        var buildingsList = ReadListFromMap<BuildingDefinition>(jsonByFileName, "buildings.json", issues);
        var recipesList = ReadListFromMap<RecipeDefinition>(jsonByFileName, "recipes.json", issues);
        var regionsList = ReadListFromMap<RegionDefinition>(jsonByFileName, "regions.json", issues);
        var levelsList = ReadListFromMap<LevelDefinition>(jsonByFileName, "levels.json", issues);
        var compostList = ReadListFromMap<CompostTierDefinition>(jsonByFileName, "compost.json", issues);

        var items = IndexById(itemsList, x => x.Id, "items.json", issues);
        var crops = IndexById(cropsList, x => x.Id, "crops.json", issues);
        var animals = IndexById(animalsList, x => x.Id, "animals.json", issues);
        var buildings = IndexById(buildingsList, x => x.Id, "buildings.json", issues);
        var recipes = IndexById(recipesList, x => x.Id, "recipes.json", issues);
        var regions = IndexById(regionsList, x => x.Id, "regions.json", issues);

        var compost = new Dictionary<CompostTier, CompostTierDefinition>();
        foreach (var tier in compostList)
        {
            if (tier.PurchasableWithRealMoney)
            {
                issues.Add(new DataValidationIssue("compost.json", tier.Id, "Compost tiers must not be purchasable solely with real money (anti-P2W rule)."));
            }
            compost[tier.Tier] = tier;
        }

        // Cross-reference validation
        foreach (var crop in crops.Values)
        {
            if (string.IsNullOrWhiteSpace(crop.HarvestItemId) || !items.ContainsKey(crop.HarvestItemId))
                issues.Add(new DataValidationIssue("crops.json", crop.Id, $"Unknown HarvestItemId '{crop.HarvestItemId}'."));
            if (crop.GrowthDurationSeconds <= 0)
                issues.Add(new DataValidationIssue("crops.json", crop.Id, "GrowthDurationSeconds must be > 0."));
        }

        foreach (var animal in animals.Values)
        {
            if (string.IsNullOrWhiteSpace(animal.OutputItemId) || !items.ContainsKey(animal.OutputItemId))
                issues.Add(new DataValidationIssue("animals.json", animal.Id, $"Unknown OutputItemId '{animal.OutputItemId}'."));
            if (string.IsNullOrWhiteSpace(animal.FeedItemId) || !items.ContainsKey(animal.FeedItemId))
                issues.Add(new DataValidationIssue("animals.json", animal.Id, $"Unknown FeedItemId '{animal.FeedItemId}'."));
        }

        foreach (var building in buildings.Values)
        {
            if (string.IsNullOrWhiteSpace(building.RegionId) || !regions.ContainsKey(building.RegionId))
                issues.Add(new DataValidationIssue("buildings.json", building.Id, $"Unknown RegionId '{building.RegionId}'."));
        }

        foreach (var recipe in recipes.Values)
        {
            if (!buildings.ContainsKey(recipe.BuildingId))
                issues.Add(new DataValidationIssue("recipes.json", recipe.Id, $"Unknown BuildingId '{recipe.BuildingId}'."));
            if (!items.ContainsKey(recipe.OutputItemId))
                issues.Add(new DataValidationIssue("recipes.json", recipe.Id, $"Unknown OutputItemId '{recipe.OutputItemId}'."));
            foreach (var input in recipe.Inputs)
            {
                if (!items.ContainsKey(input.ItemId) || input.Quantity <= 0)
                    issues.Add(new DataValidationIssue("recipes.json", recipe.Id, $"Invalid ingredient '{input.ItemId}' qty={input.Quantity}."));
            }
        }

        var catalog = new GameDataCatalog
        {
            Items = items,
            Crops = crops,
            Animals = animals,
            Buildings = buildings,
            Recipes = recipes,
            Regions = regions,
            Levels = levelsList.OrderBy(l => l.Level).ToList(),
            CompostTiers = compost
        };

        return (catalog, issues);
    }

    private static List<T> ReadListFromMap<T>(
        IReadOnlyDictionary<string, string> jsonByFileName,
        string fileName,
        List<DataValidationIssue> issues)
    {
        if (!jsonByFileName.TryGetValue(fileName, out var json))
        {
            issues.Add(new DataValidationIssue(fileName, "*", $"Missing required data file: {fileName}"));
            return new List<T>();
        }

        try
        {
            var list = JsonSerializer.Deserialize<List<T>>(json, JsonOptions);
            if (list is null)
            {
                issues.Add(new DataValidationIssue(fileName, "*", "File deserialized to null."));
                return new List<T>();
            }
            return list;
        }
        catch (Exception ex)
        {
            issues.Add(new DataValidationIssue(fileName, "*", $"JSON parse error: {ex.Message}"));
            return new List<T>();
        }
    }

    private static Dictionary<string, T> IndexById<T>(
        IEnumerable<T> source,
        Func<T, string> getId,
        string fileName,
        List<DataValidationIssue> issues)
    {
        var dict = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in source)
        {
            var id = getId(item);
            if (string.IsNullOrWhiteSpace(id))
            {
                issues.Add(new DataValidationIssue(fileName, "<empty>", "Missing required 'id' field."));
                continue;
            }
            if (!dict.TryAdd(id, item))
            {
                issues.Add(new DataValidationIssue(fileName, id, $"Duplicate id '{id}'."));
            }
        }
        return dict;
    }
}
