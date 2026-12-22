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
        bool hasWaterPump,
        int premiumAnimalCount = 0,
        int unlockedIslandCount = 0,
        int repairedIslandHouseCount = 0)
    {
        return Math.Max(0,
            earnedXp
            + farmhouseLevel * 120
            + unlockedRegionCount * 150
            + totalBuildingLevels * 80
            + decorationCount * 35
            + (hasWaterPump ? 100 : 0)
            + premiumAnimalCount * 200
            + unlockedIslandCount * 350
            + repairedIslandHouseCount * 220);
    }
}

public sealed record FarmVisitSnapshot(
    string OwnerPlayerId,
    string OwnerName,
    int Level,
    int FarmValue,
    int LikesCount,
    bool IsReadOnly);

public sealed record FriendProfile(
    string FriendCode,
    string DisplayName,
    int Level,
    int EarnedXp,
    int FarmValue,
    int LikesCount);

public static class FriendDirectoryService
{
    public static string GeneratePlayerFriendCode(string seed)
    {
        unchecked
        {
            var hash = 17;
            foreach (var ch in seed ?? "FARM")
                hash = hash * 31 + ch;
            var codeNum = 1000 + Math.Abs(hash % 8999);
            return $"FV-{codeNum}";
        }
    }

    public static List<FriendProfile> CreateDefaultNeighbors() => new()
    {
        new FriendProfile("FV-2041", "Ayşe'nin Vadisi", 6, 420, 1480, 19),
        new FriendProfile("FV-3188", "Mehmet Çiftliği", 10, 980, 2650, 34),
        new FriendProfile("FV-4520", "Zeynep Bahçesi", 14, 1740, 4120, 52)
    };

    public static bool TryAddFriend(List<FriendProfile> friends, string rawCode, string ownCode, out string message)
    {
        var code = (rawCode ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length < 4)
        {
            message = "Geçerli bir arkadaş kodu gir (ör. FV-5500).";
            return false;
        }
        if (!code.StartsWith("FV-", StringComparison.Ordinal))
            code = $"FV-{code}";
        if (code.Equals(ownCode, StringComparison.OrdinalIgnoreCase))
        {
            message = "Kendi kodunu ekleyemezsin!";
            return false;
        }
        if (friends.Any(f => f.FriendCode.Equals(code, StringComparison.OrdinalIgnoreCase)))
        {
            message = $"{code} zaten arkadaş listende!";
            return false;
        }

        unchecked
        {
            var h = 23;
            foreach (var ch in code) h = h * 37 + ch;
            var lvl = 2 + Math.Abs(h % 14);
            var xp = lvl * 110;
            var value = 550 + lvl * 230;
            var names = new[] { "Deniz Çiftliği", "Kaya Vadisi", "Lale Bahçesi", "Pınar Yerleşkesi", "Güneş Çiftliği" };
            var name = names[Math.Abs(h % names.Length)];
            friends.Add(new FriendProfile(code, $"{name} ({code})", lvl, xp, value, 4 + Math.Abs(h % 18)));
        }

        message = $"{code} arkadaş olarak eklendi!";
        return true;
    }

    public static bool TryRemoveFriend(List<FriendProfile> friends, string code)
    {
        var removed = friends.RemoveAll(f => f.FriendCode.Equals(code, StringComparison.OrdinalIgnoreCase));
        return removed > 0;
    }
}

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

// --- Farmer Wardrobe / Outfits / Hats / Shoes / Accessories ---
public enum WardrobeSlot
{
    Outfit,
    Hat,
    Shoes,
    Accessory
}

public sealed record WardrobeItemDefinition(
    string Id,
    string DisplayName,
    WardrobeSlot Slot,
    string PrimaryHex,
    string AccentHex,
    int GoldPrice = 0,
    int DiamondPrice = 0,
    bool StarterOwned = false);

public static class FarmerWardrobeCatalog
{
    public static readonly IReadOnlyList<WardrobeItemDefinition> All = new List<WardrobeItemDefinition>
    {
        // Outfits
        new("pink_dress", "Pembe Elbise", WardrobeSlot.Outfit, "#F06292", "#D81B60", StarterOwned: true),
        new("blue_overall", "Mavi Çiftçi Tulumu", WardrobeSlot.Outfit, "#4A89DC", "#2A5CA8", GoldPrice: 60),
        new("lavender_spring", "Lavanta Bahar Elbisesi", WardrobeSlot.Outfit, "#9C7AD8", "#6B4CA8", GoldPrice: 95),
        new("forest_tunic", "Orman Yeşili Tunik", WardrobeSlot.Outfit, "#4A9E62", "#2D6B3E", GoldPrice: 120),
        new("golden_harvest", "Altın Hasat Elbisesi", WardrobeSlot.Outfit, "#F2C14E", "#C88A24", DiamondPrice: 12),

        // Hats
        new("straw_pink", "Hasır Şapka (Pembe)", WardrobeSlot.Hat, "#E4BF64", "#EC407A", StarterOwned: true),
        new("straw_gold", "Hasır Şapka (Altın)", WardrobeSlot.Hat, "#EED078", "#C88A24", GoldPrice: 45),
        new("farmer_cap", "Kırmızı Çiftçi Şapkası", WardrobeSlot.Hat, "#C84B31", "#8C2D1B", GoldPrice: 70),
        new("flower_crown", "Çiçek Tacı", WardrobeSlot.Hat, "#F8BBD0", "#FFD54F", DiamondPrice: 8),

        // Shoes
        new("magenta_heels", "Fuşya Topuklu", WardrobeSlot.Shoes, "#D81B60", "#AD1457", StarterOwned: true),
        new("brown_boots", "Kahverengi Çizme", WardrobeSlot.Shoes, "#6B4226", "#4A2C18", GoldPrice: 50),
        new("gold_heels", "Altın Topuklu", WardrobeSlot.Shoes, "#F2C14E", "#C88A24", DiamondPrice: 10),

        // Accessories (held item / prop)
        new("none", "Eşyasız", WardrobeSlot.Accessory, "#FFFFFF", "#FFFFFF", StarterOwned: true),
        new("mini_hoe", "Mini Çapa", WardrobeSlot.Accessory, "#8E5D38", "#9CA3AF", GoldPrice: 40),
        new("basket", "Altın Hasat Sepeti", WardrobeSlot.Accessory, "#C7964E", "#8A5E29", GoldPrice: 80),
        new("bouquet", "Kır Çiçeği Buketi", WardrobeSlot.Accessory, "#F48FB1", "#4CAF50", DiamondPrice: 6)
    };

