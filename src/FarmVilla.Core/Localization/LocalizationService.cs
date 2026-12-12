namespace FarmVilla.Core.Localization;

public enum GameLanguage
{
    Turkish,
    English
}

/// <summary>
/// Lightweight, zero-dependency TR/EN localization service for Farm Villa HUD and Core messages.
/// </summary>
public static class LocalizationService
{
    private static readonly Dictionary<string, (string Tr, string En)> Entries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["tool.hoe"] = ("Çapa", "Hoe"),
        ["tool.water"] = ("Sula", "Water"),
        ["tool.seed"] = ("Ek", "Plant"),
        ["tool.inspect"] = ("Bilgi", "Info"),
        ["tab.farm"] = ("Çiftlik", "Farm"),
        ["tab.warehouse"] = ("Ambar & Pazar", "Barn & Market"),
        ["tab.production"] = ("Atölye & Hayvan", "Craft & Barn"),
        ["tab.animals"] = ("Vadi & Ayar", "Valley & Sys"),
        ["tab.regions"] = ("Vadi & Ayar", "Valley & Sys"),
        ["tab.social"] = ("Vadi & Ayar", "Valley & Sys"),
        ["season.spring"] = ("Bahar", "Spring"),
        ["season.summer"] = ("Yaz", "Summer"),
        ["season.autumn"] = ("Sonbahar", "Autumn"),
        ["quick.water"] = ("Sula", "Water"),
        ["quick.harvest"] = ("Hasat", "Harvest"),
        ["quick.manage"] = ("Yönet ↗", "Manage ↗"),
        ["msg.warehouse_paused"] = ("Ambar dolduğu için üretim bekletildi!", "Production paused: warehouse is full!"),
        ["msg.lang_switched"] = ("Dil Türkçe olarak değiştirildi.", "Language switched to English.")
    };

    public static IReadOnlyCollection<string> AllKeys => Entries.Keys;

    public static string Get(string key, GameLanguage language)
    {
        if (!Entries.TryGetValue(key, out var pair))
            return key;
        return language == GameLanguage.English ? pair.En : pair.Tr;
    }
}
