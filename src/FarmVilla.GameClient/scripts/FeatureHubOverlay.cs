using System;
using System.Collections.Generic;
using System.Linq;
using FarmVilla.Core.Economy;
using FarmVilla.Core.Social;
using Godot;

namespace FarmVilla.GameClient;

public enum FeatureTab
{
    Profile = 0,
    Store = 1,
    Quests = 2,
    Social = 3,
    Islands = 4,
    MoveBuildings = 5
}

public sealed record FeatureHubSnapshot(
    string PlayerName,
    string FriendCode,
    int Level,
    int EarnedXp,
    int Gold,
    int Diamonds,
    int FarmValue,
    int UnlockedRegionsCount,
    int UnlockedIslandsCount,
    int TotalAnimalCount,
    string EquippedOutfitId,
    string EquippedHatId,
    string EquippedShoesId,
    string EquippedAccessoryId,
    IReadOnlyCollection<string> OwnedCosmeticIds,
    IReadOnlyCollection<string> OwnedPremiumAnimalIds,
    IReadOnlyCollection<string> UnlockedIslandIds,
    IReadOnlyCollection<string> RepairedIslandHouseIds,
    IReadOnlyList<DiamondPackDefinition> DiamondPacks,
    IReadOnlyList<FarmQuest> DailyQuests,
    IReadOnlyList<FarmQuest> WeeklyQuests,
    IReadOnlyList<FriendProfile> Friends,
    IReadOnlyList<PlayerLeaderboardProfile> LevelRankings,
    IReadOnlyList<PlayerLeaderboardProfile> ValueRankings,
    IReadOnlyList<(string Id, string DisplayName)> MovableBuildings,
    bool IsVisitingFriend,
    string? VisitingFriendName);

/// <summary>
/// Clean, scrollable, mobile-landscape modal hub covering:
/// 1) Player Profile & Farmer Wardrobe (outfits, hats, shoes, held accessories)
/// 2) In-game Store + Diamond Top-Up (Sandbox Google Play Billing) + Premium Animals
/// 3) Daily & Weekly Quests with Gold/XP/Diamond rewards
/// 4) Friends (add/visit/like/remove) & Leaderboards (Level + Farm Value)
/// 5) Floating Sky Islands (focus, unlock, exclusive fruit/animal info)
/// 6) Building Move Mode picker (excludes mountains, rivers, bridges, and pond)
/// </summary>
public partial class FeatureHubOverlay : CanvasLayer
{
    public event Action<string>? PlayerNameChanged;
    public event Action<string>? WardrobeItemClicked;
    public event Action<string>? DiamondPackPurchaseRequested;
    public event Action<string>? PremiumAnimalPurchaseRequested;
    public event Action<string>? StoreDecorOrSeedRequested;
    public event Action<string>? QuestClaimRequested;
    public event Action<string>? AddFriendRequested;
    public event Action<string>? VisitFriendRequested;
    public event Action<string>? LikeFriendRequested;
    public event Action<string>? RemoveFriendRequested;
    public event Action<string>? IslandPreviewRequested;
    public event Action<string>? IslandUnlockRequested;
    public event Action<string>? IslandRepairHouseRequested;
    public event Action<string>? IslandHarvestRequested;
    public event Action? ExitIslandPreviewRequested;
    public event Action<string>? StartMoveBuildingRequested;
    public event Action? CancelMoveBuildingRequested;
    public event Action? ExitVisitRequested;
    public event Action? OverlayOpened;
    public event Action? OverlayClosed;

    public bool IsOpen => _panel.Visible;

    private PanelContainer _panel = null!;
    private Label _titleLabel = null!;
    private VBoxContainer _contentBox = null!;
    private FeatureTab _activeTab = FeatureTab.Profile;
    private FeatureHubSnapshot? _lastSnapshot;

    private PanelContainer _moveBanner = null!;
    private Label _moveBannerLabel = null!;