    public static WardrobeItemDefinition? Find(string id) =>
        All.FirstOrDefault(w => w.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}

// --- Premium Diamond Farm Animals ---
public sealed record PremiumAnimalDefinition(
    string Id,
    string DisplayName,
    int DiamondPrice,
    string OutputDisplayName,
    int SellValueGold,
    string ColorHex);

public static class PremiumAnimalCatalog
{
    public static readonly IReadOnlyList<PremiumAnimalDefinition> All = new List<PremiumAnimalDefinition>
    {
        new("goat", "Beyaz Keçi", 15, "Keçi Sütü", 45, "#F2EFE9"),
        new("duck", "Gölet Ördeği", 12, "Ördek Yumurtası", 32, "#F5B841"),
        new("pony", "Çiftlik Midillisi", 28, "Çiftlik Gösteri Ödülü", 85, "#8E5A38"),
        new("peacock", "Süslü Tavus Kuşu", 35, "Renkli Tüy", 95, "#1E9B8A")
    };

    public static PremiumAnimalDefinition? Find(string id) =>
        All.FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}

// --- Floating Sky Islands (Havada Yüzen Adalar) ---
public sealed record FloatingIslandDefinition(
    string Id,
    string DisplayName,
    int RequiredLevel,
    int UnlockGold,
    int UnlockDiamonds,
    int RepairHouseGold,
    string ExclusiveFruitItemId,
    string ExclusiveFruitName,
    string ExclusiveAnimalName,
    string CanopyHex,
    string FruitHex,
    string AnimalHex,
    string ContentsSummary);

public static class FloatingIslandCatalog
{
    public static readonly IReadOnlyList<FloatingIslandDefinition> All = new List<FloatingIslandDefinition>
    {
        new("orange_island", "Bulut Portakal Adası", 5, 180, 15, 120, "orange", "Altın Portakal", "Bulut Alpakası", "#4A9138", "#FF8C1A", "#F7F0E6", "Eski Taş Ev (Onarılabilir) • 2 Portakal Ağacı • 4 Tarh • Bulut Alpakası"),
        new("cherry_island", "Gök Kiraz Adası", 10, 360, 25, 200, "cherry", "Pembe Kiraz", "Gök Keçisi", "#F2A8C2", "#D91E41", "#EDEAE2", "Eski Taş Ev (Onarılabilir) • 2 Kiraz Ağacı • 4 Tarh • Gök Keçisi"),
        new("mango_island", "Güneş Egzotik Adası", 16, 620, 40, 320, "mango", "Güneş Mangosu", "Altın Tavus Kuşu", "#3E8E5A", "#FFC125", "#1BA098", "Eski Taş Ev (Onarılabilir) • 2 Mango Ağacı • 4 Tarh • Altın Tavus Kuşu")
    };

    public static FloatingIslandDefinition? Find(string id) =>
        All.FirstOrDefault(i => i.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}

// --- Google Play Store Billing Abstraction (Safe Local Sandbox ready for GodotGooglePlayBilling swap) ---
public sealed record DiamondPackDefinition(
    string ProductId,
    string Title,
    int DiamondAmount,
    string DisplayPriceTry);

public sealed record BillingPurchaseResult(
    bool Success,
    string ProductId,
    int CreditedDiamonds,
    string ReceiptId,
    bool IsSandbox,
    string Message);

public interface IBillingService
{
    bool IsSandboxMode { get; }
    IReadOnlyList<DiamondPackDefinition> AvailablePacks { get; }
    BillingPurchaseResult PurchasePack(string productId);
}

public sealed class SandboxPlayBillingService : IBillingService
{
    public bool IsSandboxMode => true;

    public IReadOnlyList<DiamondPackDefinition> AvailablePacks { get; } = new List<DiamondPackDefinition>
    {
        new("diamonds_80", "Küçük Kesecik (80 Elmas)", 80, "₺49,99"),
        new("diamonds_250", "Çiftçi Sandığı (250 Elmas)", 250, "₺129,99"),
        new("diamonds_650", "Vadi Hazinesi (650 Elmas)", 650, "₺299,99"),
        new("diamonds_1400", "Kraliyet Kasası (1400 Elmas)", 1400, "₺599,99")
    };

    public BillingPurchaseResult PurchasePack(string productId)
    {
        var pack = AvailablePacks.FirstOrDefault(p => p.ProductId.Equals(productId, StringComparison.OrdinalIgnoreCase));
        if (pack is null)
            return new BillingPurchaseResult(false, productId, 0, string.Empty, true, "Paket bulunamadı.");

        var receipt = $"SANDBOX-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        return new BillingPurchaseResult(
            true,
            pack.ProductId,
            pack.DiamondAmount,
            receipt,
            true,
            $"[Test/Sandbox Play Store] +{pack.DiamondAmount} Elmas eklendi ({pack.DisplayPriceTry}).");
    }
}
