using System;
using System.Collections.Generic;
using FarmVilla.Core.Localization;
using Godot;

namespace FarmVilla.GameClient;

public enum ActiveTool
{
    Select = 0,
    Hoe = 1,
    WateringCan = 2,
    SeedOrCompost = 3
}

public enum HudTab
{
    WarehouseAndOrders = 0,
    Regions = 1,
    SocialAndStore = 2
}

public sealed record ContextualActionItem(string Label, Color Color, Action Callback, bool Enabled = true);

/// <summary>
/// Mobile-first minimalist Farm Villa HUD:
/// - Always-pinned compact Top-Left (Level/XP) & Top-Right (Gold/Diamonds/Storage) side-by-side even on portrait phones
/// - Always-pinned slim Bottom Dock (Select | Hoe | Water | Plant  +  Barn | Regions | Settings)
/// - Compact bottom Action Bubble (~115px high) shown ONLY when tapping a marked 3D world object or its overhead pin
/// - Compact Half-Screen Bottom Sheet for Barn/Orders, Regions, and Settings (never covers whole farm!)
/// </summary>
public partial class ResponsiveHudController : CanvasLayer
{
    public event Action<ActiveTool>? ToolSelected;
    public event Action<string>? CropSelected;
    public event Action? BatchWaterRequested;
    public event Action? BatchHarvestRequested;
    public event Action? TransferToWarehouseRequested;
    public event Action? SellAllWarehouseRequested;
    public event Action<int>? FulfillOrderRequested;
    public event Action? RefreshOrdersRequested;
    public event Action? BatchAnimalCareRequested;
    public event Action? UpgradeBackpackRequested;
    public event Action? UpgradeWarehouseRequested;
    public event Action? ToggleVisitNeighborRequested;
    public event Action? LikeNeighborFarmRequested;
    public event Action<string>? BuyCosmeticRequested;
    public event Action<string>? UnlockOrFocusRegionRequested;
    public event Action? BuyExtraPlotRequested;
    public event Action<string>? PlaceDecorationRequested;
    public event Action? UpgradeFarmhouseRequested;
    public event Action<int>? ClaimQuestRequested;
    public event Action<int>? ClaimFestivalTierRequested;
    public event Action? ToggleMuteRequested;
    public event Action? ToggleLanguageRequested;
    public event Action? CycleTimeOfDayRequested;
    public event Action? DailyGiftRequested;
    public event Action? ResetSaveRequested;
    public event Action? ActionCardDismissed;
    public event Action? FishingActionRequested;
    public event Action? FishingExitRequested;
    public event Action? ProfileRequested;
    public event Action? StoreRequested;
    public event Action? QuestsRequested;
    public event Action? SocialRequested;
    public event Action? IslandsRequested;
    public event Action? MoveModeRequested;
    public event Action? ModalOpened;
    public Func<Vector2, bool>? ExtraUiHitTest { get; set; }

    private Label _levelBadgeLabel = null!;
    private Label _goalLabel = null!;
    private ProgressBar _xpBar = null!;
    private Label _goldLabel = null!;
    private Label _storageLabel = null!;

    private PanelContainer _topLeftPanel = null!;
    private PanelContainer _topRightPanel = null!;
    private PanelContainer _dockPanel = null!;
    private PanelContainer _quickStripPanel = null!;
    private Control _leftShortcutBar = null!;
    private Control _rightShortcutBar = null!;
    private Button _dailyGiftBtn = null!;
    private PanelContainer _seedRibbonPanel = null!;
    private PanelContainer _actionBubble = null!;
    private Label _bubbleTitleLabel = null!;
    private Label _bubbleStatusLabel = null!;
    private HBoxContainer _bubbleActionsRow = null!;

    private PanelContainer _toastPanel = null!;
    private Label _toastLabel = null!;
    private double _toastTimer;

    private PanelContainer _modalPanel = null!;
    private Label _modalTitleLabel = null!;
    private Label _tabDynamicInfo = null!;
    private bool _modalOpen;
    private Control _fishingOverlay = null!;
    private Label _fishingStatusLabel = null!;
    private Button _fishingActionBtn = null!;
    private bool _fishingMode;

    private readonly Button[] _toolButtons = new Button[4];
    private readonly Button[] _dockMenuButtons = new Button[3];
    private readonly Button[] _tabButtons = new Button[3];
    private readonly Control[] _tabContainers = new Control[3];
    private readonly Dictionary<string, Button> _quickSeedButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Button> _regionButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Button> _orderButtons = new();
    private readonly List<Button> _questButtons = new();
    private readonly List<Button> _festivalButtons = new();

    private Label _warehouseWarningLabel = null!;
    private Button _sellWarehouseBtn = null!;
    private Button _upgradeHouseBtn = null!;
    private Button _extraPlotBtn = null!;
    private Button _roofThemeBtn = null!;
    private Button _muteBtn = null!;
    private Button _langBtn = null!;
    private Button _timeOfDayBtn = null!;
    private int _roofThemeCursor;
    private float _safeTopOffset;
    private float _safeBottomOffset;

    private static readonly Color InkDark = new("#241C14");
    private static readonly Color CreamModal = new(0.99f, 0.97f, 0.92f, 0.96f);
    private static readonly Color GlassHudBg = new(0.11f, 0.30f, 0.19f, 0.88f);
    private static readonly Color DockGlassBg = new(0.20f, 0.14f, 0.09f, 0.90f);
    private static readonly Color ForestBadge = new("#28803F");
    private static readonly Color GoldTrim = new("#F2C249");
    private static readonly Color WalnutBtn = new("#6B442A");
    private static readonly Color TabIdleBg = new("#EDE2CE");

    public ActiveTool CurrentTool { get; private set; } = ActiveTool.Select;
    public HudTab CurrentTab { get; private set; } = HudTab.WarehouseAndOrders;
    public bool IsModalOpen => _modalOpen;
    public bool IsBubbleOpen => _actionBubble.Visible;
    public bool IsFishingMode => _fishingMode;

    public bool IsPointOverUi(Vector2 screenPos)
    {
        if (_modalPanel.Visible && _modalPanel.GetGlobalRect().HasPoint(screenPos)) return true;
        if (_actionBubble.Visible && _actionBubble.GetGlobalRect().HasPoint(screenPos)) return true;
        if (_dockPanel.Visible && _dockPanel.GetGlobalRect().HasPoint(screenPos)) return true;
        if (_quickStripPanel.Visible && _quickStripPanel.GetGlobalRect().HasPoint(screenPos)) return true;
        if (_topLeftPanel.Visible && _topLeftPanel.GetGlobalRect().HasPoint(screenPos)) return true;
        if (_topRightPanel.Visible && _topRightPanel.GetGlobalRect().HasPoint(screenPos)) return true;
        if (_seedRibbonPanel.Visible && _seedRibbonPanel.GetGlobalRect().HasPoint(screenPos)) return true;
        if (_leftShortcutBar.Visible && _leftShortcutBar.GetGlobalRect().HasPoint(screenPos)) return true;
        if (_rightShortcutBar.Visible && _rightShortcutBar.GetGlobalRect().HasPoint(screenPos)) return true;
        if (ExtraUiHitTest?.Invoke(screenPos) == true) return true;
        return false;
    }