    private PanelContainer _islandPreviewBanner = null!;
    private Label _islandPreviewTitle = null!;
    private Label _islandPreviewDetail = null!;
    private HBoxContainer _islandPreviewButtons = null!;

    private static readonly Color BgCream = new(0.99f, 0.97f, 0.92f, 0.99f);
    private static readonly Color TrimGold = new("#F2C249");
    private static readonly Color Forest = new("#28803F");
    private static readonly Color Walnut = new("#6B442A");
    private static readonly Color Ocean = new("#2694B8");
    private static readonly Color Berry = new("#B83B68");
    private static readonly Color Ink = new("#241C14");

    public override void _Ready()
    {
        Layer = 20;
        BuildUi();
    }

    public bool IsPointOverUi(Vector2 screenPos)
    {
        if (_panel.Visible && _panel.GetGlobalRect().HasPoint(screenPos)) return true;
        if (_moveBanner.Visible && _moveBanner.GetGlobalRect().HasPoint(screenPos)) return true;
        if (_islandPreviewBanner.Visible && _islandPreviewBanner.GetGlobalRect().HasPoint(screenPos)) return true;
        return false;
    }

    public void Open(FeatureTab tab, FeatureHubSnapshot snapshot)
    {
        _lastSnapshot = snapshot;
        _activeTab = tab;
        _panel.Visible = true;
        OverlayOpened?.Invoke();
        RenderActiveTab();
    }

    public void Refresh(FeatureHubSnapshot snapshot)
    {
        _lastSnapshot = snapshot;
        if (_panel.Visible)
            RenderActiveTab();
    }

    public void Close()
    {
        if (!_panel.Visible) return;
        _panel.Visible = false;
        OverlayClosed?.Invoke();
    }

    public void SetMoveModeBanner(bool active, string buildingName = "")
    {
        _moveBanner.Visible = active;
        if (active)
            _moveBannerLabel.Text = $"📍 Taşınıyor: {buildingName} — Yeni yere dokun (Dağ/nehir/gölet hariç)";
    }

    public void ShowIslandPreviewBanner(FloatingIslandDefinition def, bool unlocked, bool houseRepaired, int gold, int diamonds)
    {
        _islandPreviewBanner.Visible = true;
        var stateText = unlocked
            ? (houseRepaired ? "Tam Boyut • Ev Onarıldı ✓ (2× Meyve)" : "Tam Boyut • Eski Taş Ev Onarılmayı Bekliyor")
            : $"Önizleme Modu (Sv.{def.RequiredLevel}) • Satın alınca tam çiftlik boyutuna büyür!";
        _islandPreviewTitle.Text = $"☁ {def.DisplayName} — {stateText}";
        _islandPreviewDetail.Text = $"İçindekiler: {def.ContentsSummary}   •   Bakiye: {gold}A / {diamonds}E";

        foreach (var child in _islandPreviewButtons.GetChildren())
            child.QueueFree();

        var iid = def.Id;
        if (!unlocked)
        {
            var gBtn = MakeBtn($"🪙 {def.UnlockGold}A ile Aç", Forest, 30, 11);
            gBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            gBtn.Pressed += () => IslandUnlockRequested?.Invoke($"{iid}|gold");
            _islandPreviewButtons.AddChild(gBtn);

            var dBtn = MakeBtn($"💎 {def.UnlockDiamonds}E ile Aç", Berry, 30, 11);
            dBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            dBtn.Pressed += () => IslandUnlockRequested?.Invoke($"{iid}|diamond");
            _islandPreviewButtons.AddChild(dBtn);
        }
        else
        {
            if (!houseRepaired)
            {
                var rBtn = MakeBtn($"🔧 Eski Taş Evi Onar ({def.RepairHouseGold}A)", new Color("#C87A24"), 30, 11);
                rBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                rBtn.Pressed += () => IslandRepairHouseRequested?.Invoke(iid);
                _islandPreviewButtons.AddChild(rBtn);
            }
            else
            {
                var doneBtn = MakeBtn("✓ Taş Ev Onarıldı (2× Meyve)", new Color("#4F7C54"), 30, 11);
                doneBtn.Disabled = true;
                doneBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                _islandPreviewButtons.AddChild(doneBtn);
            }

            var harvestLbl = houseRepaired ? $"🍎 {def.ExclusiveFruitName} Topla (×2)" : $"🍎 {def.ExclusiveFruitName} Topla";
            var hBtn = MakeBtn(harvestLbl, Forest, 30, 11);
            hBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            hBtn.Pressed += () => IslandHarvestRequested?.Invoke(iid);
            _islandPreviewButtons.AddChild(hBtn);
        }

        var backBtn = MakeBtn("← Ana Çiftliğe Dön", Ocean, 30, 11);
        backBtn.CustomMinimumSize = new Vector2(146, 30);
        backBtn.Pressed += () => ExitIslandPreviewRequested?.Invoke();
        _islandPreviewButtons.AddChild(backBtn);
    }

    public void HideIslandPreviewBanner()
    {
        if (_islandPreviewBanner is not null)
            _islandPreviewBanner.Visible = false;
    }

    private void BuildUi()
    {
        var root = new Control { Name = "FeatureHubRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        _panel = new PanelContainer
        {
            Name = "FeatureHubPanel",
            MouseFilter = Control.MouseFilterEnum.Stop,
            Visible = false
        };
        _panel.AddThemeStyleboxOverride("panel", MakeStyle(BgCream, new Color("#7D5632"), 3, 12));
        _panel.SetAnchorsPreset(Control.LayoutPreset.Center);
        _panel.OffsetLeft = -420;
        _panel.OffsetRight = 420;
        _panel.OffsetTop = -212;
        _panel.OffsetBottom = 176;
        root.AddChild(_panel);

        var outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(outer);

        // Header
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        outer.AddChild(header);

        _titleLabel = new Label { Text = "Profil & Gardırop", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _titleLabel.AddThemeColorOverride("font_color", Forest);
        _titleLabel.AddThemeFontSizeOverride("font_size", 15);
        header.AddChild(_titleLabel);

        var closeBtn = MakeBtn("✕ Kapat", new Color("#8C3B32"), 28, 11);
        closeBtn.CustomMinimumSize = new Vector2(78, 28);
        closeBtn.Pressed += Close;
        header.AddChild(closeBtn);

        // Note: Each feature (Profil, Mağaza, Görevler, Sosyal, Adalar, Yapı Taşı) now opens as its own
        // clean standalone window directly from the main screen HUD buttons — nothing crammed inside Profil!

        // Scrollable content area
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        outer.AddChild(scroll);

        _contentBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _contentBox.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_contentBox);

        // Move mode banner (shown at bottom when moving a building)
        _moveBanner = new PanelContainer
        {
            Name = "MoveModeBanner",
            MouseFilter = Control.MouseFilterEnum.Stop,
            Visible = false
        };
        _moveBanner.AddThemeStyleboxOverride("panel", MakeStyle(new Color(0.14f, 0.28f, 0.19f, 0.94f), TrimGold, 2, 10));
        _moveBanner.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _moveBanner.OffsetLeft = -270;
        _moveBanner.OffsetRight = 270;
        _moveBanner.OffsetTop = 58;
        _moveBanner.OffsetBottom = 98;
        root.AddChild(_moveBanner);

        var mbRow = new HBoxContainer();
        mbRow.AddThemeConstantOverride("separation", 8);
        _moveBanner.AddChild(mbRow);

        _moveBannerLabel = new Label
        {
            Text = "📍 Yeni yere dokun",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        _moveBannerLabel.AddThemeColorOverride("font_color", new Color("#FFF8EC"));
        _moveBannerLabel.AddThemeFontSizeOverride("font_size", 11);
        mbRow.AddChild(_moveBannerLabel);

        var cancelMoveBtn = MakeBtn("✕ İptal", new Color("#8C3B32"), 28, 11);
        cancelMoveBtn.CustomMinimumSize = new Vector2(72, 28);
        cancelMoveBtn.Pressed += () => CancelMoveBuildingRequested?.Invoke();
        mbRow.AddChild(cancelMoveBtn);

        // Island Preview Banner (top-center when previewing/visiting a distant floating island)
        _islandPreviewBanner = new PanelContainer
        {
            Name = "IslandPreviewBanner",
            MouseFilter = Control.MouseFilterEnum.Stop,
            Visible = false
        };
        _islandPreviewBanner.AddThemeStyleboxOverride("panel", MakeStyle(new Color(0.11f, 0.22f, 0.28f, 0.94f), TrimGold, 2, 10));
        _islandPreviewBanner.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _islandPreviewBanner.OffsetLeft = -345;
        _islandPreviewBanner.OffsetRight = 345;
        _islandPreviewBanner.OffsetTop = 58;
        _islandPreviewBanner.OffsetBottom = 148;
        root.AddChild(_islandPreviewBanner);

        var ipVb = new VBoxContainer();
        ipVb.AddThemeConstantOverride("separation", 4);
        _islandPreviewBanner.AddChild(ipVb);

        _islandPreviewTitle = new Label
        {
            Text = "☁ Ada Önizleme",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _islandPreviewTitle.AddThemeColorOverride("font_color", TrimGold);
        _islandPreviewTitle.AddThemeFontSizeOverride("font_size", 13);
        ipVb.AddChild(_islandPreviewTitle);

        _islandPreviewDetail = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _islandPreviewDetail.AddThemeColorOverride("font_color", new Color("#F4F8FA"));
        _islandPreviewDetail.AddThemeFontSizeOverride("font_size", 10);
        ipVb.AddChild(_islandPreviewDetail);

        _islandPreviewButtons = new HBoxContainer();
        _islandPreviewButtons.AddThemeConstantOverride("separation", 6);
        ipVb.AddChild(_islandPreviewButtons);
    }

    private void RenderActiveTab()
    {
        if (_lastSnapshot is null) return;
        foreach (var child in _contentBox.GetChildren())
            child.QueueFree();

        _titleLabel.Text = _activeTab switch
        {
            FeatureTab.Profile => "👤 Çiftçi Profili & Gardırop",
            FeatureTab.Store => "🛍 Mağaza, Hayvanlar & Elmas Yükle",
            FeatureTab.Quests => "📋 Günlük ve Haftalık Görevler",
            FeatureTab.Social => "👥 Arkadaşlar & Sıralama",
            FeatureTab.Islands => "☁ Havada Yüzen Adalar",
            _ => "↔ Yapı Taşıma Modu (Dağ/Nehir Hariç)"
        };

        switch (_activeTab)
        {
            case FeatureTab.Profile: RenderProfile(_lastSnapshot); break;
            case FeatureTab.Store: RenderStore(_lastSnapshot); break;
            case FeatureTab.Quests: RenderQuests(_lastSnapshot); break;
            case FeatureTab.Social: RenderSocial(_lastSnapshot); break;
            case FeatureTab.Islands: RenderIslands(_lastSnapshot); break;
            case FeatureTab.MoveBuildings: RenderMoveBuildings(_lastSnapshot); break;
        }
    }

    private void RenderProfile(FeatureHubSnapshot s)
    {
        // Stats summary card
        AddSectionHeader($"Çiftlik Özeti • Arkadaş Kodu: {s.FriendCode}");
        var statsLbl = MakeText($"Seviye {s.Level} • XP: {s.EarnedXp} • Altın: {s.Gold}A • Elmas: {s.Diamonds}E • Çiftlik Değeri: {s.FarmValue}\nAçık Bölge: {s.UnlockedRegionsCount} • Yüzen Ada: {s.UnlockedIslandsCount}/3 • Hayvan: {s.TotalAnimalCount}");
        _contentBox.AddChild(statsLbl);

        // Editable player name
        var nameRow = new HBoxContainer();
        nameRow.AddThemeConstantOverride("separation", 6);
        var nameEdit = new LineEdit { Text = s.PlayerName, PlaceholderText = "Çiftçi Adı", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var saveNameBtn = MakeBtn("💾 Adı Kaydet", Forest, 28, 11);
        saveNameBtn.Pressed += () => PlayerNameChanged?.Invoke(nameEdit.Text.Trim());
        nameRow.AddChild(nameEdit);
        nameRow.AddChild(saveNameBtn);
        _contentBox.AddChild(nameRow);

        // Wardrobe sections
        RenderWardrobeSlot(s, "Elbiseler", WardrobeSlot.Outfit, s.EquippedOutfitId);
        RenderWardrobeSlot(s, "Şapkalar", WardrobeSlot.Hat, s.EquippedHatId);
        RenderWardrobeSlot(s, "Ayakkabılar", WardrobeSlot.Shoes, s.EquippedShoesId);
        RenderWardrobeSlot(s, "Eşyalar / Aksesuarlar", WardrobeSlot.Accessory, s.EquippedAccessoryId);
    }

    private void RenderWardrobeSlot(FeatureHubSnapshot s, string title, WardrobeSlot slot, string equippedId)
    {
        AddSectionHeader(title);
        var row = new GridContainer { Columns = 3 };
        row.AddThemeConstantOverride("h_separation", 6);
        row.AddThemeConstantOverride("v_separation", 5);
        _contentBox.AddChild(row);

        foreach (var item in FarmerWardrobeCatalog.All.Where(w => w.Slot == slot))
        {
            var owned = item.StarterOwned || s.OwnedCosmeticIds.Contains(item.Id);
            var equipped = item.Id.Equals(equippedId, StringComparison.OrdinalIgnoreCase);
            var priceText = item.DiamondPrice > 0 ? $"{item.DiamondPrice}E" : (item.GoldPrice > 0 ? $"{item.GoldPrice}A" : "Ücretsiz");
            var label = equipped ? $"✓ {item.DisplayName}" : (owned ? $"Giy: {item.DisplayName}" : $"{item.DisplayName} ({priceText})");
            var bg = equipped ? Forest : (owned ? new Color("#5B7B8C") : (item.DiamondPrice > 0 ? Berry : Walnut));
            var btn = MakeBtn(label, bg, 30, 10);
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var id = item.Id;
            btn.Pressed += () => WardrobeItemClicked?.Invoke(id);
            row.AddChild(btn);
        }
    }

    private void RenderStore(FeatureHubSnapshot s)
    {
        AddSectionHeader($"Bakiye: {s.Gold} Altın • {s.Diamonds} Elmas");

        // 1. Play Store Diamond Top-Up (Safe Sandbox Mode)
        AddSectionHeader("💎 Play Store Elmas Yükle (Test / Sandbox Modu)");
        _contentBox.AddChild(MakeText("Not: Gerçek ödeme için Play Console + GodotGooglePlayBilling eklentisi bağlanmalıdır. Bu ortamda Sandbox test bakiyesi eklenir."));
        var packGrid = new GridContainer { Columns = 2 };
        packGrid.AddThemeConstantOverride("h_separation", 6);
        packGrid.AddThemeConstantOverride("v_separation", 5);
        _contentBox.AddChild(packGrid);
        foreach (var pack in s.DiamondPacks)
        {
            var pb = MakeBtn($"💎 {pack.Title} — {pack.DisplayPriceTry}", Berry, 34, 11);
            pb.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var pid = pack.ProductId;
            pb.Pressed += () => DiamondPackPurchaseRequested?.Invoke(pid);
            packGrid.AddChild(pb);
        }

        // 2. Premium Diamond Animals
        AddSectionHeader("🐾 Elmas Çiftlik Hayvanları (Özel Sürprizler)");
        var animalGrid = new GridContainer { Columns = 2 };
        animalGrid.AddThemeConstantOverride("h_separation", 6);
        animalGrid.AddThemeConstantOverride("v_separation", 5);
        _contentBox.AddChild(animalGrid);
        foreach (var a in PremiumAnimalCatalog.All)
        {
            var owned = s.OwnedPremiumAnimalIds.Contains(a.Id);
            var text = owned ? $"✓ {a.DisplayName} (Çiftlikte!)" : $"{a.DisplayName} • {a.DiamondPrice}E ({a.OutputDisplayName})";
            var ab = MakeBtn(text, owned ? Forest : Ocean, 32, 11);
            ab.Disabled = owned;
            ab.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var aid = a.Id;
            ab.Pressed += () => PremiumAnimalPurchaseRequested?.Invoke(aid);
            animalGrid.AddChild(ab);
        }

        // 3. Seeds, Trees & Decor
        AddSectionHeader("🌱 Tohum Paketleri, Ağaçlar ve Dekor");
        var miscGrid = new GridContainer { Columns = 2 };
        miscGrid.AddThemeConstantOverride("h_separation", 6);
        miscGrid.AddThemeConstantOverride("v_separation", 5);
        _contentBox.AddChild(miscGrid);

        (string Key, string Label, Color Col)[] extras =
        {
            ("tree", "🌳 Meyve/Meşe Ağacı Ekle (40A)", Forest),
            ("flower", "🌸 Çiçek Tarhı Ekle (20A)", new Color("#C8648E")),
            ("bench", "🪑 Ahşap Bank Ekle (30A)", Walnut),
            ("lantern", "🏮 Fener Ekle (35A)", new Color("#C88A24")),
            ("compost_pack", "♻ Gübre Paketi x2 (25A)", new Color("#5B7C35")),
            ("water_refill", "💧 Rezervuarı Doldur (15A)", Ocean)
        };
        foreach (var ex in extras)
        {
            var eb = MakeBtn(ex.Label, ex.Col, 30, 10);
            eb.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var k = ex.Key;
            eb.Pressed += () => StoreDecorOrSeedRequested?.Invoke(k);
            miscGrid.AddChild(eb);
        }
    }

    private void RenderQuests(FeatureHubSnapshot s)
    {
        AddSectionHeader("📅 Günlük Görevler (Altın + XP + Elmas)");
        foreach (var q in s.DailyQuests)
            AddQuestRow(q);

        AddSectionHeader("🏆 Haftalık Görevler (Büyük Ödüller)");
        foreach (var q in s.WeeklyQuests)
            AddQuestRow(q);
    }

    private void AddQuestRow(FarmQuest q)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var rewardStr = $"+{q.RewardGold}A, +{q.RewardXp} XP" + (q.RewardDiamonds > 0 ? $", +{q.RewardDiamonds}E" : "");
        var lbl = MakeText($"{q.Title} [{q.CurrentCount}/{q.TargetCount}] • {rewardStr}");
        lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(lbl);

        var btnText = q.IsClaimed ? "✓ Alındı" : (q.IsReadyToClaim ? "🎁 Ödülü Al" : "Devam...");
        var btn = MakeBtn(btnText, q.IsReadyToClaim ? Forest : new Color("#8A8275"), 28, 10);
        btn.CustomMinimumSize = new Vector2(96, 28);
        btn.Disabled = !q.IsReadyToClaim;
        var qid = q.Id;
        btn.Pressed += () => QuestClaimRequested?.Invoke(qid);
        row.AddChild(btn);
        _contentBox.AddChild(row);
    }

    private void RenderSocial(FeatureHubSnapshot s)
    {
        if (s.IsVisitingFriend)
        {
            var backBtn = MakeBtn($"← Kendi Çiftliğime Dön ({s.VisitingFriendName})", new Color("#8C3B32"), 34, 12);
            backBtn.Pressed += () => ExitVisitRequested?.Invoke();
            _contentBox.AddChild(backBtn);
        }

        AddSectionHeader($"➕ Arkadaş Ekle (Senin Kodun: {s.FriendCode})");
        var addRow = new HBoxContainer();
        addRow.AddThemeConstantOverride("separation", 6);
        var codeEdit = new LineEdit { PlaceholderText = "Arkadaş kodu (ör. FV-5500)", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var addBtn = MakeBtn("➕ Ekle", Forest, 28, 11);
        addBtn.Pressed += () => AddFriendRequested?.Invoke(codeEdit.Text);
        addRow.AddChild(codeEdit);
        addRow.AddChild(addBtn);
        _contentBox.AddChild(addRow);

        AddSectionHeader("👥 Arkadaş Listesi");
        foreach (var f in s.Friends)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);
            var info = MakeText($"{f.DisplayName} • Sv.{f.Level} • Değer: {f.FarmValue} • ❤ {f.LikesCount}");
            info.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(info);

            var fc = f.FriendCode;
            var vb = MakeBtn("Ziyaret", Ocean, 26, 10);
            vb.Pressed += () => VisitFriendRequested?.Invoke(fc);
            var lb = MakeBtn("❤ Beğen", Berry, 26, 10);
            lb.Pressed += () => LikeFriendRequested?.Invoke(fc);
            var rb = MakeBtn("✕", new Color("#8C3B32"), 26, 10);
            rb.Pressed += () => RemoveFriendRequested?.Invoke(fc);
            row.AddChild(vb);
            row.AddChild(lb);
            row.AddChild(rb);
            _contentBox.AddChild(row);
        }

        AddSectionHeader("🏅 Seviye Sıralaması (XP)");
        var rIdx = 1;
        foreach (var r in s.LevelRankings)
            _contentBox.AddChild(MakeText($"#{rIdx++} {r.DisplayName} — {r.EarnedXp} XP"));

        AddSectionHeader("💰 Çiftlik Değeri Sıralaması");
        var vIdx = 1;
        foreach (var r in s.ValueRankings)
            _contentBox.AddChild(MakeText($"#{vIdx++} {r.DisplayName} — Değer: {r.FarmValue}"));
    }

    private void RenderIslands(FeatureHubSnapshot s)
    {
        AddSectionHeader("☁ Uzak Gökyüzü Adaları — Önce önizle, satın alınca tam çiftlik boyutuna büyür!");
        foreach (var isl in FloatingIslandCatalog.All)
        {
            var unlocked = s.UnlockedIslandIds.Contains(isl.Id);
            var houseRepaired = s.RepairedIslandHouseIds.Contains(isl.Id);
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", MakeStyle(unlocked ? new Color("#E6F4E8") : new Color("#F4ECE0"), unlocked ? Forest : TrimGold, 2, 8));
            var vb = new VBoxContainer();
            vb.AddThemeConstantOverride("separation", 4);
            card.AddChild(vb);

            var statusTag = unlocked
                ? (houseRepaired ? "Açık • Taş Ev Onarıldı ✓ (2×)" : "Açık • Eski Ev Onarım Bekliyor")
                : $"Sv.{isl.RequiredLevel} • Önizle & Satın Alınca Büyür";
            vb.AddChild(MakeText($"☁ {isl.DisplayName} ({statusTag})"));
            vb.AddChild(MakeText($"İçerik: {isl.ContentsSummary}"));

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            var iid = isl.Id;
            var previewBtn = MakeBtn("👁 Önizle", Ocean, 28, 10);
            previewBtn.Pressed += () =>
            {
                IslandPreviewRequested?.Invoke(iid);
                Close();
            };
            row.AddChild(previewBtn);

            if (unlocked)
            {
                if (!houseRepaired)
                {
                    var rBtn = MakeBtn($"🔧 Evi Onar ({isl.RepairHouseGold}A)", new Color("#C87A24"), 28, 10);
                    rBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                    rBtn.Pressed += () => IslandRepairHouseRequested?.Invoke(iid);
                    row.AddChild(rBtn);
                }
                else
                {
                    var doneBtn = MakeBtn("✓ Ev Onarıldı (2×)", new Color("#4F7C54"), 28, 10);
                    doneBtn.Disabled = true;
                    row.AddChild(doneBtn);
                }

                var hLabel = houseRepaired ? $"🍎 {isl.ExclusiveFruitName} (×2)" : $"🍎 {isl.ExclusiveFruitName} Topla";
                var hBtn = MakeBtn(hLabel, Forest, 28, 10);
                hBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                hBtn.Pressed += () => IslandHarvestRequested?.Invoke(iid);
                row.AddChild(hBtn);
            }
            else
            {
                var gBtn = MakeBtn($"🪙 {isl.UnlockGold}A ile Aç", Forest, 28, 10);
                gBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                gBtn.Pressed += () => IslandUnlockRequested?.Invoke($"{iid}|gold");
                row.AddChild(gBtn);

                var dBtn = MakeBtn($"💎 {isl.UnlockDiamonds}E ile Aç", Berry, 28, 10);
                dBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                dBtn.Pressed += () => IslandUnlockRequested?.Invoke($"{iid}|diamond");
                row.AddChild(dBtn);
            }
            vb.AddChild(row);
            _contentBox.AddChild(card);
        }
    }

    private void RenderMoveBuildings(FeatureHubSnapshot s)
    {
        AddSectionHeader("Taşımak istediğin yapıyı seç (Dağ, nehir, köprü ve gölet sabit kalır):");
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 5);
        _contentBox.AddChild(grid);

        foreach (var (id, name) in s.MovableBuildings)
        {
            var btn = MakeBtn($"↔ {name}", Walnut, 32, 11);
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var bid = id;
            btn.Pressed += () =>
            {
                StartMoveBuildingRequested?.Invoke(bid);
                Close();
            };
            grid.AddChild(btn);
        }
    }

    private void AddSectionHeader(string text)
    {
        var l = new Label { Text = text };
        l.AddThemeColorOverride("font_color", Forest);
        l.AddThemeFontSizeOverride("font_size", 12);
        _contentBox.AddChild(l);
    }

    private static Label MakeText(string text)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        l.AddThemeColorOverride("font_color", Ink);
        l.AddThemeFontSizeOverride("font_size", 11);
        return l;
    }