    public void SetFishingModeVisible(bool active)
    {
        _fishingMode = active;
        if (active) CloseAllPopups();
        _fishingOverlay.Visible = active;
        _dockPanel.Visible = !active;
        _quickStripPanel.Visible = !active;
        _topLeftPanel.Visible = !active;
        _topRightPanel.Visible = !active;
        _leftShortcutBar.Visible = !active;
        _rightShortcutBar.Visible = !active;
        if (active) _seedRibbonPanel.Visible = false;
        else UpdateSeedRibbonVisibility();
    }

    public void SetSideShortcutsVisible(bool visible)
    {
        if (_fishingMode) visible = false;
        _leftShortcutBar.Visible = visible;
        _rightShortcutBar.Visible = visible;
    }

    public void UpdateFishingUi(string statusText, string actionText, Color actionColor, bool actionEnabled)
    {
        _fishingStatusLabel.Text = statusText;
        _fishingActionBtn.Text = actionText;
        _fishingActionBtn.Disabled = !actionEnabled;
        _fishingActionBtn.AddThemeStyleboxOverride("normal", MakeFlatStyle(actionColor, GoldTrim, 2, 10));
        _fishingActionBtn.AddThemeStyleboxOverride("hover", MakeFlatStyle(actionColor.Lightened(0.08f), GoldTrim, 2, 10));
        _fishingActionBtn.AddThemeStyleboxOverride("pressed", MakeFlatStyle(actionColor.Darkened(0.10f), GoldTrim, 2, 10));
    }

    public override void _Ready()
    {
        BuildUi();
        GetViewport().SizeChanged += ApplyResponsiveLayout;
        ApplyResponsiveLayout();
        SelectTool(ActiveTool.Select);
        SelectTab(HudTab.WarehouseAndOrders);
        CloseAllPopups();
    }

    public override void _Process(double delta)
    {
        if (_toastTimer > 0)
        {
            _toastTimer -= delta;
            if (_toastTimer <= 0)
                _toastPanel.Visible = false;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            switch (key.Keycode)
            {
                case Key.Key1: SelectTool(ActiveTool.Select); break;
                case Key.Key2: SelectTool(ActiveTool.Hoe); break;
                case Key.Key3: SelectTool(ActiveTool.WateringCan); break;
                case Key.Key4: SelectTool(ActiveTool.SeedOrCompost); break;
                case Key.Escape: CloseAllPopups(); break;
            }
        }
    }

    public void ShowToast(string message)
    {
        _toastLabel.Text = message;
        _toastPanel.Visible = true;
        _toastTimer = 2.4;
    }

    public void ShowContextualActions(string title, string statusLine, IReadOnlyList<ContextualActionItem> actions)
    {
        CloseModal();
        _bubbleTitleLabel.Text = title;
        _bubbleStatusLabel.Text = statusLine;

        foreach (var child in _bubbleActionsRow.GetChildren())
            child.QueueFree();

        foreach (var act in actions)
        {
            var btn = CreateActionButton(act.Label, act.Color, 32, 11);
            btn.Disabled = !act.Enabled;
            btn.CustomMinimumSize = new Vector2(88, 32);
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var cb = act.Callback;
            btn.Pressed += () => cb.Invoke();
            _bubbleActionsRow.AddChild(btn);
        }

        _actionBubble.Visible = true;
        AnimatePanelIn(_actionBubble);
        UpdateSeedRibbonVisibility();
    }

    public void DismissActionBubble()
    {
        if (!_actionBubble.Visible) return;
        _actionBubble.Visible = false;
        ActionCardDismissed?.Invoke();
    }

    public void OpenPanel()
    {
        _actionBubble.Visible = false;
        _modalOpen = true;
        ModalOpened?.Invoke();
        _modalPanel.Visible = true;
        AnimatePanelIn(_modalPanel);
        UpdateSeedRibbonVisibility();
    }

    private void AnimatePanelIn(Control panel)
    {
        panel.PivotOffset = panel.Size * 0.5f;
        panel.Modulate = new Color(1, 1, 1, 0.0f);
        panel.Scale = new Vector2(0.94f, 0.94f);
        var tw = CreateTween();
        tw.Parallel().TweenProperty(panel, "modulate:a", 1.0f, 0.16f);
        tw.Parallel().TweenProperty(panel, "scale", Vector2.One, 0.18f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    public void CloseModal()
    {
        _modalOpen = false;
        _modalPanel.Visible = false;
        UpdateSeedRibbonVisibility();
    }

    public void CloseAllPopups()
    {
        _actionBubble.Visible = false;
        CloseModal();
    }

    private void UpdateSeedRibbonVisibility()
    {
        if (_seedRibbonPanel is null) return;
        _seedRibbonPanel.Visible = !_modalOpen && CurrentTool == ActiveTool.SeedOrCompost;
        UpdateBubblePosition();
    }

    private void UpdateBubblePosition()
    {
        if (_actionBubble is null) return;
        var shift = _seedRibbonPanel is not null && _seedRibbonPanel.Visible ? -38f : 0f;
        _actionBubble.OffsetTop = -194f - _safeBottomOffset + shift;
        _actionBubble.OffsetBottom = -82f - _safeBottomOffset + shift;
    }

    public void ApplyLanguage(GameLanguage lang)
    {
        var en = lang == GameLanguage.English;
        _toolButtons[0].Text = en ? "Tap" : "Seç";
        _toolButtons[1].Text = en ? "Hoe" : "Çapa";
        _toolButtons[2].Text = en ? "Water" : "Sula";
        _toolButtons[3].Text = en ? "Plant" : "Ek";

        _dockMenuButtons[0].Text = _tabButtons[0].Text = en ? "Barn" : "Ambar";
        _dockMenuButtons[1].Text = _tabButtons[1].Text = en ? "Valley" : "Bölgeler";
        _dockMenuButtons[2].Text = _tabButtons[2].Text = en ? "Settings" : "Ayarlar";
        _langBtn.Text = en ? "Lang: EN" : "Dil: TR";
    }

    public void UpdateRegionButton(string regionId, string text, bool unlocked)
    {
        if (_regionButtons.TryGetValue(regionId, out var btn))
        {
            btn.Text = text;
            btn.Disabled = false;
            var bg = unlocked ? new Color("#2D7F91") : ForestBadge;
            btn.AddThemeStyleboxOverride("normal", MakeFlatStyle(bg, bg.Darkened(0.25f), 1, 8));
        }
    }

    public void UpdateExtraPlotButton(int unlockedCount)
    {
        if (_extraPlotBtn is null) return;
        if (unlockedCount >= 2)
        {
            _extraPlotBtn.Text = "Ek Parsel: Açık ✓ (2/2)";
            _extraPlotBtn.Disabled = true;
        }
        else
        {
            var nextCost = unlockedCount == 0 ? 50 : 75;
            _extraPlotBtn.Text = $"Ek Tarla Aç ({nextCost}A • {unlockedCount}/2)";
            _extraPlotBtn.Disabled = false;
        }
    }

    public void UpdateQuestButton(int index, string text, bool ready, bool visible = true)
    {
        if (index < 0 || index >= _questButtons.Count) return;
        _questButtons[index].Visible = visible;
        _questButtons[index].Text = text;
        _questButtons[index].Disabled = !ready;
    }

    public void UpdateFestivalButton(int index, string text, bool ready)
    {
        if (index < 0 || index >= _festivalButtons.Count) return;
        _festivalButtons[index].Text = text;
        _festivalButtons[index].Disabled = !ready;
    }

    public void UpdateHouseAndAudio(int houseLevel, bool isMuted)
    {
        _upgradeHouseBtn.Text = houseLevel >= 3 ? "Ev (Maks. Sv.3)" : $"Ev Yükselt (Sv.{houseLevel + 1} • {houseLevel * 100}A)";
        _upgradeHouseBtn.Disabled = houseLevel >= 3;
        _muteBtn.Text = isMuted ? "Ses: Kapalı" : "Ses: Açık";
    }

    public void UpdateTimeOfDayLabel(string label)
    {
        if (_timeOfDayBtn is not null)
            _timeOfDayBtn.Text = label;
    }

    public void UpdateDailyGiftButton(bool ready, int remainingSeconds)
    {
        if (_dailyGiftBtn is null) return;
        _dailyGiftBtn.Disabled = !ready;
        _dailyGiftBtn.Text = ready ? "🎁 Hediye!" : $"🎁 {remainingSeconds}s";
    }

    public void UpdateStats(int level, int xp, int nextLevelXp, int gold, int diamonds, int backpackUsed, int backpackCap, int warehouseUsed, int warehouseCap, string seasonName, string goalText)
    {
        var xpDenom = Math.Max(1, nextLevelXp);
        _levelBadgeLabel.Text = $"Sv.{level} • {seasonName}";
        _xpBar.MaxValue = xpDenom;
        _xpBar.Value = Math.Min(xp, xpDenom);
        _goalLabel.Text = goalText;

        _goldLabel.Text = $"{gold} A  •  {diamonds} E";
        _storageLabel.Text = $"Çanta {backpackUsed}/{backpackCap}  Ambar {warehouseUsed}/{warehouseCap}";

        var whPct = warehouseCap > 0 ? (double)warehouseUsed / warehouseCap : 0;
        _warehouseWarningLabel.Visible = whPct >= 0.85;
        if (_warehouseWarningLabel.Visible)
            _warehouseWarningLabel.Text = whPct >= 1.0 ? "Ambar dolu! Üretim bekliyor." : "Ambar dolmak üzere (%85+).";
    }

    public void UpdateCropSelection(string selectedCropId, int playerLevel, IReadOnlyDictionary<string, int> unlockLevels)
    {
        foreach (var kv in _quickSeedButtons)
        {
            var reqLvl = unlockLevels.TryGetValue(kv.Key, out var lvl) ? lvl : 1;
            var unlocked = playerLevel >= reqLvl;
            var isSelected = kv.Key.Equals(selectedCropId, StringComparison.OrdinalIgnoreCase);
            kv.Value.Disabled = !unlocked;
            var bg = !unlocked ? new Color("#7D766D") : isSelected ? ForestBadge : WalnutBtn;
            kv.Value.AddThemeStyleboxOverride("normal", MakeFlatStyle(bg, isSelected ? GoldTrim : new Color("#A67C52"), isSelected ? 2 : 1, 8));
        }
    }

    public void UpdateDynamicTabInfo(string text)
    {
        _tabDynamicInfo.Text = text;
        _tabDynamicInfo.Visible = !string.IsNullOrWhiteSpace(text);
    }

    public void UpdateOrderButton(int index, string label, bool enabled)
    {
        if (index < 0 || index >= _orderButtons.Count) return;
        _orderButtons[index].Text = label;
        _orderButtons[index].Disabled = !enabled;
    }

    public void UpdateWarehouseSellPreview(int estimatedGold)
    {
        if (_sellWarehouseBtn is null) return;
        _sellWarehouseBtn.Text = estimatedGold > 0 ? $"Ambarı Sat (+{estimatedGold}A)" : "Ambarı Sat";
        _sellWarehouseBtn.Disabled = estimatedGold <= 0;
    }

    public void SelectTab(HudTab tab)
    {
        CurrentTab = tab;
        var activeTabStyle = MakeFlatStyle(ForestBadge, GoldTrim, 2, 8);
        var idleTabStyle = MakeFlatStyle(TabIdleBg, new Color("#C8B9A0"), 1, 8);
        for (var i = 0; i < _tabContainers.Length; i++)
        {
            var isSel = i == (int)tab;
            _tabContainers[i].Visible = isSel;
            _tabButtons[i].ButtonPressed = isSel;
            _tabButtons[i].AddThemeStyleboxOverride("normal", isSel ? activeTabStyle : idleTabStyle);
            _tabButtons[i].AddThemeStyleboxOverride("pressed", activeTabStyle);
            _tabButtons[i].AddThemeColorOverride("font_color", isSel ? Colors.White : InkDark);
            _tabButtons[i].AddThemeColorOverride("font_pressed_color", Colors.White);
        }

        _modalTitleLabel.Text = tab switch
        {
            HudTab.WarehouseAndOrders => "Ambar & Siparişler",
            HudTab.Regions => "Bölgeler & Ev",
            _ => "Görevler & Ayarlar"
        };
    }

    private void BuildUi()
    {
        var root = new Control { Name = "HudRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        // 1. Pinned Top-Left Compact Pill (Level + XP + Goal — TAP to open Player Profile!)
        _topLeftPanel = CreatePillPanel(GlassHudBg, GoldTrim, 12, 9);
        _topLeftPanel.MouseFilter = Control.MouseFilterEnum.Stop;
        _topLeftPanel.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                ProfileRequested?.Invoke();
        };
        root.AddChild(_topLeftPanel);
        var tlVbox = new VBoxContainer();
        tlVbox.AddThemeConstantOverride("separation", 2);
        _topLeftPanel.AddChild(tlVbox);

        _levelBadgeLabel = new Label { Text = "Sv.1 • Bahar" };
        _levelBadgeLabel.AddThemeColorOverride("font_color", new Color("#FFF8EA"));
        _levelBadgeLabel.AddThemeFontSizeOverride("font_size", 11);
        tlVbox.AddChild(_levelBadgeLabel);

        _xpBar = new ProgressBar { CustomMinimumSize = new Vector2(0, 5), ShowPercentage = false, MaxValue = 60, Value = 18 };
        _xpBar.AddThemeStyleboxOverride("background", MakeFlatStyle(new Color(0, 0, 0, 0.35f), Colors.Transparent, 0, 3));
        _xpBar.AddThemeStyleboxOverride("fill", MakeFlatStyle(GoldTrim, Colors.Transparent, 0, 3));
        tlVbox.AddChild(_xpBar);

        _goalLabel = new Label { Text = "İşaretli bir yere dokun", ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        _goalLabel.AddThemeColorOverride("font_color", new Color("#DFEAD9"));
        _goalLabel.AddThemeFontSizeOverride("font_size", 10);
        tlVbox.AddChild(_goalLabel);

        // 2. Pinned Top-Right Compact Pill (Currencies & Storage)
        _topRightPanel = CreatePillPanel(GlassHudBg, GoldTrim, 12, 9);
        root.AddChild(_topRightPanel);
        var trVbox = new VBoxContainer();
        trVbox.AddThemeConstantOverride("separation", 2);
        _topRightPanel.AddChild(trVbox);

        _goldLabel = new Label { Text = "150 A  •  0 E", HorizontalAlignment = HorizontalAlignment.Right };
        _goldLabel.AddThemeColorOverride("font_color", new Color("#FFD76E"));
        _goldLabel.AddThemeFontSizeOverride("font_size", 11);
        trVbox.AddChild(_goldLabel);

        _storageLabel = new Label { Text = "Çanta 0/20  Ambar 0/100", HorizontalAlignment = HorizontalAlignment.Right, ClipText = true };
        _storageLabel.AddThemeColorOverride("font_color", new Color("#FFF8EA"));
        _storageLabel.AddThemeFontSizeOverride("font_size", 10);
        trVbox.AddChild(_storageLabel);

        // 3. Top-Center Floating Short Toast
        _toastPanel = CreatePillPanel(ForestBadge, GoldTrim, 12, 10);
        _toastPanel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _toastPanel.OffsetLeft = -150;
        _toastPanel.OffsetRight = 150;
        _toastPanel.OffsetTop = 58;
        _toastPanel.OffsetBottom = 88;
        _toastPanel.Visible = false;
        root.AddChild(_toastPanel);

        _toastLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ClipText = true };
        _toastLabel.AddThemeColorOverride("font_color", Colors.White);
        _toastLabel.AddThemeFontSizeOverride("font_size", 11);
        _toastPanel.AddChild(_toastLabel);

        // 4. Compact World Object Action Bubble (ONLY opens when tapping a marked plot/house/animal)
        _actionBubble = CreatePillPanel(CreamModal, GoldTrim, 14, 10);
        _actionBubble.Visible = false;
        root.AddChild(_actionBubble);

        var bubbleVbox = new VBoxContainer();
        bubbleVbox.AddThemeConstantOverride("separation", 5);
        _actionBubble.AddChild(bubbleVbox);

        var bubbleHeader = new HBoxContainer();
        bubbleHeader.AddThemeConstantOverride("separation", 6);
        bubbleVbox.AddChild(bubbleHeader);

        _bubbleTitleLabel = new Label { Text = "", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
        _bubbleTitleLabel.AddThemeColorOverride("font_color", ForestBadge);
        _bubbleTitleLabel.AddThemeFontSizeOverride("font_size", 12);
        bubbleHeader.AddChild(_bubbleTitleLabel);

        var bubbleClose = CreateActionButton("✕", new Color("#8C3B32"), 24, 11);
        bubbleClose.CustomMinimumSize = new Vector2(28, 24);
        bubbleClose.Pressed += DismissActionBubble;
        bubbleHeader.AddChild(bubbleClose);

        _bubbleStatusLabel = new Label { Text = "", ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        _bubbleStatusLabel.AddThemeColorOverride("font_color", InkDark);
        _bubbleStatusLabel.AddThemeFontSizeOverride("font_size", 10);
        bubbleVbox.AddChild(_bubbleStatusLabel);

        var bubbleScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(0, 36)
        };
        bubbleVbox.AddChild(bubbleScroll);

        _bubbleActionsRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _bubbleActionsRow.AddThemeConstantOverride("separation", 5);
        bubbleScroll.AddChild(_bubbleActionsRow);

        // 4b. Scrollable Compact Seed Selector Strip (when 'Ek' tool is selected)
        _seedRibbonPanel = CreatePillPanel(DockGlassBg, GoldTrim, 10, 6);
        _seedRibbonPanel.Visible = false;
        root.AddChild(_seedRibbonPanel);
        var seedScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(0, 26)
        };
        _seedRibbonPanel.AddChild(seedScroll);
        var seedHbox = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        seedHbox.AddThemeConstantOverride("separation", 4);
        seedScroll.AddChild(seedHbox);
        foreach (var seed in new[] { ("carrot", "Havuç"), ("wheat", "Buğday"), ("corn", "Mısır"), ("tomato", "Domates"), ("strawberry", "Çilek"), ("eggplant", "Patlıcan"), ("pumpkin", "Kabak") })
        {
            var sb = CreateActionButton(seed.Item2, WalnutBtn, 24, 10);
            sb.CustomMinimumSize = new Vector2(56, 24);
            sb.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            sb.Pressed += () => CropSelected?.Invoke(seed.Item1);
            _quickSeedButtons[seed.Item1] = sb;
            seedHbox.AddChild(sb);
        }

        // 4c. Mobile Quick-Action Thumb Strip (Batch Water, Batch Harvest, Daily Gift)
        _quickStripPanel = CreatePillPanel(GlassHudBg, GoldTrim, 12, 6);
        root.AddChild(_quickStripPanel);
        var qHbox = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        qHbox.AddThemeConstantOverride("separation", 5);
        _quickStripPanel.AddChild(qHbox);
        AddExpandedAction(qHbox, "💧 Sula", new Color("#2694B8"), 28, () => BatchWaterRequested?.Invoke());
        AddExpandedAction(qHbox, "★ Hasat", ForestBadge, 28, () => BatchHarvestRequested?.Invoke());
        _dailyGiftBtn = CreateActionButton("🎁 Hediye!", new Color("#C85A32"), 28, 11);
        _dailyGiftBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _dailyGiftBtn.Pressed += () => DailyGiftRequested?.Invoke();
        qHbox.AddChild(_dailyGiftBtn);

        // 4d. Main-Screen Side Shortcut Columns (Hay Day / FarmVille style — separate from Profile!)
        var leftBar = new VBoxContainer { Name = "LeftShortcuts", MouseFilter = Control.MouseFilterEnum.Ignore };
        leftBar.AddThemeConstantOverride("separation", 6);
        leftBar.SetAnchorsPreset(Control.LayoutPreset.CenterLeft);
        leftBar.OffsetLeft = 8;
        leftBar.OffsetRight = 92;
        leftBar.OffsetTop = -62;
        leftBar.OffsetBottom = 68;
        root.AddChild(leftBar);
        _leftShortcutBar = leftBar;
        leftBar.AddChild(MakeMainShortcutButton("📋 Görev", new Color("#2E7D32"), () => QuestsRequested?.Invoke()));
        leftBar.AddChild(MakeMainShortcutButton("👥 Sosyal", new Color("#267CA8"), () => SocialRequested?.Invoke()));
        leftBar.AddChild(MakeMainShortcutButton("☁ Adalar", new Color("#6B5B95"), () => IslandsRequested?.Invoke()));

        var rightBar = new VBoxContainer { Name = "RightShortcuts", MouseFilter = Control.MouseFilterEnum.Ignore };
        rightBar.AddThemeConstantOverride("separation", 6);
        rightBar.SetAnchorsPreset(Control.LayoutPreset.CenterRight);
        rightBar.OffsetLeft = -92;
        rightBar.OffsetRight = -8;
        rightBar.OffsetTop = -42;
        rightBar.OffsetBottom = 46;
        root.AddChild(rightBar);
        _rightShortcutBar = rightBar;
        rightBar.AddChild(MakeMainShortcutButton("🛍 Mağaza", new Color("#B83B68"), () => StoreRequested?.Invoke()));
        rightBar.AddChild(MakeMainShortcutButton("↔ Taşı", new Color("#7D5230"), () => MoveModeRequested?.Invoke()));

        // 5. Pinned Compact Bottom Dock (Tools + 3 Global Menus)
        _dockPanel = CreatePillPanel(DockGlassBg, GoldTrim, 14, 8);
        root.AddChild(_dockPanel);
        var dockVBox = new VBoxContainer();
        dockVBox.AddThemeConstantOverride("separation", 5);
        _dockPanel.AddChild(dockVBox);

        var toolsRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        toolsRow.AddThemeConstantOverride("separation", 5);
        dockVBox.AddChild(toolsRow);

        (ActiveTool Tool, string Title)[] tools =
        {
            (ActiveTool.Select, "Seç"),
            (ActiveTool.Hoe, "Çapa"),
            (ActiveTool.WateringCan, "Sula"),
            (ActiveTool.SeedOrCompost, "Ek")
        };
        var normalToolStyle = MakeFlatStyle(WalnutBtn, new Color("#A67C52"), 1, 8);
        var pressedToolStyle = MakeFlatStyle(ForestBadge, GoldTrim, 2, 8);
        for (var i = 0; i < tools.Length; i++)
        {
            var entry = tools[i];
            var btn = new Button { Text = entry.Title, CustomMinimumSize = new Vector2(62, 34), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ToggleMode = true };
            btn.AddThemeFontSizeOverride("font_size", 11);
            btn.AddThemeStyleboxOverride("normal", normalToolStyle);
            btn.AddThemeStyleboxOverride("hover", MakeFlatStyle(WalnutBtn.Lightened(0.1f), GoldTrim, 1, 8));
            btn.AddThemeStyleboxOverride("pressed", pressedToolStyle);
            btn.AddThemeColorOverride("font_color", new Color("#FFF8EA"));
            btn.AddThemeColorOverride("font_pressed_color", Colors.White);
            btn.Pressed += () => SelectTool(entry.Tool);
            _toolButtons[i] = btn;
            toolsRow.AddChild(btn);
        }

        var menuRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        menuRow.AddThemeConstantOverride("separation", 5);
        dockVBox.AddChild(menuRow);

        (HudTab Tab, string Title, string Hex)[] menuTabs =
        {
            (HudTab.WarehouseAndOrders, "Ambar", "#8B5A2B"),
            (HudTab.Regions, "Bölgeler", "#28803F"),
            (HudTab.SocialAndStore, "Ayarlar", "#4C6678")
        };
        for (var i = 0; i < menuTabs.Length; i++)
        {
            var m = menuTabs[i];
            var mb = CreateActionButton(m.Title, new Color(m.Hex), 24, 11);
            mb.CustomMinimumSize = new Vector2(78, 24);
            mb.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var targetTab = m.Tab;
            mb.Pressed += () =>
            {
                if (_modalOpen && CurrentTab == targetTab) CloseModal();
                else { SelectTab(targetTab); OpenPanel(); }
            };
            _dockMenuButtons[i] = mb;
            menuRow.AddChild(mb);
        }

        // 6. Compact Half-Screen Bottom Sheet (NEVER blocks full viewport)
        _modalPanel = CreatePillPanel(CreamModal, new Color("#8A623C"), 14, 10);
        _modalPanel.MouseFilter = Control.MouseFilterEnum.Stop;
        _modalPanel.Visible = false;
        root.AddChild(_modalPanel);

        var modalVBox = new VBoxContainer();
        modalVBox.AddThemeConstantOverride("separation", 6);
        _modalPanel.AddChild(modalVBox);

        var modalHeader = new HBoxContainer();
        modalHeader.AddThemeConstantOverride("separation", 6);
        modalVBox.AddChild(modalHeader);

        _modalTitleLabel = new Label { Text = "Ambar & Siparişler", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _modalTitleLabel.AddThemeColorOverride("font_color", ForestBadge);
        _modalTitleLabel.AddThemeFontSizeOverride("font_size", 13);
        modalHeader.AddChild(_modalTitleLabel);

        var closeBtn = CreateActionButton("✕", new Color("#8C3B32"), 24, 11);
        closeBtn.CustomMinimumSize = new Vector2(30, 24);
        closeBtn.Pressed += CloseModal;
        modalHeader.AddChild(closeBtn);

        var tabBar = new HBoxContainer();
        tabBar.AddThemeConstantOverride("separation", 5);
        modalVBox.AddChild(tabBar);
        for (var i = 0; i < menuTabs.Length; i++)
        {
            var t = menuTabs[i];
            var tb = new Button { Text = t.Title, CustomMinimumSize = new Vector2(70, 26), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ToggleMode = true };
            tb.AddThemeFontSizeOverride("font_size", 11);
            tb.Pressed += () => SelectTab(t.Tab);
            _tabButtons[i] = tb;
            tabBar.AddChild(tb);
        }

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Stop };
        modalVBox.AddChild(scroll);

        var tabHost = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(tabHost);

        BuildWarehouseTab(tabHost);
        BuildRegionsTab(tabHost);
        BuildSettingsTab(tabHost);

        _tabDynamicInfo = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _tabDynamicInfo.AddThemeColorOverride("font_color", InkDark);
        _tabDynamicInfo.AddThemeFontSizeOverride("font_size", 10);
        modalVBox.AddChild(_tabDynamicInfo);

        // 7. First-Person Fishing Mode Overlay (hidden until farmer fishes at pond/pier)
        _fishingOverlay = new Control { Name = "FishingOverlay", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _fishingOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_fishingOverlay);

        var fishStatusPanel = CreatePillPanel(new Color(0.08f, 0.24f, 0.30f, 0.88f), GoldTrim, 14, 10);
        fishStatusPanel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        fishStatusPanel.OffsetLeft = -190;
        fishStatusPanel.OffsetRight = 190;
        fishStatusPanel.OffsetTop = 14;
        fishStatusPanel.OffsetBottom = 52;
        _fishingOverlay.AddChild(fishStatusPanel);

        _fishingStatusLabel = new Label
        {
            Text = "🎣 Olta Atmaya Hazır",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _fishingStatusLabel.AddThemeColorOverride("font_color", new Color("#FFF8EC"));
        _fishingStatusLabel.AddThemeFontSizeOverride("font_size", 13);
        fishStatusPanel.AddChild(_fishingStatusLabel);

        var fishDock = CreatePillPanel(new Color(0.16f, 0.12f, 0.08f, 0.90f), GoldTrim, 14, 8);
        fishDock.MouseFilter = Control.MouseFilterEnum.Stop;
        fishDock.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        fishDock.OffsetLeft = -210;
        fishDock.OffsetRight = 210;
        fishDock.OffsetTop = -68;
        fishDock.OffsetBottom = -14;
        _fishingOverlay.AddChild(fishDock);

        var fishRow = new HBoxContainer();
        fishRow.AddThemeConstantOverride("separation", 8);
        fishDock.AddChild(fishRow);

        _fishingActionBtn = CreateActionButton("🎣 Olta At", new Color("#2694B8"), 42, 13);
        _fishingActionBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _fishingActionBtn.Pressed += () => FishingActionRequested?.Invoke();
        fishRow.AddChild(_fishingActionBtn);

        var exitFishBtn = CreateActionButton("← Çiftliğe Dön", new Color("#7D5230"), 42, 12);
        exitFishBtn.CustomMinimumSize = new Vector2(126, 42);
        exitFishBtn.Pressed += () => FishingExitRequested?.Invoke();
        fishRow.AddChild(exitFishBtn);
    }

    private void BuildWarehouseTab(Control parent)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);
        parent.AddChild(box);
        _tabContainers[0] = box;

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 5);
        box.AddChild(topRow);
        AddExpandedAction(topRow, "Çanta → Ambar", ForestBadge, 28, () => TransferToWarehouseRequested?.Invoke());
        _sellWarehouseBtn = CreateActionButton("Ambarı Sat", new Color("#C85A32"), 28, 11);
        _sellWarehouseBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _sellWarehouseBtn.Pressed += () => SellAllWarehouseRequested?.Invoke();
        topRow.AddChild(_sellWarehouseBtn);

        _warehouseWarningLabel = new Label { Text = "", Visible = false };
        _warehouseWarningLabel.AddThemeColorOverride("font_color", new Color("#B02A1E"));
        _warehouseWarningLabel.AddThemeFontSizeOverride("font_size", 10);
        box.AddChild(_warehouseWarningLabel);

        var upgRow = new HBoxContainer();
        upgRow.AddThemeConstantOverride("separation", 5);
        box.AddChild(upgRow);
        AddExpandedAction(upgRow, "Çanta +10 (40A)", new Color("#5B784C"), 26, () => UpgradeBackpackRequested?.Invoke());
        AddExpandedAction(upgRow, "Ambar +50 (80A)", new Color("#3C7A89"), 26, () => UpgradeWarehouseRequested?.Invoke());

        for (var i = 0; i < 3; i++)
        {
            var idx = i;
            var ordBtn = CreateActionButton($"Sipariş #{i + 1}", new Color("#8B5A2B"), 28, 10);
            ordBtn.Pressed += () => FulfillOrderRequested?.Invoke(idx);
            _orderButtons.Add(ordBtn);
            box.AddChild(ordBtn);
        }

        var refreshOrdBtn = CreateActionButton("Siparişleri Yenile (10A)", new Color("#3C7A89"), 26, 10);
        refreshOrdBtn.Pressed += () => RefreshOrdersRequested?.Invoke();
        box.AddChild(refreshOrdBtn);
    }