    private static Button MakeBtn(string text, Color bg, int height, int fontSize)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, height) };
        b.AddThemeFontSizeOverride("font_size", fontSize);
        b.AddThemeColorOverride("font_color", Colors.White);
        b.AddThemeStyleboxOverride("normal", MakeStyle(bg, TrimGold, 1, 7));
        b.AddThemeStyleboxOverride("hover", MakeStyle(bg.Lightened(0.08f), TrimGold, 1, 7));
        b.AddThemeStyleboxOverride("pressed", MakeStyle(bg.Darkened(0.10f), TrimGold, 1, 7));
        b.AddThemeStyleboxOverride("disabled", MakeStyle(new Color("#3B6347"), new Color("#88B493"), 1, 7));
        b.AddThemeColorOverride("font_disabled_color", new Color("#F5F0E4"));
        return b;
    }

    private static StyleBoxFlat MakeStyle(Color bg, Color border, int borderW, int radius) => new()
    {
        BgColor = bg,
        BorderColor = border,
        BorderWidthTop = borderW,
        BorderWidthBottom = borderW,
        BorderWidthLeft = borderW,
        BorderWidthRight = borderW,
        CornerRadiusTopLeft = radius,
        CornerRadiusTopRight = radius,
        CornerRadiusBottomLeft = radius,
        CornerRadiusBottomRight = radius,
        ContentMarginLeft = 8,
        ContentMarginRight = 8,
        ContentMarginTop = 4,
        ContentMarginBottom = 4
    };
}