    private void BuildRegionsTab(Control parent)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);
        parent.AddChild(box);
        _tabContainers[1] = box;

        var regGrid = new GridContainer { Columns = 2 };
        regGrid.AddThemeConstantOverride("h_separation", 5);
        regGrid.AddThemeConstantOverride("v_separation", 4);
        box.AddChild(regGrid);

        foreach (var r in new[]
        {
            ("eski_kaynak", "Eski Kaynak"),
            ("gunes_teraslari", "Güneş Terasları"),
            ("cinar_avlusu", "Çınar Avlusu"),
            ("degirmen_deresi", "Değirmen Deresi"),
            ("zeytin_tepesi", "Zeytin Tepesi"),
            ("sis_bahceleri", "Sis Bahçeleri"),
            ("pazar_meydani", "Pazar Meydanı"),
            ("altin_ovasi", "Altın Ovası"),
            ("vadi_konagi", "Vadi Konağı")
        })
        {
            var btn = CreateActionButton(r.Item2, ForestBadge, 26, 10);
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            btn.Pressed += () => UnlockOrFocusRegionRequested?.Invoke(r.Item1);
            _regionButtons[r.Item1] = btn;
            regGrid.AddChild(btn);
        }

        var farmRow = new HBoxContainer();
        farmRow.AddThemeConstantOverride("separation", 5);
        box.AddChild(farmRow);
        _upgradeHouseBtn = CreateActionButton("Ev Yükselt", new Color("#B87333"), 28, 10);
        _upgradeHouseBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _upgradeHouseBtn.Pressed += () => UpgradeFarmhouseRequested?.Invoke();
        farmRow.AddChild(_upgradeHouseBtn);

        _extraPlotBtn = CreateActionButton("Ek Tarla Aç", ForestBadge, 28, 10);
        _extraPlotBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _extraPlotBtn.Pressed += () => BuyExtraPlotRequested?.Invoke();
        farmRow.AddChild(_extraPlotBtn);

        var decoGrid = new GridContainer { Columns = 4 };
        decoGrid.AddThemeConstantOverride("h_separation", 4);
        box.AddChild(decoGrid);
        foreach (var d in new[] { ("flower", "Çiçek 15A"), ("lantern", "Fener 25A"), ("bench", "Bank 30A"), ("tree", "Ağaç 40A") })
            AddGridAction(decoGrid, d.Item2, new Color("#5B784C"), () => PlaceDecorationRequested?.Invoke(d.Item1), 25);
    }

    private void BuildSettingsTab(Control parent)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);
        parent.AddChild(box);
        _tabContainers[2] = box;

        var quickRow = new HBoxContainer();
        quickRow.AddThemeConstantOverride("separation", 5);
        box.AddChild(quickRow);
        AddExpandedAction(quickRow, "Kuru Tarlaları Sula", new Color("#2694B8"), 26, () => BatchWaterRequested?.Invoke());
        AddExpandedAction(quickRow, "Hazırları Hasat Et", ForestBadge, 26, () => BatchHarvestRequested?.Invoke());
        AddExpandedAction(quickRow, "Hayvan Bakımı", new Color("#B87333"), 26, () => BatchAnimalCareRequested?.Invoke());

        for (var i = 0; i < 6; i++)
        {
            var idx = i;
            var qb = CreateActionButton($"Görev #{i + 1}", ForestBadge, 25, 10);
            qb.Pressed += () => ClaimQuestRequested?.Invoke(idx);
            _questButtons.Add(qb);
            box.AddChild(qb);
        }

        var festRow = new HBoxContainer();
        festRow.AddThemeConstantOverride("separation", 4);
        box.AddChild(festRow);
        for (var i = 0; i < 3; i++)
        {
            var tier = i + 1;
            var fb = CreateActionButton($"Fest.{tier}", new Color("#B87333"), 24, 10);
            fb.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            fb.Pressed += () => ClaimFestivalTierRequested?.Invoke(tier);
            _festivalButtons.Add(fb);
            festRow.AddChild(fb);
        }

        var socRow = new HBoxContainer();
        socRow.AddThemeConstantOverride("separation", 4);
        box.AddChild(socRow);
        AddExpandedAction(socRow, "Komşuyu Gez", new Color("#3C7A89"), 26, () => ToggleVisitNeighborRequested?.Invoke());
        AddExpandedAction(socRow, "Beğen", new Color("#B87333"), 26, () => LikeNeighborFarmRequested?.Invoke());

        string[] themes = { "terracotta", "sage", "copper" };
        string[] themeNames = { "Çatı: Kiremit", "Çatı: Yeşil", "Çatı: Bakır" };
        _roofThemeBtn = CreateActionButton(themeNames[0], new Color("#C85A32"), 26, 10);
        _roofThemeBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _roofThemeBtn.Pressed += () =>
        {
            _roofThemeCursor = (_roofThemeCursor + 1) % themes.Length;
            _roofThemeBtn.Text = themeNames[_roofThemeCursor];
            BuyCosmeticRequested?.Invoke(themes[_roofThemeCursor]);
        };
        socRow.AddChild(_roofThemeBtn);

        var sysRow = new HBoxContainer();
        sysRow.AddThemeConstantOverride("separation", 4);
        box.AddChild(sysRow);
        _muteBtn = CreateActionButton("Ses: Açık", new Color("#5D7B6F"), 26, 10);
        _muteBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _muteBtn.Pressed += () => ToggleMuteRequested?.Invoke();
        sysRow.AddChild(_muteBtn);

        _langBtn = CreateActionButton("Dil: TR", new Color("#3C7A89"), 26, 10);
        _langBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _langBtn.Pressed += () => ToggleLanguageRequested?.Invoke();
        sysRow.AddChild(_langBtn);

        _timeOfDayBtn = CreateActionButton("☀ Altın Saat", new Color("#B87333"), 26, 10);
        _timeOfDayBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _timeOfDayBtn.Pressed += () => CycleTimeOfDayRequested?.Invoke();
        sysRow.AddChild(_timeOfDayBtn);

        AddExpandedAction(sysRow, "Sıfırla", new Color("#7A2E2E"), 26, () => ResetSaveRequested?.Invoke());
    }

    private static void AddGridAction(GridContainer grid, string text, Color bg, Action onPressed, int height = 28)
    {
        var btn = CreateActionButton(text, bg, height, 10);
        btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        btn.Pressed += onPressed;
        grid.AddChild(btn);
    }

    private static void AddExpandedAction(HBoxContainer row, string text, Color bg, int height, Action onPressed)
    {
        var btn = CreateActionButton(text, bg, height, 10);
        btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        btn.Pressed += onPressed;
        row.AddChild(btn);
    }

    private void SelectTool(ActiveTool tool)
    {
        CurrentTool = tool;
        for (var i = 0; i < _toolButtons.Length; i++)
            _toolButtons[i].ButtonPressed = i == (int)tool;
        UpdateSeedRibbonVisibility();
        ToolSelected?.Invoke(tool);
    }

    private void ApplyResponsiveLayout()
    {
        var size = GetViewport().GetVisibleRect().Size;
        var isPortrait = size.Y > size.X;

        _safeTopOffset = 0;
        _safeBottomOffset = 0;
        var safeArea = DisplayServer.GetDisplaySafeArea();
        var winSize = DisplayServer.WindowGetSize();
        if (winSize.Y > 0 && safeArea.Size.Y > 0)
        {
            var scaleY = size.Y / winSize.Y;
            _safeTopOffset = Math.Clamp(safeArea.Position.Y * scaleY, 0, 52);
            var rawBottom = Math.Max(0, winSize.Y - (safeArea.Position.Y + safeArea.Size.Y));
            _safeBottomOffset = Math.Clamp(rawBottom * scaleY, 0, 40);
        }

        // Top badges sit SIDE-BY-SIDE cleanly on BOTH portrait mobile and desktop!
        _topLeftPanel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        _topLeftPanel.OffsetLeft = 8;
        _topLeftPanel.OffsetTop = 8 + _safeTopOffset;
        _topLeftPanel.OffsetRight = isPortrait ? (size.X * 0.48f) : 230;
        _topLeftPanel.OffsetBottom = 56 + _safeTopOffset;

        _topRightPanel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _topRightPanel.OffsetLeft = isPortrait ? -(size.X * 0.48f) : -230;
        _topRightPanel.OffsetTop = 8 + _safeTopOffset;
        _topRightPanel.OffsetRight = -8;
        _topRightPanel.OffsetBottom = 56 + _safeTopOffset;

        _toastPanel.OffsetTop = 62 + _safeTopOffset;
        _toastPanel.OffsetBottom = 90 + _safeTopOffset;

        if (isPortrait)
        {
            _quickStripPanel.SetAnchorsPreset(Control.LayoutPreset.TopWide);
            _quickStripPanel.OffsetLeft = 8;
            _quickStripPanel.OffsetRight = -8;
            _quickStripPanel.OffsetTop = 62 + _safeTopOffset;
            _quickStripPanel.OffsetBottom = 98 + _safeTopOffset;

            _toastPanel.OffsetTop = 104 + _safeTopOffset;
            _toastPanel.OffsetBottom = 132 + _safeTopOffset;

            _dockPanel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
            _dockPanel.OffsetLeft = 8;
            _dockPanel.OffsetRight = -8;
            _dockPanel.OffsetTop = -84 - _safeBottomOffset;
            _dockPanel.OffsetBottom = -6 - _safeBottomOffset;

            _seedRibbonPanel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
            _seedRibbonPanel.OffsetLeft = 8;
            _seedRibbonPanel.OffsetRight = -8;
            _seedRibbonPanel.OffsetTop = -122 - _safeBottomOffset;
            _seedRibbonPanel.OffsetBottom = -88 - _safeBottomOffset;

            _actionBubble.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
            _actionBubble.OffsetLeft = 10;
            _actionBubble.OffsetRight = -10;
            UpdateBubblePosition();

            // Compact Bottom-Half Sheet: leaves top 55% of mobile viewport open!
            _modalPanel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
            _modalPanel.OffsetLeft = 10;
            _modalPanel.OffsetRight = -10;
            _modalPanel.OffsetTop = -Math.Clamp(size.Y * 0.43f, 260, 390) - _safeBottomOffset;
            _modalPanel.OffsetBottom = -90 - _safeBottomOffset;
        }
        else
        {
            _quickStripPanel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
            _quickStripPanel.OffsetLeft = -155;
            _quickStripPanel.OffsetRight = 155;
            _quickStripPanel.OffsetTop = 8 + _safeTopOffset;
            _quickStripPanel.OffsetBottom = 46 + _safeTopOffset;

            _toastPanel.OffsetTop = 54 + _safeTopOffset;
            _toastPanel.OffsetBottom = 82 + _safeTopOffset;

            _dockPanel.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
            _dockPanel.OffsetLeft = -210;
            _dockPanel.OffsetRight = 210;
            _dockPanel.OffsetTop = -84 - _safeBottomOffset;
            _dockPanel.OffsetBottom = -8 - _safeBottomOffset;

            _seedRibbonPanel.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
            _seedRibbonPanel.OffsetLeft = -210;
            _seedRibbonPanel.OffsetRight = 210;
            _seedRibbonPanel.OffsetTop = -122 - _safeBottomOffset;
            _seedRibbonPanel.OffsetBottom = -88 - _safeBottomOffset;

            _actionBubble.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
            _actionBubble.OffsetLeft = -210;
            _actionBubble.OffsetRight = 210;
            UpdateBubblePosition();

            _modalPanel.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
            _modalPanel.OffsetLeft = -240;
            _modalPanel.OffsetRight = 240;
            _modalPanel.OffsetTop = -Math.Clamp(size.Y * 0.62f, 240, 360) - _safeBottomOffset;
            _modalPanel.OffsetBottom = -86 - _safeBottomOffset;
        }
    }

    private static StyleBoxFlat MakeFlatStyle(Color bg, Color border, int borderWidth, int radius)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthBottom = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthLeft = borderWidth,
            BorderWidthRight = borderWidth,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            ContentMarginLeft = 6,
            ContentMarginRight = 6,
            ContentMarginTop = 3,
            ContentMarginBottom = 3
        };
    }

    private static Button MakeMainShortcutButton(string text, Color bg, Action onClick)
    {
        var btn = CreateActionButton(text, bg, 36, 11);
        btn.CustomMinimumSize = new Vector2(82, 36);
        btn.AddThemeStyleboxOverride("normal", MakeFlatStyle(new Color(bg.R, bg.G, bg.B, 0.94f), GoldTrim, 2, 9));
        btn.Pressed += onClick;
        return btn;
    }

    private static Button CreateActionButton(string text, Color bg, int height = 28, int fontSize = 11)
    {
        var btn = new Button { Text = text, CustomMinimumSize = new Vector2(0, height) };
        btn.AddThemeFontSizeOverride("font_size", fontSize);
        btn.AddThemeStyleboxOverride("normal", MakeFlatStyle(bg, bg.Darkened(0.25f), 1, 8));
        btn.AddThemeStyleboxOverride("hover", MakeFlatStyle(bg.Lightened(0.12f), GoldTrim, 1, 8));
        btn.AddThemeStyleboxOverride("pressed", MakeFlatStyle(bg.Darkened(0.15f), GoldTrim, 2, 8));
        btn.AddThemeStyleboxOverride("disabled", MakeFlatStyle(new Color("#9E9587"), new Color("#7D7569"), 1, 8));
        btn.AddThemeColorOverride("font_color", Colors.White);
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
        btn.AddThemeColorOverride("font_disabled_color", new Color("#EEE7D8"));
        return btn;
    }

    private static PanelContainer CreatePillPanel(Color bg, Color border, int radius, int padX)
    {
        var style = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthBottom = 2,
            BorderWidthTop = 2,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            ShadowColor = new Color(0.10f, 0.06f, 0.02f, 0.28f),
            ShadowSize = 8,
            ShadowOffset = new Vector2(0, 3),
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = 6,
            ContentMarginBottom = 6
        };
        return new PanelContainer().WithStyle(style);
    }
}

internal static class PanelExtensions
{
    public static PanelContainer WithStyle(this PanelContainer panel, StyleBox style)
    {
        panel.AddThemeStyleboxOverride("panel", style);
        return panel;
    }
}
