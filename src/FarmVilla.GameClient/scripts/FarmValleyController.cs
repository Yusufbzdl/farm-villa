using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmVilla.Core.Animals;
using FarmVilla.Core.Compost;
using FarmVilla.Core.Crops;
using FarmVilla.Core.Economy;
using FarmVilla.Core.Inventory;
using FarmVilla.Core.Localization;
using FarmVilla.Core.Production;
using FarmVilla.Core.Social;
using FarmVilla.Core.Water;
using FarmVilla.Data;
using FarmVilla.Data.Models;
using FarmVilla.Services;
using Godot;

namespace FarmVilla.GameClient;

/// <summary>
/// Full Farm Villa GameController:
/// - 7 distinct crops with level gating & gold feedback
/// - Water network with connectable channels & main valve toggle
/// - 5 production buildings (Mill, Bakery, Dairy, Jam Kitchen, Loom)
/// - Animal pens (Chicken, Cow, Sheep) + 3-tier Compost Station
/// - Daily Market Orders, Fair Leaderboard, Cosmetic Store & Auto-Save with UTC Offline Reconciliation
/// </summary>
public partial class FarmValleyController : Node3D
{
    private GameDataCatalog _catalog = new();
    private readonly Backpack _backpack = new(capacity: 20);
    private readonly Warehouse _warehouse = new(capacity: 100);
    private readonly PlayerProgression _progression = new(startingGold: 150);
    private readonly WaterNetwork _waterNetwork = new();
    private readonly CompostStation _compostStation = new();
    private readonly OfflineReconciliationService _offlineService = new();
    private readonly Dictionary<string, ProductionBuilding> _buildings = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AnimalPen> _animals = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _unlockedRegionIds = new(StringComparer.OrdinalIgnoreCase) { "eski_kaynak" };
    private readonly HashSet<string> _notifiedWarehouseFull = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DecorationSaveState> _placedDecorations = new();
    private readonly FestivalProgress _festival = new();
    private GameLanguage _language = GameLanguage.Turkish;
    private List<MarketOrder> _orders = new();
    private List<FarmQuest> _quests = new();

    private string TelemetryLogPath => ProjectSettings.GlobalizePath("user://farmvilla_telemetry.log");

    private DioramaBuilder.DioramaResult _diorama = new();
    private readonly List<PlotVisual> _plots = new();
    private ResponsiveHudController _hud = null!;
    private IsometricCameraRig _cameraRig = null!;
    private FarmerCharacter _farmer = null!;
    private FishingViewController _fishingView = null!;
    private CozyAudioFeedback _audio = null!;
    private bool _previewFishing;
    private WorldPopupManager _popups = null!;
    private DirectionalLight3D? _sunLight;
    private int _selectedPlotIndex = -1;
    private PlotVisual? _lastBubblePlot;
    private string? _lastBubbleSignature;
    private string _selectedCropId = "carrot";
    private string _activeRoofTheme = "terracotta";
    private int _farmhouseLevel = 1;
    private int _extraPlotsUnlocked;
    private bool _isVisitingNeighbor;
    private bool _waterPumpBuilt;
    private bool _resetPending;
    private double _pierFishingCooldown;
    private double _pondFishingCooldown;
    private double _orchardHarvestCooldown;
    private double _dailyGiftCooldown;
    private double _farmBellCooldown;
    private int _timeOfDayIndex = 2; // 0=Sabah, 1=Öğle, 2=Altın Saat, 3=Akşam
    private int _seasonIndex;
    private double _seasonTimer;
    private int _weatherIndex; // 0=Güneşli, 1=Yağmurlu, 2=Esintili
    private double _weatherTimer;
    private int _marketTick;
    private int _leaguePoints;
    private int _orderSequence = 4;
    private int _neighborLikes = 12;
    private long _saveVersion = 1;
    private readonly List<(Node3D Root, Vector3 BasePos, float Age)> _waterSplashes = new();
    private double _autoSaveTimer;
    private double _hudSummaryTimer;
    private double _ambientTime;
    private int _previewFrames;
    private bool _capturePreviewMode;
    private string _previewOutPath = @"c:\FARM\preview_current.png";
    private (float X, float Z, float Size)? _previewCam;

    private static readonly (string Key, string Label)[] Seasons =
    {
        ("Spring", "Bahar"),
        ("Summer", "Yaz"),
        ("Autumn", "Sonbahar")
    };

    private string SaveFilePath => ProjectSettings.GlobalizePath("user://farmvilla_save.json");

    private sealed class PlotVisual
    {
        public required CropPlot Logic { get; init; }
        public required Node3D PlotRoot { get; init; }
        public required MeshInstance3D SoilMesh { get; init; }
        public required Node3D FurrowGroup { get; init; }
        public required Node3D PlantGroup { get; init; }
        public required MeshInstance3D SelectionRing { get; init; }
        public required MeshInstance3D BranchCanal { get; init; }
        public required Node3D SprinklerHead { get; init; }
        public required Label3D ReadyBadge { get; init; }
        public required StandardMaterial3D SoilMaterial { get; init; }
        public required StandardMaterial3D WaterDotMaterial { get; init; }
        public required StandardMaterial3D BranchCanalMaterial { get; init; }
        public string RequiredRegionId { get; init; } = "eski_kaynak";
        public int ExtraPlotTier { get; init; } // 0 = base plot, 1..2 = purchasable land slot
        public int Elevation { get; init; }
        public bool IsTilled { get; set; }
        public bool IsWaterConnected { get; set; }
        public CropStage LastRenderedStage { get; set; } = CropStage.Empty;
        public string? LastRenderedCropId { get; set; }
        public bool LastRenderedDry { get; set; }
    }

    public override void _Ready()
    {
        LoadCatalog();
        SetupWaterNetwork();
        SetupProductionBuildings();
        SetupAnimalPens();
        _orders = OrderService.CreateStarterOrders();
        _quests = QuestService.CreateStarterQuests();

        _audio = new CozyAudioFeedback { Name = "CozyAudio" };
        AddChild(_audio);

        _popups = new WorldPopupManager { Name = "WorldPopups" };
        AddChild(_popups);

        _diorama = DioramaBuilder.BuildValley(this);
        BuildInteractivePlots();
        _farmer = FarmerCharacter.Create(this);
        _fishingView = new FishingViewController { Name = "FishingView" };
        AddChild(_fishingView);

        _cameraRig = GetNode<IsometricCameraRig>("IsometricCameraRig");
        _sunLight = GetNodeOrNull<DirectionalLight3D>("SunLight");
        _hud = GetNode<ResponsiveHudController>("ResponsiveHud");
        _cameraRig.IsPointerOverUi = pos => _hud.IsPointOverUi(pos);
        WireHudEvents();
        WireFishingEvents();

        var cliArgs = OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).ToArray();
        InitializeNewFeatures(cliArgs);
        _capturePreviewMode = cliArgs.Contains("--capture-preview");
        _previewFishing = _capturePreviewMode && cliArgs.Contains("--preview-fishing");
        var freshPreview = _capturePreviewMode && cliArgs.Contains("--preview-fresh");
        foreach (var arg in cliArgs)
        {
            if (arg.StartsWith("--preview-out=", StringComparison.Ordinal))
                _previewOutPath = arg["--preview-out=".Length..];
            else if (arg.StartsWith("--preview-cam=", StringComparison.Ordinal))
            {
                var parts = arg["--preview-cam=".Length..].Split(',');
                if (parts.Length == 3
                    && float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var cx)
                    && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var cz)
                    && float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var cs))
                    _previewCam = (cx, cz, cs);
            }
        }

        if (freshPreview)
            _warehouse.TryAddAll("compost_standard", 1);
        else
            LoadAndReconcileSave();
        ApplySeasonAtmosphere();
        ApplyStartupNewFeatureState();
        RefreshHud();
        if (_previewCam is { } pc)
            _cameraRig.SnapTo(new Vector3(pc.X, 0, pc.Z), pc.Size);
        if (_previewFishing)
        {
            _farmer.Visible = false;
            if (_diorama.PondRestingRod is not null) _diorama.PondRestingRod.Visible = false;
            _hud.SetFishingModeVisible(true);
            _fishingView.Enter("fishing_pond", "Balık Göleti", _diorama.PondDockEyePos, _diorama.PondLookTarget, _diorama.PondWaterSurfaceCenter, _diorama.PondWaterSurfaceY);
            _fishingView.ForceCastPreview();
        }
        TelemetryService.LogEvent(TelemetryLogPath, "Session", $"Started at Level {_progression.Level}, Gold {_progression.Gold}");
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _ambientTime += delta;
        _cameraRig.InputBlocked = _hud.IsModalOpen || _fishingView.IsActive || _featureHub.IsOpen;
        TickNewFeatures(delta);
        if (_diorama.WindmillBlades is not null)
            _diorama.WindmillBlades.RotateX(-dt * 0.72f);
        if (_diorama.WaterWheel is not null)
        {
            var wheelSpeed = _waterNetwork.Nodes["ana_vana"].IsValveOpen ? 1.35f : 0.45f;
            _diorama.WaterWheel.RotateX(-dt * wheelSpeed);
        }
        if (_diorama.StreamRipples is not null)
        {
            var flowOffset = (float)(_ambientTime * 1.1 % 3.8);
            _diorama.StreamRipples.Position = new Vector3(0, 0, flowOffset);
        }
        if (_diorama.ButterfliesOrbit is not null)
            _diorama.ButterfliesOrbit.RotateY(dt * 0.45f);
        if (_diorama.ValleyBirdsOrbit is not null)
            _diorama.ValleyBirdsOrbit.RotateY(-dt * 0.14f);
        if (_diorama.PondRippleRing is not null)
        {
            var rCycle = (float)(_ambientTime % 2.2) / 2.2f;
            var rScale = 0.65f + rCycle * 1.45f;
            _diorama.PondRippleRing.Scale = new Vector3(rScale, 1.0f, rScale);
        }
        if (_diorama.PondRippleRing2 is not null)
        {
            var rCycle2 = (float)((_ambientTime + 1.1) % 2.6) / 2.6f;
            var rScale2 = 0.55f + rCycle2 * 1.35f;
            _diorama.PondRippleRing2.Scale = new Vector3(rScale2, 1.0f, rScale2);
        }
        for (var f = 0; f < _diorama.PondFishNodes.Count; f++)
            _diorama.PondFishNodes[f].RotateY(dt * (0.42f + f * 0.14f));
        for (var p = 0; p < _plots.Count; p++)
        {
            var pl = _plots[p];
            if (!pl.PlotRoot.Visible || !pl.PlantGroup.Visible) continue;
            if (pl.Logic.IsReadyToHarvest)
            {
                var pulse = 1.0f + Mathf.Sin((float)_ambientTime * 2.8f + p * 0.6f) * 0.045f;
                pl.PlantGroup.Scale = new Vector3(pulse, pulse, pulse);
            }
            else if (pl.PlantGroup.Scale != Vector3.One)
            {
                pl.PlantGroup.Scale = Vector3.One;
            }
        }
        if (_diorama.WaterfallFoam is not null)
        {
            var pulse = 1.0f + Mathf.Sin((float)_ambientTime * 4.0f) * 0.08f;
            _diorama.WaterfallFoam.Scale = new Vector3(pulse, 1.0f, pulse);
        }
        var idxAnim = 0;
        foreach (var kv in _diorama.AnimalVisualGroups)
        {
            var bob = kv.Key.Equals("bee", StringComparison.OrdinalIgnoreCase)
                ? 0.08f + Mathf.Sin((float)_ambientTime * 5.2f + idxAnim) * 0.08f
                : Mathf.Abs(Mathf.Sin((float)_ambientTime * 2.0f + idxAnim * 1.1f)) * 0.045f;
            var swayZ = kv.Key.Equals("bee", StringComparison.OrdinalIgnoreCase)
                ? Mathf.Cos((float)_ambientTime * 3.1f + idxAnim) * 0.14f
                : Mathf.Sin((float)_ambientTime * 0.85f + idxAnim * 1.7f) * 0.08f;
            kv.Value.Position = new Vector3(swayZ, bob, 0);
            kv.Value.RotationDegrees = new Vector3(0, Mathf.Sin((float)_ambientTime * 0.45f + idxAnim) * 8f, 0);
            idxAnim++;
        }
        for (var i = _waterSplashes.Count - 1; i >= 0; i--)
        {
            var splash = _waterSplashes[i];
            var nextAge = splash.Age + dt;
            if (nextAge >= 0.75f)
            {
                splash.Root.QueueFree();
                _waterSplashes.RemoveAt(i);
            }
            else
            {
                var prog = nextAge / 0.75f;
                var arcY = Mathf.Sin(prog * Mathf.Pi) * 0.55f;
                splash.Root.Position = splash.BasePos + new Vector3(0, arcY, 0);
                splash.Root.Scale = Vector3.One * (1.0f + prog * 0.65f);
                _waterSplashes[i] = (splash.Root, splash.BasePos, nextAge);
            }
        }
        if (_diorama.RiverBoatNode is not null)
        {
            var baseBoat = _diorama.RiverBoatBasePos;
            _diorama.RiverBoatNode.Position = new Vector3(baseBoat.X, baseBoat.Y + Mathf.Sin((float)_ambientTime * 2.1f) * 0.08f, baseBoat.Z);
            _diorama.RiverBoatNode.RotationDegrees = new Vector3(Mathf.Sin((float)_ambientTime * 1.5f) * 2.5f, 14f, 0);
        }
        if (_diorama.ChimneySmokeGroup is not null)
        {
            var cycle = (float)(_ambientTime % 2.4) / 2.4f;
            _diorama.ChimneySmokeGroup.Position = new Vector3(1.45f, 4.45f + cycle * 0.7f, -1.0f);
            var s = 0.85f + cycle * 0.4f;
            _diorama.ChimneySmokeGroup.Scale = new Vector3(s, s, s);
        }

        _seasonTimer += delta;
        if (_seasonTimer >= 180.0)
        {
            _seasonTimer = 0;
            _seasonIndex = (_seasonIndex + 1) % Seasons.Length;
            ApplySeasonAtmosphere();
            _hud.ShowToast($"Yeni Mevsim: {Seasons[_seasonIndex].Label}");
            RefreshHud();
        }

        if (!_capturePreviewMode)
        {
            _weatherTimer += delta;
            if (_weatherTimer >= 95.0)
            {
                _weatherTimer = 0;
                _weatherIndex = (_weatherIndex + 1) % 3;
                if (_diorama.RainParticles is not null)
                    _diorama.RainParticles.Emitting = (_weatherIndex == 1);
                ApplySeasonAtmosphere();
                var wToast = _weatherIndex switch
                {
                    1 => "Hava Durumu: 🌧️ Yağmurlu — Tarlalar doğal olarak sulanıyor!",
                    2 => "Hava Durumu: 🍃 Serin Esintili",
                    _ => "Hava Durumu: ☀️ Güneşli"
                };
                _hud.ShowToast(wToast);
                RefreshHud();
            }
            if (_weatherIndex == 1)
            {
                for (var p = 0; p < _plots.Count; p++)
                {
                    var pl = _plots[p];
                    if (pl.PlotRoot.Visible && pl.IsTilled)
                        pl.Logic.WaterManually(delta * 3.5);
                }
            }
        }

        SimulateWorld(delta);
        _farmer.UpdateAnimation(dt);

        if (_hud.IsModalOpen)
        {
            _hudSummaryTimer += delta;
            if (_hudSummaryTimer >= 0.25)
            {
                _hudSummaryTimer = 0;
                RefreshDynamicTabSummary();
            }
        }

        if (_selectedPlotIndex >= 0 && _selectedPlotIndex < _plots.Count && _hud.IsBubbleOpen)
        {
            // Keep active plot bubble text fresh if crop matures while selected
            var sp = _plots[_selectedPlotIndex];
            if (sp.Logic.IsReadyToHarvest)
                OpenPlotActionBubble(sp);
        }

        if (_capturePreviewMode)
        {
            _previewFrames++;
            if (_previewFrames == 12)
            {
                GetViewport().GetTexture().GetImage().SavePng(_previewOutPath);
                GetTree().Quit();
            }
            return; // Preview runs never touch the player's save file
        }

        _autoSaveTimer += delta;
        if (_autoSaveTimer >= 15.0 && !_resetPending)
        {
            _autoSaveTimer = 0;
            SaveGame();
        }
    }

    public override void _Notification(int what)
    {
        if (_resetPending) return;
        if (what == NotificationWMCloseRequest || what == NotificationApplicationFocusOut || what == NotificationApplicationPaused)
        {
            SaveGame();
        }
    }

    public override void _ExitTree()
    {
        if (!_resetPending)
            SaveGame();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey esc && esc.Pressed && !esc.Echo && esc.Keycode == Key.Escape && _fishingView.IsActive)
        {
            _fishingView.Exit(_cameraRig.Camera);
            return;
        }
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            if (_cameraRig.IsGestureActive || _hud.IsModalOpen || _fishingView.IsActive || _featureHub.IsOpen) return;
            if (TryHandleMoveBuildingClick(mb.Position)) return;
            TryInteractAtScreenPos(mb.Position);
        }
    }

    private void WireFishingEvents()
    {
        _hud.FishingActionRequested += () => _fishingView.TriggerPrimaryAction();
        _hud.FishingExitRequested += () => _fishingView.Exit(_cameraRig.Camera);
        _fishingView.UiUpdated += (status, btnText, color, enabled) => _hud.UpdateFishingUi(status, btnText, color, enabled);
        _fishingView.SplashRequested += pos => SpawnWaterSplash(pos);
        _fishingView.ChimeRequested += () => _audio.PlayWaterChime();
        _fishingView.Exited += () =>
        {
            _farmer.Visible = true;
            if (_diorama.PondRestingRod is not null) _diorama.PondRestingRod.Visible = true;
            _hud.SetFishingModeVisible(false);
            _cameraRig.InputBlocked = _hud.IsModalOpen;
            RefreshHud();
        };
        _fishingView.FishCaught += spotId =>
        {
            if (!_backpack.CanFitAll(1))
            {
                _hud.ShowToast("Sırt çantası dolu; balığı ambara aktardıktan sonra tekrar dene!");
                return;
            }
            var goldReward = spotId == "fishing_pond" ? 15 : 12;
            var xpReward = spotId == "fishing_pond" ? 18 : 14;
            _backpack.TryAddAll("trout", 1);
            _progression.AddGold(goldReward);
            _progression.AddEarnedXp(xpReward, _catalog.Levels);
            RecordDailyWeeklyProgress("d_fish_2", 1);
            RecordDailyWeeklyProgress("w_fish_8", 1);
            var popupPos = spotId == "fishing_pond" ? _diorama.PondWaterSurfaceCenter : _diorama.PierWaterSurfaceCenter;
            _popups.Spawn(popupPos, $"+1 Alabalık (+{goldReward}A, +{xpReward} XP)", new Color("#7EE8FA"));
            _hud.ShowToast($"🎣 +1 Nehir Alabalığı (+{goldReward}A, +{xpReward} XP)");
            RefreshHud();
            SaveGame();
        };
    }

    private void EnterFirstPersonFishing(string spotId)
    {
        if (GuardReadOnlyVisit()) return;
        _hud.CloseAllPopups();
        _selectedPlotIndex = -1;
        UpdateSelectionRings();

        var isPond = spotId == "fishing_pond";
        var walkPos = isPond
            ? new Vector3(_diorama.PondDockEyePos.X, 0f, _diorama.PondDockEyePos.Z)
            : new Vector3(_diorama.PierDockEyePos.X - 0.6f, 0f, _diorama.PierDockEyePos.Z);
        var eyePos = isPond ? _diorama.PondDockEyePos : _diorama.PierDockEyePos;
        var lookTarget = isPond ? _diorama.PondLookTarget : _diorama.PierLookTarget;
        var waterCenter = isPond ? _diorama.PondWaterSurfaceCenter : _diorama.PierWaterSurfaceCenter;
        var waterY = isPond ? _diorama.PondWaterSurfaceY : _diorama.PierWaterSurfaceY;
        var label = isPond ? "Balık Göleti" : "Ahşap İskele";

        void StartView()
        {
            _farmer.Visible = false;
            if (_diorama.PondRestingRod is not null) _diorama.PondRestingRod.Visible = !isPond;
            _hud.SetFishingModeVisible(true);
            _cameraRig.InputBlocked = true;
            _fishingView.Enter(spotId, label, eyePos, lookTarget, waterCenter, waterY);
        }

        if (_capturePreviewMode) StartView();
        else _farmer.WalkTo(walkPos, performWorkAction: false, onArrive: StartView);
    }

    private void WireHudEvents()
    {
        _hud.CropSelected += OnCropSelected;
        _hud.BatchWaterRequested += OnBatchWater;
        _hud.BatchHarvestRequested += OnBatchHarvest;
        _hud.TransferToWarehouseRequested += OnTransferToWarehouse;
        _hud.SellAllWarehouseRequested += OnSellAllWarehouse;
        _hud.FulfillOrderRequested += OnFulfillOrder;
        _hud.RefreshOrdersRequested += OnRefreshOrders;
        _hud.BatchAnimalCareRequested += OnBatchAnimalCare;
        _hud.UpgradeBackpackRequested += OnUpgradeBackpack;
        _hud.UpgradeWarehouseRequested += OnUpgradeWarehouse;
        _hud.ToggleVisitNeighborRequested += OnToggleVisitNeighbor;
        _hud.LikeNeighborFarmRequested += OnLikeNeighborFarm;
        _hud.BuyCosmeticRequested += OnBuyCosmetic;
        _hud.UnlockOrFocusRegionRequested += OnUnlockOrFocusRegion;
        _hud.BuyExtraPlotRequested += OnBuyExtraPlot;
        _hud.PlaceDecorationRequested += OnPlaceDecoration;
        _hud.UpgradeFarmhouseRequested += OnUpgradeFarmhouse;
        _hud.ClaimQuestRequested += OnClaimQuest;
        _hud.ClaimFestivalTierRequested += OnClaimFestivalTier;
        _hud.ToggleMuteRequested += OnToggleMute;
        _hud.ToggleLanguageRequested += OnToggleLanguage;
        _hud.CycleTimeOfDayRequested += OnCycleTimeOfDay;
        _hud.DailyGiftRequested += OnClaimDailyGift;
        _hud.ResetSaveRequested += OnResetSave;
        _hud.ActionCardDismissed += () =>
        {
            _selectedPlotIndex = -1;
            UpdateSelectionRings();
        };
    }

    private void SimulateWorld(double delta)
    {
        var seasonKey = Seasons[_seasonIndex].Key;
        var connectedCount = 0;
        foreach (var plot in _plots)
        {
            if (!IsPlotUnlocked(plot)) continue;
            if (plot.IsWaterConnected) connectedCount++;
            var speedMult = plot.RequiredRegionId == "sis_bahceleri" ? 1.5 : 1.0;
            var indicator = plot.Logic.Tick(delta * speedMult, _waterNetwork, seasonKey);
            UpdatePlotVisual(plot, indicator, delta);
        }

        // Reservoir: stone well / mill creek refills reservoir; draw only happens when main valve is OPEN
        var valveOpen = _waterNetwork.Nodes["ana_vana"].IsValveOpen;
        if (_waterNetwork.Nodes.TryGetValue("ana_reservoir", out var resNode))
        {
            var sourceFlow = _waterPumpBuilt ? 1.45 : (_unlockedRegionIds.Contains("degirmen_deresi") ? 1.15 : 0.75);
            var activeDrawCount = valveOpen ? connectedCount : 0;
            _waterNetwork.StepReservoirBalance("ana_reservoir", activeDrawCount, sourceFlow, delta);
            if (_diorama.ReservoirWaterMesh is not null)
            {
                var ratio = Math.Max(0.08f, (float)(resNode.StoredWater / Math.Max(1.0, resNode.Capacity)));
                _diorama.ReservoirWaterMesh.Scale = new Vector3(1, ratio, 1);
            }
            if (_diorama.WellBucketWater is not null)
                _diorama.WellBucketWater.Visible = resNode.StoredWater > 1.0;
            if (_diorama.InteractivePins.TryGetValue("reservoir", out var resPin))
            {
                resPin.Visible = resNode.StoredWater < 30;
                resPin.Text = $"💧 {resNode.StoredWater:0}/{resNode.Capacity:0}";
            }
        }

        if (_diorama.InteractivePins.TryGetValue("valve", out var valvePin))
        {
            valvePin.Visible = !valveOpen;
            valvePin.Text = "⚙ Vana Kapalı";
        }

        if (_buildings.TryGetValue("mill", out var millBld))
            millBld.HasRoadAndWaterConnection = valveOpen;

        foreach (var kv in _animals)
        {
            var unlocked = IsAnimalUnlocked(kv.Key);
            if (_diorama.AnimalVisualGroups.TryGetValue(kv.Key, out var group))
                group.Visible = unlocked;
            if (_diorama.AnimalExtraMembers.TryGetValue(kv.Key, out var extraMembers))
            {
                for (var m = 0; m < extraMembers.Count; m++)
                    extraMembers[m].Visible = unlocked && (kv.Value.AnimalCount >= m + 2);
            }

            if (unlocked)
                kv.Value.Tick(delta);

            if (_diorama.AnimalWastePiles.TryGetValue(kv.Key, out var wastePile))
                wastePile.Visible = unlocked && kv.Value.PendingWaste > 0;

            var spotKey = kv.Key switch
            {
                "chicken" => "coop",
                "cow" => "cow_barn",
                "sheep" => "sheep_pen",
                "pig" => "pig_pen",
                _ => "apiary"
            };
            if (_diorama.InteractivePins.TryGetValue(spotKey, out var pin))
            {
                var emoji = kv.Key switch { "chicken" => "🥚", "cow" => "🥛", "sheep" => "🐑", "pig" => "🐷", _ => "🍯" };
                if (!unlocked)
                {
                    pin.Visible = false;
                }
                else if (kv.Value.PendingOutput > 0)
                {
                    pin.Visible = true;
                    pin.Text = $"{emoji} ★ +{kv.Value.PendingOutput}";
                    pin.Modulate = new Color("#FFE07A");
                }
                else if (kv.Value.State != AnimalHealthState.Happy)
                {
                    pin.Visible = true;
                    pin.Text = $"{emoji} ! Bakım";
                    pin.Modulate = new Color("#FF9A9E");
                }
                else
                {
                    pin.Visible = false;
                }
            }
        }

        foreach (var kv in _buildings)
        {
            var delivered = kv.Value.Tick(delta, _warehouse);
            if (delivered > 0)
            {
                _notifiedWarehouseFull.Remove(kv.Key);
                if (kv.Value.LastCompletedXp > 0)
                    _progression.AddEarnedXp(kv.Value.LastCompletedXp, _catalog.Levels);
                if (!_capturePreviewMode) _audio.PlayCoinChime();
            }
            if (kv.Value.LastStatus == ProductionStatus.OutputWarehouseFull && _notifiedWarehouseFull.Add(kv.Key))
            {
                _hud.ShowToast(LocalizationService.Get("msg.warehouse_paused", _language));
            }
            if (_diorama.InteractivePins.TryGetValue(kv.Key, out var pin))
            {
                var icon = kv.Key switch { "bakery" => "🍞", "mill" => "⚙", "dairy" => "🧀", "loom" => "🧵", _ => "🍓" };
                if (kv.Value.LastStatus == ProductionStatus.OutputWarehouseFull)
                {
                    pin.Visible = true;
                    pin.Text = $"{icon} ! Dolu";
                    pin.Modulate = new Color("#FF9A9E");
                }
                else if (kv.Value.Queue.Count > 0 && !kv.Value.HasRoadAndWaterConnection)
                {
                    pin.Visible = true;
                    pin.Text = $"{icon} Su Yok";
                    pin.Modulate = new Color("#FF9A9E");
                }
                else if (kv.Value.Queue.Count > 0)
                {
                    pin.Visible = true;
                    pin.Text = $"{icon} %{Math.Clamp((int)(kv.Value.Queue[0].ElapsedSeconds / Math.Max(0.1, kv.Value.Queue[0].Recipe.DurationSeconds) * 100), 0, 99)}";
                    pin.Modulate = new Color("#FFE07A");
                }
                else
                {
                    pin.Visible = false;
                }
            }
        }

        _compostStation.Tick(delta);
        for (var c = 0; c < _diorama.CompostBinHeaps.Count; c++)
        {
            var heap = _diorama.CompostBinHeaps[c];
            var fill = c switch
            {
                0 => _compostStation.ActiveBatches > 0 ? 1.0f : 0.35f,
                1 => _compostStation.ActiveBatches > 0 ? 0.85f : 0.28f,
                _ => _compostStation.ReadyStandardCompost > 0 ? 1.1f : 0.25f
            };
            heap.Scale = new Vector3(1, fill, 1);
        }
        if (_diorama.InteractivePins.TryGetValue("compost", out var compPin))
        {
            if (_compostStation.ReadyStandardCompost > 0)
            {
                compPin.Visible = true;
                compPin.Text = $"♻ ★ +{ _compostStation.ReadyStandardCompost }";
                compPin.Modulate = new Color("#FFE07A");
            }
            else if (_compostStation.ActiveBatches > 0)
            {
                compPin.Visible = true;
                compPin.Text = $"♻ ({_compostStation.ActiveBatches})";
                compPin.Modulate = new Color("#B8E986");
            }
            else
            {
                compPin.Visible = false;
            }
        }
        foreach (var staticPinKey in new[] { "farmhouse", "warehouse", "market", "greenhouse", "well" })
        {
            if (_diorama.InteractivePins.TryGetValue(staticPinKey, out var sp))
                sp.Visible = false;
        }

        if (_pierFishingCooldown > 0) _pierFishingCooldown = Math.Max(0, _pierFishingCooldown - delta);
        if (_diorama.InteractivePins.TryGetValue("pier", out var pierPin))
        {
            pierPin.Visible = _pierFishingCooldown <= 0;
            pierPin.Text = "🎣 Balık";
            pierPin.Modulate = new Color("#7EE8FA");
        }

        if (_pondFishingCooldown > 0) _pondFishingCooldown = Math.Max(0, _pondFishingCooldown - delta);
        if (_diorama.InteractivePins.TryGetValue("fishing_pond", out var pondPin))
        {
            pondPin.Visible = _pondFishingCooldown <= 0;
            pondPin.Text = "🎣 Gölet";
            pondPin.Modulate = new Color("#7EE8FA");
        }

        if (_orchardHarvestCooldown > 0) _orchardHarvestCooldown = Math.Max(0, _orchardHarvestCooldown - delta);
        if (_dailyGiftCooldown > 0) _dailyGiftCooldown = Math.Max(0, _dailyGiftCooldown - delta);
        if (_farmBellCooldown > 0) _farmBellCooldown = Math.Max(0, _farmBellCooldown - delta);
        if (_diorama.InteractivePins.TryGetValue("farm_bell", out var bellPin))
        {
            bellPin.Visible = _farmBellCooldown <= 0;
            bellPin.Text = "🔔 Çan";
            bellPin.Modulate = new Color("#FFE07A");
        }
        _hud.UpdateDailyGiftButton(_dailyGiftCooldown <= 0, (int)Math.Ceiling(_dailyGiftCooldown));
        if (_diorama.InteractivePins.TryGetValue("orchard", out var orchardPin))
        {
            var orchardOpen = _unlockedRegionIds.Contains("gunes_teraslari");
            orchardPin.Visible = orchardOpen && _orchardHarvestCooldown <= 0;
            orchardPin.Text = "🍎 Elma";
            orchardPin.Modulate = new Color("#FFB0C4");
        }
    }

    private bool IsAnimalUnlocked(string animalId) =>
        _animals.TryGetValue(animalId, out var pen) && _progression.Level >= pen.Definition.UnlockLevel;

    private void LoadCatalog()
    {
        // Primary: load from Godot res://assets/data/ (works on Android, iOS, and exported Windows PC)
        var jsonMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var fileName in GameDataLoader.RequiredFiles)
        {
            var resPath = $"res://assets/data/{fileName}";
            if (Godot.FileAccess.FileExists(resPath))
            {
                using var fa = Godot.FileAccess.Open(resPath, Godot.FileAccess.ModeFlags.Read);
                if (fa is not null) jsonMap[fileName] = fa.GetAsText();
            }
        }

        if (jsonMap.Count == GameDataLoader.RequiredFiles.Length)
        {
            var (cat, iss) = GameDataLoader.LoadFromJsonMap(jsonMap);
            _catalog = cat;
            foreach (var issue in iss)
                GD.PrintErr($"[DataIssue] {issue.FileName} ({issue.EntryId}): {issue.Message}");
            return;
        }

        var dataDir = ProjectSettings.GlobalizePath("res://../../data");
        if (!Directory.Exists(dataDir))
            dataDir = Path.Combine(AppContext.BaseDirectory, "data");

        var (catalog, issues) = GameDataLoader.LoadFromDirectory(dataDir);
        _catalog = catalog;
        foreach (var issue in issues)
            GD.PrintErr($"[DataIssue] {issue.FileName} ({issue.EntryId}): {issue.Message}");
    }

    private bool IsPlotUnlocked(PlotVisual plot) =>
        _unlockedRegionIds.Contains(plot.RequiredRegionId) && plot.ExtraPlotTier <= _extraPlotsUnlocked;

    private void SetupWaterNetwork()
    {
        _waterNetwork.AddNode(new WaterNode { Id = "eski_kuyu", Kind = WaterNodeKind.Source, Elevation = 0 });
        _waterNetwork.AddNode(new WaterNode { Id = "ana_reservoir", Kind = WaterNodeKind.Reservoir, Elevation = 0, Capacity = 200, StoredWater = 200 });
        _waterNetwork.AddNode(new WaterNode { Id = "ana_vana", Kind = WaterNodeKind.Valve, Elevation = 0, IsValveOpen = true });
        _waterNetwork.AddNode(new WaterNode { Id = "ana_kanal", Kind = WaterNodeKind.Channel, Elevation = 0 });
        _waterNetwork.AddNode(new WaterNode { Id = "water_pump", Kind = WaterNodeKind.Pump, Elevation = 0, PumpMaxLift = 2 });
        _waterNetwork.Connect("eski_kuyu", "ana_reservoir");
        _waterNetwork.Connect("ana_reservoir", "ana_vana");
        _waterNetwork.Connect("ana_vana", "ana_kanal");
    }

    private void SetupProductionBuildings()
    {
        foreach (var id in new[] { "mill", "bakery", "dairy", "jam_kitchen", "loom" })
        {
            if (_catalog.Buildings.TryGetValue(id, out var def))
                _buildings[id] = new ProductionBuilding { Definition = def };
        }
    }

    private void SetupAnimalPens()
    {
        foreach (var id in new[] { "chicken", "cow", "sheep", "pig", "bee" })
        {
            if (_catalog.Animals.TryGetValue(id, out var def))
                _animals[id] = new AnimalPen { Id = $"pen_{id}", Definition = def };
        }
    }

    private void BuildInteractivePlots()
    {
        var soilMatTemplate = PbrMaterialFactory.Create("farm_soil", new Color(1.45f, 1.25f, 1.05f), 2.4f, 0.90f, 1.0f, triplanar: false);
        var frameMat = PbrMaterialFactory.Create("oak_planks", new Color("#A6774A"), 1.0f, 0.85f, 0.9f, triplanar: false);

        (float X, float Y, float Z, int Elev, string RegionId, bool StartConn, int ExtraTier)[] specs =
        {
            // Eski Kaynak (8 base plots + 2 purchasable plots = 10 arsalar, geniş 3.1-3.2 birim aralıklı!)
            (-4.2f, 0.0f,  4.5f, 0, "eski_kaynak", true, 0),
            (-1.1f, 0.0f,  4.5f, 0, "eski_kaynak", true, 0),
            ( 2.0f, 0.0f,  4.5f, 0, "eski_kaynak", true, 0),
            (-4.2f, 0.0f,  7.7f, 0, "eski_kaynak", true, 0),
            (-1.1f, 0.0f,  7.7f, 0, "eski_kaynak", false, 0),
            ( 2.0f, 0.0f,  7.7f, 0, "eski_kaynak", false, 0),
            (-4.2f, 0.0f, 10.9f, 0, "eski_kaynak", false, 0),
            (-1.1f, 0.0f, 10.9f, 0, "eski_kaynak", false, 0),
            // Extra purchasable land plots in Eski Kaynak
            ( 2.0f, 0.0f, 10.9f, 0, "eski_kaynak", false, 1),
            (-1.1f, 0.0f, 14.1f, 0, "eski_kaynak", false, 2),
            // Güneş Terasları (6 plots — all grouped cleanly on the sunny east terrace)
            (12.2f, 0.76f,  8.2f, 1, "gunes_teraslari", false, 0),
            (15.4f, 0.76f,  8.2f, 1, "gunes_teraslari", false, 0),
            (18.6f, 0.76f,  8.2f, 1, "gunes_teraslari", false, 0),
            (12.2f, 0.76f, 11.4f, 1, "gunes_teraslari", false, 0),
            (15.4f, 0.76f, 11.4f, 1, "gunes_teraslari", false, 0),
            (18.6f, 0.76f, 11.4f, 1, "gunes_teraslari", false, 0),
            // Çınar Avlusu (4 feed-crop plots framing the livestock meadow)
            (-26.5f, 0.0f, 12.0f, 0, "cinar_avlusu", false, 0),
            (-26.5f, 0.0f, 15.2f, 0, "cinar_avlusu", false, 0),
            (-14.5f, 0.0f, 21.8f, 0, "cinar_avlusu", false, 0),
            (-11.2f, 0.0f, 21.8f, 0, "cinar_avlusu", false, 0),
            // Değirmen Deresi (4 creek plots)
            (11.2f, 0.0f, -1.8f, 0, "degirmen_deresi", false, 0),
            (14.2f, 0.0f, -1.8f, 0, "degirmen_deresi", false, 0),
            (17.5f, 1.5f, -6.5f, 1, "degirmen_deresi", false, 0),
            (20.6f, 1.5f, -6.5f, 1, "degirmen_deresi", false, 0),
            // Zeytin & Bağ Tepesi (4 hill plots)
            (-29.5f, 0.9f, -14.2f, 1, "zeytin_tepesi", false, 0),
            (-26.2f, 0.9f, -18.5f, 1, "zeytin_tepesi", false, 0),
            (-22.8f, 0.9f, -18.5f, 1, "zeytin_tepesi", false, 0),
            (-29.5f, 0.9f, -17.5f, 1, "zeytin_tepesi", false, 0),
            // Sis Bahçeleri (4 greenhouse plots beside twin glasshouses)
            ( 2.1f, 1.2f,  -5.8f, 1, "sis_bahceleri", false, 0),
            ( 2.1f, 1.2f,  -8.8f, 1, "sis_bahceleri", false, 0),
            ( 2.1f, 1.2f, -11.8f, 1, "sis_bahceleri", false, 0),
            (-0.2f, 1.2f, -14.4f, 1, "sis_bahceleri", false, 0),
            // Altın Tahıl Ovası (6 golden plain plots)
            (10.5f, 0.0f, 21.8f, 0, "altin_ovasi", false, 0),
            (13.6f, 0.0f, 21.8f, 0, "altin_ovasi", false, 0),
            (10.5f, 0.0f, 25.0f, 0, "altin_ovasi", false, 0),
            (13.6f, 0.0f, 25.0f, 0, "altin_ovasi", false, 0),
            (16.8f, 0.0f, 26.8f, 0, "altin_ovasi", false, 0),
            (20.0f, 0.0f, 26.8f, 0, "altin_ovasi", false, 0),
            // Vadi Konağı & Seyir (4 estate garden plots)
            (-6.8f,  1.4f, -22.2f, 1, "vadi_konagi", false, 0),
            (-6.8f,  1.4f, -25.4f, 1, "vadi_konagi", false, 0),
            (-16.2f, 1.4f, -22.2f, 1, "vadi_konagi", false, 0),
            (-16.2f, 1.4f, -25.4f, 1, "vadi_konagi", false, 0)
        };

        for (var i = 0; i < specs.Length; i++)
        {
            var s = specs[i];
            var plotNodeId = $"plot_water_{i}";
            _waterNetwork.AddNode(new WaterNode { Id = plotNodeId, Kind = WaterNodeKind.PlotEndpoint, Elevation = s.Elev });
            if (s.StartConn) _waterNetwork.Connect("ana_kanal", plotNodeId);

            var plotRoot = new Node3D
            {
                Name = $"PlotRoot_{i}",
                Position = DioramaBuilder.ExpandPos(s.X, s.Y, s.Z),
                Scale = Vector3.One * DioramaBuilder.ModelScale,
                Visible = _unlockedRegionIds.Contains(s.RegionId) && s.ExtraTier <= _extraPlotsUnlocked
            };
            AddChild(plotRoot);

            // 3.0m x 3.0m soil bed (1.50f * 2.0 ModelScale = 3.0m) with 4-piece raised stone & timber curb walls
            var stoneBorderMat = PbrMaterialFactory.Create("stone_wall", new Color("#B4AA98"), 0.5f, 0.9f, 0.7f, triplanar: false);
            plotRoot.AddChild(new MeshInstance3D
            {
                Name = $"PlotStoneBase_{i}",
                Position = new Vector3(0, 0.04f, 0),
                Mesh = new BoxMesh { Size = new Vector3(1.74f, 0.08f, 1.74f) },
                MaterialOverride = stoneBorderMat
            });
            // Raised timber curb walls framing recessed soil bed
            plotRoot.AddChild(new MeshInstance3D { Name = $"CurbN_{i}", Position = new Vector3(0, 0.14f, -0.78f), Mesh = new BoxMesh { Size = new Vector3(1.66f, 0.16f, 0.10f) }, MaterialOverride = frameMat });
            plotRoot.AddChild(new MeshInstance3D { Name = $"CurbS_{i}", Position = new Vector3(0, 0.14f,  0.78f), Mesh = new BoxMesh { Size = new Vector3(1.66f, 0.16f, 0.10f) }, MaterialOverride = frameMat });
            plotRoot.AddChild(new MeshInstance3D { Name = $"CurbW_{i}", Position = new Vector3(-0.78f, 0.14f, 0), Mesh = new BoxMesh { Size = new Vector3(0.10f, 0.16f, 1.46f) }, MaterialOverride = frameMat });
            plotRoot.AddChild(new MeshInstance3D { Name = $"CurbE_{i}", Position = new Vector3( 0.78f, 0.14f, 0), Mesh = new BoxMesh { Size = new Vector3(0.10f, 0.16f, 1.46f) }, MaterialOverride = frameMat });

            var soilMat = (StandardMaterial3D)soilMatTemplate.Duplicate();
            var soilMesh = new MeshInstance3D
            {
                Name = $"PlotSoil_{i}",
                Position = new Vector3(0, 0.12f, 0),
                Mesh = new BoxMesh { Size = new Vector3(1.48f, 0.10f, 1.48f) },
                MaterialOverride = soilMat
            };
            plotRoot.AddChild(soilMesh);

            var furrowGroup = new Node3D { Name = $"Furrows_{i}", Visible = false };
            plotRoot.AddChild(furrowGroup);
            foreach (var rz in new[] { -0.44f, 0f, 0.44f })
            {
                furrowGroup.AddChild(new MeshInstance3D
                {
                    Name = $"Ridge_{i}_{rz:0.0}",
                    Position = new Vector3(0, 0.18f, rz),
                    RotationDegrees = new Vector3(0, 0, 90),
                    Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.11f, Height = 1.38f, RadialSegments = 12 },
                    MaterialOverride = soilMat
                });
            }
            foreach (var clod in new[] { new Vector3(-0.60f, 0.18f, -0.60f), new Vector3(0.62f, 0.18f, -0.56f), new Vector3(-0.58f, 0.18f, 0.60f), new Vector3(0.60f, 0.18f, 0.58f) })
            {
                furrowGroup.AddChild(new MeshInstance3D
                {
                    Name = $"SoilClod_{i}_{clod.X:0.0}",
                    Position = clod,
                    Mesh = new SphereMesh { Radius = 0.06f, Height = 0.07f, RadialSegments = 8, Rings = 6 },
                    MaterialOverride = soilMat
                });
            }

            var waterDotMat = new StandardMaterial3D { AlbedoColor = new Color("#1AAAD4"), Roughness = 0.28f };
            plotRoot.AddChild(new MeshInstance3D
            {
                Name = $"WaterValve_{i}",
                Position = new Vector3(-0.74f, 0.23f, -0.74f),
                Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.08f, Height = 0.08f, RadialSegments = 12 },
                MaterialOverride = waterDotMat
            });

            var plantGroup = new Node3D { Name = $"PlotPlantGroup_{i}", Position = new Vector3(0, 0.24f, 0), Visible = false };
            plotRoot.AddChild(plantGroup);

            var selRing = new MeshInstance3D
            {
                Name = $"SelectionRing_{i}",
                Position = new Vector3(0, 0.03f, 0),
                Mesh = new BoxMesh { Size = new Vector3(1.88f, 0.06f, 1.88f) },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#F2B830"), EmissionEnabled = true, Emission = new Color("#F2B830"), EmissionEnergyMultiplier = 0.7f },
                Visible = false
            };
            plotRoot.AddChild(selRing);

            var branchCanalMat = new StandardMaterial3D { AlbedoColor = new Color("#1AAAD4"), Roughness = 0.22f };
            var branchCanal = new MeshInstance3D
            {
                Name = $"BranchCanal_{i}",
                Position = new Vector3(0.96f, 0.075f, 0),
                Mesh = new BoxMesh { Size = new Vector3(0.54f, 0.05f, 0.18f) },
                MaterialOverride = branchCanalMat,
                Visible = s.StartConn
            };
            branchCanal.AddChild(new MeshInstance3D
            {
                Name = $"BranchStone_{i}",
                Position = new Vector3(0f, -0.035f, 0f),
                Mesh = new BoxMesh { Size = new Vector3(0.76f, 0.06f, 0.34f) },
                MaterialOverride = frameMat
            });
            plotRoot.AddChild(branchCanal);

            var sprinkler = new Node3D
            {
                Name = $"SprinklerHead_{i}",
                Position = new Vector3(0.92f, 0.25f, -0.92f),
                Visible = s.StartConn
            };
            var nozzleMat = new StandardMaterial3D { AlbedoColor = new Color("#C88A32"), Metallic = 0.55f, Roughness = 0.35f };
            sprinkler.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.055f, Height = 0.22f, RadialSegments = 10 },
                MaterialOverride = nozzleMat
            });
            sprinkler.AddChild(new MeshInstance3D
            {
                Position = new Vector3(0, 0.12f, 0),
                Mesh = new BoxMesh { Size = new Vector3(0.28f, 0.04f, 0.04f) },
                MaterialOverride = nozzleMat
            });
            plotRoot.AddChild(sprinkler);

            var readyBadge = new Label3D
            {
                Text = "⛏ Sür",
                Position = new Vector3(0, 1.38f, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 26,
                OutlineSize = 5,
                Modulate = new Color("#F2D29B"),
                OutlineModulate = new Color("#1F1811"),
                PixelSize = 0.0085f,
                Visible = true
            };
            plotRoot.AddChild(readyBadge);

            _plots.Add(new PlotVisual
            {
                Logic = new CropPlot { Id = $"plot_{i}", WaterNodeId = plotNodeId },
                PlotRoot = plotRoot,
                SoilMesh = soilMesh,
                FurrowGroup = furrowGroup,
                PlantGroup = plantGroup,
                SelectionRing = selRing,
                BranchCanal = branchCanal,
                SprinklerHead = sprinkler,
                ReadyBadge = readyBadge,
                SoilMaterial = soilMat,
                WaterDotMaterial = waterDotMat,
                BranchCanalMaterial = branchCanalMat,
                RequiredRegionId = s.RegionId,
                ExtraPlotTier = s.ExtraTier,
                Elevation = s.Elev,
                IsWaterConnected = s.StartConn
            });
        }
    }

    private void TryInteractAtScreenPos(Vector2 screenPos)
    {
        var cam = _cameraRig.Camera;
        if (cam is null) return;

        // Priority 1: Check crisp 2D screen distance to overhead 3D Action Pins (easy tap for plots, houses & animals!)
        for (var i = 0; i < _plots.Count; i++)
        {
            var p = _plots[i];
            if (!p.PlotRoot.Visible || !p.ReadyBadge.Visible) continue;
            var pinScreen = cam.UnprojectPosition(p.ReadyBadge.GlobalPosition);
            if (pinScreen.DistanceTo(screenPos) <= 36f)
            {
                SelectAndActPlot(i, p);
                return;
            }
        }

        foreach (var spot in _diorama.Hotspots)
        {
            if (spot.Id.StartsWith("barrier_", StringComparison.OrdinalIgnoreCase))
            {
                var regId = spot.Id["barrier_".Length..];
                if (_unlockedRegionIds.Contains(regId)) continue;
            }
            var pinScreen = cam.UnprojectPosition(spot.PinPos);
            if (pinScreen.DistanceTo(screenPos) <= 40f)
            {
                _selectedPlotIndex = -1;
                UpdateSelectionRings();
                HandleBuildingClick(spot);
                return;
            }
        }

        // Priority 2: Direct raycast ONLY against interactive marked plots or interactive marked buildings
        var origin = cam.ProjectRayOrigin(screenPos);
        var dir = cam.ProjectRayNormal(screenPos);
        if (Mathf.Abs(dir.Y) < 0.0001f) return;

        for (var i = 0; i < _plots.Count; i++)
        {
            var p = _plots[i];
            if (!p.PlotRoot.Visible) continue;
            var plotPlaneY = p.PlotRoot.GlobalPosition.Y;
            var tp = (plotPlaneY - origin.Y) / dir.Y;
            if (tp < 0) continue;
            var plotHit = origin + dir * tp;
            var pos = p.PlotRoot.GlobalPosition;
            var halfExtent = 1.12f * DioramaBuilder.ModelScale;
            if (Mathf.Abs(plotHit.X - pos.X) <= halfExtent && Mathf.Abs(plotHit.Z - pos.Z) <= halfExtent)
            {
                SelectAndActPlot(i, p);
                return;
            }
        }

        foreach (var spot in _diorama.Hotspots)
        {
            if (spot.Id.StartsWith("barrier_", StringComparison.OrdinalIgnoreCase))
            {
                var regId = spot.Id["barrier_".Length..];
                if (_unlockedRegionIds.Contains(regId)) continue;
            }
            var ts = (spot.WorldPos.Y - origin.Y) / dir.Y;
            if (ts < 0) continue;
            var spotHit = origin + dir * ts;
            var dist = new Vector2(spotHit.X - spot.WorldPos.X, spotHit.Z - spot.WorldPos.Z).Length();
            if (dist <= spot.Radius)
            {
                _selectedPlotIndex = -1;
                UpdateSelectionRings();
                HandleBuildingClick(spot);
                return;
            }
        }

        // Empty terrain / un-marked decoration tapped -> dismiss cleanly with ZERO random popups!
        _selectedPlotIndex = -1;
        UpdateSelectionRings();
        _hud.DismissActionBubble();
    }

    private void SelectAndActPlot(int index, PlotVisual plot)
    {
        _selectedPlotIndex = index;
        UpdateSelectionRings();
        if (_hud.CurrentTool == ActiveTool.Select)
        {
            OpenPlotActionBubble(plot);
        }
        else
        {
            InteractWithPlot(plot);
        }
        RefreshHud();
    }

    private void OpenPlotActionBubble(PlotVisual plot)
    {
        var actions = new List<ContextualActionItem>();
        var cropName = plot.Logic.ActiveCrop?.DisplayName ?? (plot.IsTilled ? "Sürülü Tarla" : "Boş Tarla");
        string status;

        if (plot.Logic.IsReadyToHarvest)
        {
            status = $"{cropName} • Hasada hazır!";
            actions.Add(new ContextualActionItem("★ Hasat Et", new Color("#28803F"), () =>
            {
                HarvestSinglePlot(plot);
                OpenPlotActionBubble(plot);
                RefreshHud();
            }));
            actions.Add(new ContextualActionItem("Tümünü Hasat", new Color("#B87333"), () =>
            {
                OnBatchHarvest();
                _hud.DismissActionBubble();
            }));
        }
        else if (!plot.IsTilled)
        {
            status = "Toprak sürülmemiş • Önce sür";
            actions.Add(new ContextualActionItem("⛏ Toprağı Sür", new Color("#6B442A"), () =>
            {
                TillSinglePlot(plot);
                OpenPlotActionBubble(plot);
                RefreshHud();
            }));
        }
        else if (plot.Logic.ActiveCrop is null)
        {
            var selCropName = GetItemDisplayName(_selectedCropId);
            var cost = _catalog.Crops.TryGetValue(_selectedCropId, out var c) ? c.SeedCostGold : 5;
            status = $"Ekime hazır • Seçili: {selCropName} ({cost}A)";
            foreach (var cropDef in _catalog.Crops.Values
                         .Where(def => _progression.Level >= def.UnlockLevel)
                         .OrderByDescending(def => def.Id.Equals(_selectedCropId, StringComparison.OrdinalIgnoreCase))
                         .ThenBy(def => def.UnlockLevel))
            {
                var cId = cropDef.Id;
                var isSelected = cId.Equals(_selectedCropId, StringComparison.OrdinalIgnoreCase);
                var btnColor = isSelected ? new Color("#28803F") : new Color("#4F7D3B");
                actions.Add(new ContextualActionItem($"{cropDef.DisplayName} ({cropDef.SeedCostGold}A)", btnColor, () =>
                {
                    _selectedCropId = cId;
                    PlantSinglePlot(plot, cId);
                    OpenPlotActionBubble(plot);
                    RefreshHud();
                }, Enabled: _progression.Gold >= cropDef.SeedCostGold));
            }
        }
        else
        {
            var rem = Math.Max(0, plot.Logic.EffectiveGrowthDurationSeconds - plot.Logic.GrowthElapsedSeconds);
            status = $"Kalan: {rem:0} sn • Nem: {plot.Logic.Moisture:0}%";
            if (plot.Logic.Moisture < 90)
            {
                actions.Add(new ContextualActionItem("💧 Sula", new Color("#1AAAD4"), () =>
                {
                    WaterSinglePlot(plot);
                    OpenPlotActionBubble(plot);
                    RefreshHud();
                }));
            }
            if (plot.Logic.AppliedCompost is null)
            {
                var hasComp = _warehouse.GetQuantity("compost_standard") + _warehouse.GetQuantity("compost_enriched") + _warehouse.GetQuantity("compost_gold") > 0;
                actions.Add(new ContextualActionItem("♻ Kompost Ver", new Color("#7A5230"), () =>
                {
                    OnApplyCompost();
                    OpenPlotActionBubble(plot);
                }, Enabled: hasComp));
            }
        }

        if (!plot.IsWaterConnected)
        {
            actions.Add(new ContextualActionItem("💧 Kanal (25A)", new Color("#2E7D8C"), () =>
            {
                OnConnectSelectedPlotWater();
                OpenPlotActionBubble(plot);
            }, Enabled: _progression.Gold >= 25));
        }

        var title = $"Tarla: {cropName}";
        var signature = $"{title}|{status}|{string.Join('|', actions.Select(action => $"{action.Label}:{action.Enabled}:{action.Color.ToHtml()}"))}";
        if (_hud.IsBubbleOpen && ReferenceEquals(_lastBubblePlot, plot) && _lastBubbleSignature == signature)
            return;

        _lastBubblePlot = plot;
        _lastBubbleSignature = signature;
        _hud.ShowContextualActions(title, status, actions);
    }

    private void UpdateSelectionRings()
    {
        for (var i = 0; i < _plots.Count; i++)
            _plots[i].SelectionRing.Visible = (i == _selectedPlotIndex);
    }

    private void UpdateWaterCanalVisuals()
    {
        var open = _waterNetwork.Nodes["ana_vana"].IsValveOpen;
        if (_diorama.MainCanalWaterMat is not null)
            _diorama.MainCanalWaterMat.AlbedoColor = open ? new Color("#1AAAD4") : new Color("#8A8275");
        if (_diorama.CanalWaterShaderMat is not null)
        {
            _diorama.CanalWaterShaderMat.SetShaderParameter("flow_speed", open ? 0.55f : 0.0f);
            _diorama.CanalWaterShaderMat.SetShaderParameter("shallow_color", open ? new Color(0.42f, 0.84f, 0.87f, 0.78f) : new Color(0.55f, 0.52f, 0.45f, 0.45f));
            _diorama.CanalWaterShaderMat.SetShaderParameter("deep_color", open ? new Color(0.12f, 0.44f, 0.62f, 0.90f) : new Color(0.42f, 0.40f, 0.35f, 0.55f));
        }
        if (_diorama.ValveHandleMat is not null)
            _diorama.ValveHandleMat.AlbedoColor = open ? new Color("#B87333") : new Color("#C85A32");
    }

    private void HandleBuildingClick(DioramaBuilder.BuildingHotspot spot)
    {
        _farmer.WalkTo(spot.WorldPos, performWorkAction: false);
        var actions = new List<ContextualActionItem>();
        string title = spot.Title;
        string status = "";

        switch (spot.Id)
        {
            case "well":
                var wRes = _waterNetwork.Nodes["ana_reservoir"];
                status = $"Rezervuar suyu: {wRes.StoredWater:0}/{wRes.Capacity:0}";
                actions.Add(new ContextualActionItem("💧 Rezervuarı Doldur", new Color("#1AAAD4"), () =>
                {
                    OnRefillReservoir();
                    SpawnWaterSplash(spot.WorldPos + new Vector3(0, 1.4f, 0));
                    _audio.PlayWaterChime();
                    HandleBuildingClick(spot);
                }));
                actions.Add(new ContextualActionItem("💧 Kuru Tarlaları Sula", new Color("#28803F"), () =>
                {
                    OnBatchWater();
                    HandleBuildingClick(spot);
                }));
                break;

            case "valve":
            case "reservoir":
                var valve = _waterNetwork.Nodes["ana_vana"];
                var resNode = _waterNetwork.Nodes["ana_reservoir"];
                var connCount = _plots.Count(p => p.IsWaterConnected);
                status = $"Vana: {(valve.IsValveOpen ? "Açık" : "Kapalı")} • Su: {resNode.StoredWater:0}/{resNode.Capacity:0} • Bağlı: {connCount}";
                actions.Add(new ContextualActionItem(valve.IsValveOpen ? "⚙ Vanayı Kapat" : "⚙ Vanayı Aç", new Color("#B87333"), () =>
                {
                    OnToggleMainValve();
                    HandleBuildingClick(spot);
                }));
                actions.Add(new ContextualActionItem("💧 Doldur", new Color("#1AAAD4"), () =>
                {
                    OnRefillReservoir();
                    HandleBuildingClick(spot);
                }));
                if (!_waterPumpBuilt)
                {
                    actions.Add(new ContextualActionItem("⚡ Pompa (60A)", new Color("#28803F"), () =>
                    {
                        OnBuildWaterPump();
                        HandleBuildingClick(spot);
                    }, Enabled: _progression.Gold >= 60));
                }
                break;

            case "bakery":
            case "mill":
            case "dairy":
            case "loom":
            case "jam_kitchen":
                if (_buildings.TryGetValue(spot.Id, out var bld))
                {
                    title = $"{bld.Definition.DisplayName} • Sv.{bld.Level}";
                    status = $"{bld.GetReadableStatusMessage()} ({bld.Queue.Count}/{bld.EffectiveMaxQueueSlots})";
                    if (bld.Queue.Count > 0)
                    {
                        var head = bld.Queue[0];
                        var pct = (int)Math.Clamp(head.ElapsedSeconds / Math.Max(0.1, head.Recipe.DurationSeconds) * 100.0, 0, 100);
                        status += $" • {GetItemDisplayName(head.Recipe.OutputItemId)} %{pct}";
                    }
                    foreach (var rec in _catalog.Recipes.Values.Where(r => r.BuildingId.Equals(spot.Id, StringComparison.OrdinalIgnoreCase)))
                    {
                        var outName = GetItemDisplayName(rec.OutputItemId);
                        var hasAllInputs = rec.Inputs.All(inp => _warehouse.GetQuantity(inp.ItemId) >= inp.Quantity);
                        var reqStr = string.Join(", ", rec.Inputs.Select(inp => $"{GetItemDisplayName(inp.ItemId)} {_warehouse.GetQuantity(inp.ItemId)}/{inp.Quantity}"));
                        var suffix = hasAllInputs ? " ✓" : "";
                        var recId = rec.Id;
                        actions.Add(new ContextualActionItem($"{outName} ({reqStr}{suffix})", new Color("#3C7A89"), () =>
                        {
                            OnStartRecipe(recId);
                            HandleBuildingClick(spot);
                        }));
                    }
                    if (bld.CanUpgrade)
                    {
                        actions.Add(new ContextualActionItem($"⬆ Yükselt ({bld.NextUpgradeCostGold}A)", new Color("#B87333"), () =>
                        {
                            OnUpgradeBuilding(spot.Id);
                            HandleBuildingClick(spot);
                        }, Enabled: _progression.Gold >= bld.NextUpgradeCostGold));
                    }
                }
                break;

            case "warehouse":
            case "market":
                status = $"Çanta: {_backpack.UsedSpace}/{_backpack.Capacity} • Ambar: {_warehouse.UsedSpace}/{_warehouse.Capacity}";
                actions.Add(new ContextualActionItem("📦 Çanta → Ambar", new Color("#28803F"), () =>
                {
                    OnTransferToWarehouse();
                    HandleBuildingClick(spot);
                }, Enabled: _backpack.UsedSpace > 0));
                actions.Add(new ContextualActionItem("🪙 Ambarı Sat", new Color("#C85A32"), () =>
                {
                    OnSellAllWarehouse();
                    HandleBuildingClick(spot);
                }));
                actions.Add(new ContextualActionItem("📋 Siparişler", new Color("#8B5A2B"), () =>
                {
                    _hud.SelectTab(HudTab.WarehouseAndOrders);
                    _hud.OpenPanel();
                }));
                break;

            case "coop":
            case "cow_barn":
            case "sheep_pen":
            case "pig_pen":
            case "apiary":
                var animalKey = spot.Id switch
                {
                    "coop" => "chicken",
                    "cow_barn" => "cow",
                    "sheep_pen" => "sheep",
                    "pig_pen" => "pig",
                    _ => "bee"
                };
                if (_animals.TryGetValue(animalKey, out var pen))
                {
                    if (!IsAnimalUnlocked(animalKey))
                    {
                        status = $"Seviye {pen.Definition.UnlockLevel} gerektirir (Mevcut: Sv.{_progression.Level})";
                        actions.Add(new ContextualActionItem($"🔒 Sv.{pen.Definition.UnlockLevel} Gerekli", new Color("#7D7569"), () => { }, Enabled: false));
                    }
                    else
                    {
                        status = $"Sürü: {pen.AnimalCount}/{pen.MaxAnimalCount} • Açlık %{pen.Hunger:0} • Temizlik %{pen.Cleanliness:0} • Hazır: {pen.PendingOutput}";
                        actions.Add(new ContextualActionItem("🧼 Temizle", new Color("#3B8EA5"), () =>
                        {
                            pen.Clean();
                            HandleBuildingClick(spot);
                            RefreshHud();
                        }));
                        actions.Add(new ContextualActionItem($"🌾 Besle ({pen.RequiredFeedCount} {GetItemDisplayName(pen.Definition.FeedItemId)})", new Color("#28803F"), () =>
                        {
                            if (!pen.TryFeed(_warehouse))
                                _hud.ShowToast($"Yem eksik: {pen.RequiredFeedCount} {GetItemDisplayName(pen.Definition.FeedItemId)}");
                            HandleBuildingClick(spot);
                            RefreshHud();
                        }));
                        if (pen.PendingOutput > 0)
                        {
                            actions.Add(new ContextualActionItem($"★ Topla (+{pen.PendingOutput})", new Color("#B87333"), () =>
                            {
                                OnSmartAnimalCare(animalKey);
                                HandleBuildingClick(spot);
                            }));
                        }
                        if (pen.AnimalCount < pen.MaxAnimalCount)
                        {
                            var buyCost = pen.Definition.PurchaseGold;
                            actions.Add(new ContextualActionItem($"+1 Hayvan ({buyCost}A)", new Color("#5B784C"), () =>
                            {
                                if (pen.TryBuyExtraAnimal(_progression))
                                {
                                    _audio.PlayLevelUpChime();
                                    _hud.ShowToast($"{pen.Definition.DisplayName} sürüsü {pen.AnimalCount}/{pen.MaxAnimalCount} oldu!");
                                }
                                else
                                {
                                    _hud.ShowToast($"Ek hayvan için {buyCost} Altın gerekir.");
                                }
                                HandleBuildingClick(spot);
                                RefreshHud();
                            }, Enabled: _progression.Gold >= buyCost));
                        }
                    }
                }
                break;

            case "compost":
                status = $"Hazır: {_compostStation.ReadyStandardCompost} • Çalışıyor: {_compostStation.ActiveBatches}";
                actions.Add(new ContextualActionItem("♻ Başlat (2 Atık)", new Color("#6B4E35"), () =>
                {
                    OnStartCompost();
                    HandleBuildingClick(spot);
                }));
                actions.Add(new ContextualActionItem("📦 Hazırı Al", new Color("#28803F"), () =>
                {
                    OnCollectCompost();
                    HandleBuildingClick(spot);
                }, Enabled: _compostStation.ReadyStandardCompost > 0));
                actions.Add(new ContextualActionItem("✨ Zengin Kompost", new Color("#B87333"), () =>
                {
                    OnCraftEnrichedCompost();
                    HandleBuildingClick(spot);
                }));
                break;

            case "farmhouse":
                status = $"Ev Seviyesi: Sv.{_farmhouseLevel}/3";
                if (_farmhouseLevel < 3)
                {
                    var fCost = _farmhouseLevel * 100;
                    actions.Add(new ContextualActionItem($"🏠 Yükselt ({fCost}A)", new Color("#B87333"), () =>
                    {
                        OnUpgradeFarmhouse();
                        HandleBuildingClick(spot);
                    }, Enabled: _progression.Gold >= fCost));
                }
                actions.Add(new ContextualActionItem("🗺 Bölgeler & Dekor", new Color("#28803F"), () =>
                {
                    _hud.SelectTab(HudTab.Regions);
                    _hud.OpenPanel();
                }));
                break;

            case "greenhouse":
                status = "Sis Bahçeleri çift iklim serası: Ekinler %50 daha hızlı büyür.";
                actions.Add(new ContextualActionItem("💧 Kuruları Sula", new Color("#1AAAD4"), () => OnBatchWater()));
                actions.Add(new ContextualActionItem("★ Hasat Et", new Color("#28803F"), () => OnBatchHarvest()));
                break;

            case "pier":
                status = "Nehir berrak! Çiftçinin gözünden bakıp olta atabilirsin. Kova ve yem iskelede hazır.";
                actions.Add(new ContextualActionItem("👁🎣 Balık Tut (Gözünden)", new Color("#2694B8"), () =>
                {
                    EnterFirstPersonFishing("pier");
                }));
                break;

            case "farm_bell":
                status = _farmBellCooldown <= 0
                    ? "Bereket Çanı çalmaya hazır! Hayvanları sevindir ve XP kazan."
                    : $"Çan dinleniyor ({_farmBellCooldown:0} sn)";
                actions.Add(new ContextualActionItem("🔔 Bereket Çanını Çal (+12 XP)", new Color("#C8962E"), () =>
                {
                    if (GuardReadOnlyVisit() || _farmBellCooldown > 0) return;
                    void RingBell()
                    {
                        _farmBellCooldown = 90.0;
                        foreach (var kv in _animals)
                        {
                            if (IsAnimalUnlocked(kv.Key))
                                kv.Value.Clean();
                        }
                        _progression.AddGold(10);
                        _progression.AddEarnedXp(12, _catalog.Levels);
                        _audio.PlayWaterChime();
                        _popups.Spawn(spot.WorldPos, "🔔 Bereket! (+10A, +12 XP)", new Color("#FFE07A"));
                        _hud.ShowToast("Bereket Çanı çaldı! Tüm hayvanlar tertemiz ve mutlu!");
                        HandleBuildingClick(spot);
                        RefreshHud();
                    }
                    if (_capturePreviewMode) RingBell();
                    else _farmer.WalkTo(spot.WorldPos, performWorkAction: true, workTool: FarmerWorkTool.Harvest, onArrive: RingBell);
                }, Enabled: _farmBellCooldown <= 0));
                break;

            case "fishing_pond":
                status = "Büyük balık göleti! İskelede kova ve yem hazır. Çiftçinin gözünden balık tut!";
                actions.Add(new ContextualActionItem("👁🎣 Balık Tut (Gözünden)", new Color("#2694B8"), () =>
                {
                    EnterFirstPersonFishing("fishing_pond");
                }));
                break;

            case "island_orange_island":
            case "island_cherry_island":
            case "island_mango_island":
                EnterIslandPreview(spot.Id["island_".Length..], snapCamera: false);
                return;

            case "orchard":
                if (!_unlockedRegionIds.Contains("gunes_teraslari"))
                {
                    status = "Güneş Terasları (Sv.3) açıldığında elma hasadı başlar.";
                    actions.Add(new ContextualActionItem("🔒 Güneş Terasları", new Color("#7D7569"), () => { }, Enabled: false));
                }
                else
                {
                    status = _orchardHarvestCooldown <= 0
                        ? "Elma ağaçları meyve verdi! (+2 Elma)"
                        : $"Yeni elmalar olgunlaşıyor ({_orchardHarvestCooldown:0} sn)";
                    actions.Add(new ContextualActionItem("🍎 Elma Topla (+2)", new Color("#C85A32"), () =>
                    {
                        if (GuardReadOnlyVisit() || _orchardHarvestCooldown > 0) return;
                        if (!_backpack.CanFitAll(2))
                        {
                            _hud.ShowToast("Sırt çantası dolu; önce ambara aktar!");
                            return;
                        }
                        void PickApples()
                        {
                            _orchardHarvestCooldown = 75.0;
                            _backpack.TryAddAll("apple", 2);
                            _progression.AddEarnedXp(18, _catalog.Levels);
                            SpawnFlyingHarvestOrb(spot.WorldPos + new Vector3(0, 2.2f, 0), new Color("#FF746B"));
                            _audio.PlayHarvestChime();
                            _popups.Spawn(spot.WorldPos, "+2 Elma (+18 XP)", new Color("#FFB0C4"));
                            HandleBuildingClick(spot);
                            RefreshHud();
                        }
                        if (_capturePreviewMode) PickApples();
                        else _farmer.WalkTo(spot.WorldPos, performWorkAction: true, workTool: FarmerWorkTool.Harvest, onArrive: PickApples);
                    }, Enabled: _orchardHarvestCooldown <= 0));
                }
                break;

            default:
                if (spot.Id.StartsWith("barrier_", StringComparison.OrdinalIgnoreCase))
                {
                    var regId = spot.Id["barrier_".Length..];
                    if (_catalog.Regions.TryGetValue(regId, out var region))
                    {
                        title = $"Kilitli: {region.DisplayName}";
                        status = $"Açmak için Sv.{region.UnlockLevel} ve {region.UnlockCostGold} Altın gerekir.";
                        var canUnlock = _progression.Level >= region.UnlockLevel && _progression.Gold >= region.UnlockCostGold;
                        actions.Add(new ContextualActionItem($"🔓 Aç ({region.UnlockCostGold}A)", new Color("#28803F"), () =>
                        {
                            OnUnlockRegion(regId);
                            _hud.DismissActionBubble();
                        }, Enabled: canUnlock));
                    }
                }
                break;
        }

        if (actions.Count > 0)
            _hud.ShowContextualActions(title, status, actions);
    }

    private bool GuardReadOnlyVisit()
    {
        if (!_isVisitingNeighbor) return false;
        _hud.ShowToast("Ziyaret Modu (Salt Okunur): Değişiklik yapılamaz.");
        return true;
    }

    private void InteractWithPlot(PlotVisual plot)
    {
        if (GuardReadOnlyVisit()) return;
        if (plot.Logic.IsReadyToHarvest)
        {
            HarvestSinglePlot(plot);
            return;
        }

        switch (_hud.CurrentTool)
        {
            case ActiveTool.Hoe:
                TillSinglePlot(plot);
                break;
            case ActiveTool.WateringCan:
                WaterSinglePlot(plot);
                break;
            case ActiveTool.SeedOrCompost:
                PlantSinglePlot(plot, _selectedCropId);
                break;
        }
    }

    private void HarvestSinglePlot(PlotVisual plot)
    {
        var prevLevel = _progression.Level;
        var harvestedCropId = plot.Logic.ActiveCrop?.Id ?? _selectedCropId;
        void ExecuteHarvest()
        {
            var harvest = plot.Logic.TryHarvest(_backpack);
            if (harvest.Success && _catalog.Crops.TryGetValue(harvestedCropId, out var cropDef))
            {
                _progression.AddEarnedXp(cropDef.HarvestXp, _catalog.Levels);
                _festival.AddPoints(5);
                QuestService.RecordProgress(_quests, "q_harvest_3", 1);
                RecordDailyWeeklyProgress("d_harvest_5", 1);
                RecordDailyWeeklyProgress("w_harvest_25", 1);
                SpawnFlyingHarvestOrb(plot.PlotRoot.GlobalPosition + new Vector3(0, 1.1f, 0), new Color("#FFD27D"));
                _popups.Spawn(plot.PlotRoot.GlobalPosition, $"+{harvest.HarvestedQuantity} {cropDef.DisplayName}", new Color("#FFD27D"));
                if (_progression.Level > prevLevel)
                {
                    _audio.PlayLevelUpChime();
                    _hud.ShowToast($"Seviye Atladın: Sv.{_progression.Level}!");
                }
                else
                {
                    _audio.PlayHarvestChime();
                    _hud.ShowToast($"+{harvest.HarvestedQuantity} {cropDef.DisplayName}");
                }
            }
            else
            {
                _hud.ShowToast(harvest.Reason ?? "Sırt çantası dolu.");
            }
            RefreshHud();
        }
        if (_capturePreviewMode) ExecuteHarvest();
        else _farmer.WalkTo(plot.PlotRoot.GlobalPosition, performWorkAction: true, workTool: FarmerWorkTool.Harvest, onArrive: ExecuteHarvest);
    }

    private void TillSinglePlot(PlotVisual plot)
    {
        if (plot.IsTilled) return;
        void ExecuteTill()
        {
            if (!plot.IsTilled)
            {
                plot.IsTilled = true;
                _progression.AddEarnedXp(1, _catalog.Levels);
                _audio.PlayPlantChime();
                var tw = CreateTween();
                tw.TweenProperty(plot.SoilMesh, "scale", new Vector3(1.04f, 1.25f, 1.04f), 0.14f);
                tw.TweenProperty(plot.SoilMesh, "scale", Vector3.One, 0.18f);
                _popups.Spawn(plot.PlotRoot.GlobalPosition, "Sürüldü! (+1 XP)", new Color("#D8B888"));
                RefreshHud();
            }
        }
        if (_capturePreviewMode) ExecuteTill();
        else _farmer.WalkTo(plot.PlotRoot.GlobalPosition, performWorkAction: true, workTool: FarmerWorkTool.Hoe, onArrive: ExecuteTill);
    }

    private void WaterSinglePlot(PlotVisual plot)
    {
        if (!plot.IsTilled)
        {
            _hud.ShowToast("Önce toprağı sür.");
            return;
        }
        if (plot.Logic.Moisture >= 92)
        {
            _hud.ShowToast("Toprak zaten ıslak.");
            return;
        }
        if (_waterNetwork.Nodes.TryGetValue("ana_reservoir", out var waterRes) && waterRes.StoredWater < 2.5)
        {
            _hud.ShowToast("Su boş — Taş Kuyu'dan doldur!");
            return;
        }
        void ExecuteWater()
        {
            if (_waterNetwork.Nodes.TryGetValue("ana_reservoir", out var res))
                res.StoredWater = Math.Max(0, res.StoredWater - 2.5);
            var wasDry = plot.Logic.Moisture < 50;
            plot.Logic.WaterManually(60);
            if (wasDry) _progression.AddEarnedXp(2, _catalog.Levels);
            SpawnWaterSplash(plot.PlotRoot.GlobalPosition + new Vector3(0, 0.7f, 0));
            _audio.PlayWaterChime();
            _popups.Spawn(plot.PlotRoot.GlobalPosition, wasDry ? "Sulandı! (+2 XP)" : "Sulandı!", new Color("#A9DCE3"));
            RefreshHud();
        }
        if (_capturePreviewMode) ExecuteWater();
        else _farmer.WalkTo(plot.PlotRoot.GlobalPosition, performWorkAction: true, workTool: FarmerWorkTool.WateringCan, onArrive: ExecuteWater);
    }

    private void PlantSinglePlot(PlotVisual plot, string cropId)
    {
        if (!plot.IsTilled)
        {
            _hud.ShowToast("Önce toprağı sür.");
            return;
        }
        if (plot.Logic.ActiveCrop is not null)
        {
            _hud.ShowToast("Bu tarlada ürün yetişiyor.");
            return;
        }
        if (!_catalog.Crops.TryGetValue(cropId, out var crop)) return;
        if (_progression.Level < crop.UnlockLevel)
        {
            _hud.ShowToast($"{crop.DisplayName} Sv.{crop.UnlockLevel} ile açılır.");
            return;
        }
        void ExecutePlant()
        {
            // The farmer can be redirected while walking; charge only when planting succeeds.
            if (!plot.IsTilled || plot.Logic.ActiveCrop is not null || _progression.Level < crop.UnlockLevel)
            {
                OpenPlotActionBubble(plot);
                RefreshHud();
                return;
            }
            if (!_progression.TrySpendGold(crop.SeedCostGold))
            {
                _hud.ShowToast($"{crop.DisplayName} için {crop.SeedCostGold} Altın gerekir.");
                OpenPlotActionBubble(plot);
                return;
            }
            if (plot.Logic.TryPlant(crop))
            {
                _audio.PlayPlantChime();
                var tw = CreateTween();
                tw.TweenProperty(plot.SoilMesh, "scale", new Vector3(1.05f, 1.35f, 1.05f), 0.14f);
                tw.TweenProperty(plot.SoilMesh, "scale", Vector3.One, 0.22f);
                _popups.Spawn(plot.PlotRoot.GlobalPosition, $"{crop.DisplayName} Ekildi", new Color("#A8E08A"));
                RefreshHud();
            }
        }
        if (_capturePreviewMode) ExecutePlant();
        else _farmer.WalkTo(plot.PlotRoot.GlobalPosition, performWorkAction: true, workTool: FarmerWorkTool.Seed, onArrive: ExecutePlant);
    }

    private void SpawnFlyingHarvestOrb(Vector3 fromPos, Color color)
    {
        var orb = new MeshInstance3D
        {
            Position = fromPos,
            Mesh = new SphereMesh { Radius = 0.34f, Height = 0.68f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = 1.1f }
        };
        AddChild(orb);
        var barnTarget = DioramaBuilder.ExpandPos(-9.0f, 1.8f, 2.2f);
        var midPoint = (fromPos + barnTarget) * 0.5f + new Vector3(0, 6.5f, 0);
        var tw = CreateTween();
        tw.TweenProperty(orb, "position", midPoint, 0.35f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(orb, "position", barnTarget, 0.35f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.Parallel().TweenProperty(orb, "scale", Vector3.One * 0.25f, 0.35f);
        tw.TweenCallback(Callable.From(() => orb.QueueFree()));
    }

    private void UpdatePlotVisual(PlotVisual plot, WaterIndicatorColor indicator, double delta = 0)
    {
        plot.SprinklerHead.Visible = plot.IsWaterConnected;
        if (plot.IsWaterConnected && indicator == WaterIndicatorColor.Blue && delta > 0)
            plot.SprinklerHead.RotateY((float)delta * 4.2f);
        plot.FurrowGroup.Visible = plot.IsTilled;
        var isFertilized = plot.Logic.AppliedCompost is not null;
        if (!plot.IsTilled)
        {
            plot.SoilMaterial.AlbedoColor = new Color(1.55f, 1.32f, 1.08f); // Warm golden-brown fallow earth
            plot.SoilMaterial.Roughness = 0.94f;
        }
        else if (isFertilized && plot.Logic.Moisture > 25)
        {
            plot.SoilMaterial.AlbedoColor = new Color(1.00f, 0.86f, 0.62f); // Humus-rich wet fertilized soil
            plot.SoilMaterial.Roughness = 0.35f;
        }
        else if (isFertilized)
        {
            plot.SoilMaterial.AlbedoColor = new Color(1.62f, 1.42f, 1.08f); // Fertilized dry loam
            plot.SoilMaterial.Roughness = 0.82f;
        }
        else if (plot.Logic.Moisture > 25)
        {
            plot.SoilMaterial.AlbedoColor = new Color(0.96f, 0.80f, 0.64f); // Wet darkened damp soil
            plot.SoilMaterial.Roughness = 0.38f;
        }
        else
        {
            plot.SoilMaterial.AlbedoColor = new Color(1.45f, 1.22f, 0.98f); // Warm milk-chocolate tilled soil
            plot.SoilMaterial.Roughness = 0.90f;
        }

        plot.WaterDotMaterial.AlbedoColor = indicator switch
        {
            WaterIndicatorColor.Blue => new Color("#1AAAD4"),
            WaterIndicatorColor.Yellow => new Color("#5F9EA8"),
            _ => new Color("#E0532C")
        };
        if (plot.IsWaterConnected)
        {
            plot.BranchCanalMaterial.AlbedoColor = indicator switch
            {
                WaterIndicatorColor.Blue => new Color("#1AAAD4"),
                WaterIndicatorColor.Yellow => new Color("#5F9EA8"),
                _ => new Color("#8A8275")
            };
        }

        var stage = plot.Logic.VisualStage;
        var cropId = plot.Logic.ActiveCrop?.Id;
        var isDry = indicator == WaterIndicatorColor.Red && plot.Logic.Moisture <= 10;
        var isSelected = _selectedPlotIndex >= 0 && _selectedPlotIndex < _plots.Count && ReferenceEquals(_plots[_selectedPlotIndex], plot);
        var hover = isSelected ? 1.48f : 1.30f + Mathf.Sin((float)_ambientTime * 3.0f) * 0.05f;
        plot.ReadyBadge.Position = new Vector3(0, hover, 0);

        if (plot.Logic.IsReadyToHarvest)
        {
            plot.ReadyBadge.Visible = true;
            plot.ReadyBadge.Text = "★ Hasat";
            plot.ReadyBadge.Modulate = new Color("#FFE07A");
            var pulse = 1.0f + Mathf.Sin((float)_ambientTime * 5.0f) * 0.045f;
            plot.PlantGroup.Scale = Vector3.One * pulse;
        }
        else if (plot.Logic.ActiveCrop is not null && plot.Logic.Moisture < 35)
        {
            plot.ReadyBadge.Visible = true;
            plot.ReadyBadge.Text = "💧 Sula";
            plot.ReadyBadge.Modulate = new Color("#7EE8FA");
        }
        else if (isSelected)
        {
            plot.ReadyBadge.Visible = true;
            plot.ReadyBadge.Text = !plot.IsTilled ? "⛏ Sür" : plot.Logic.ActiveCrop is null ? "🌱 Ek" : $"⏳ {(int)Math.Clamp((plot.Logic.GrowthElapsedSeconds / Math.Max(0.01, plot.Logic.EffectiveGrowthDurationSeconds)) * 100, 0, 99)}%";
            plot.ReadyBadge.Modulate = new Color("#FFF0B8");
        }
        else
        {
            plot.ReadyBadge.Visible = false;
        }

        if (stage != plot.LastRenderedStage || cropId != plot.LastRenderedCropId || isDry != plot.LastRenderedDry)
        {
            plot.LastRenderedStage = stage;
            plot.LastRenderedCropId = cropId;
            plot.LastRenderedDry = isDry;
            CropMeshFactory.RebuildPlantGroup(plot.PlantGroup, cropId ?? "wheat", stage, isDry);
            if (stage != CropStage.Empty)
            {
                plot.PlantGroup.Scale = Vector3.One * 0.35f;
                var tw = CreateTween();
                tw.TweenProperty(plot.PlantGroup, "scale", Vector3.One * 1.08f, 0.22f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
                tw.TweenProperty(plot.PlantGroup, "scale", Vector3.One, 0.14f);
            }
        }
    }

    private void OnCropSelected(string cropId)
    {
        if (_catalog.Crops.TryGetValue(cropId, out var def) && _progression.Level < def.UnlockLevel)
        {
            _hud.ShowToast($"{def.DisplayName} Seviye {def.UnlockLevel} ile açılır.");
            return;
        }
        _selectedCropId = cropId;
        var name = _catalog.Crops.TryGetValue(cropId, out var c) ? c.DisplayName : cropId;
        _hud.ShowToast($"Seçili tohum: {name}");
        RefreshHud();
    }

    private void OnConnectSelectedPlotWater()
    {
        if (GuardReadOnlyVisit()) return;
        if (_selectedPlotIndex < 0 || _selectedPlotIndex >= _plots.Count) return;
        var plot = _plots[_selectedPlotIndex];
        if (plot.IsWaterConnected)
        {
            _hud.ShowToast("Bu tarla zaten su kanalına bağlı.");
            return;
        }
        if (!_progression.TrySpendGold(25))
        {
            _hud.ShowToast("Kanal bağlantısı için 25 Altın gerekir.");
            return;
        }
        var sourceNode = (plot.Elevation > 0 && _waterPumpBuilt) ? "water_pump" : "ana_kanal";
        _waterNetwork.Connect(sourceNode, plot.Logic.WaterNodeId!);
        plot.IsWaterConnected = true;
        plot.BranchCanal.Visible = true;
        QuestService.RecordProgress(_quests, "q_canal_1", 1);
        var eval = _waterNetwork.EvaluateTarget(plot.Logic.WaterNodeId!);
        _hud.ShowToast(eval.HasWaterAccess ? "Su kanalı bağlandı!" : "Yükselti engeli: Pompa kur!");
        RefreshHud();
    }

    private void OnBuildWaterPump()
    {
        if (GuardReadOnlyVisit()) return;
        if (_waterPumpBuilt) return;
        if (!_progression.TrySpendGold(60))
        {
            _hud.ShowToast("Su Pompası için 60 Altın gerekir.");
            return;
        }
        _waterPumpBuilt = true;
        _waterNetwork.Connect("ana_kanal", "water_pump");
        if (_diorama.WaterPumpMesh is not null) _diorama.WaterPumpMesh.Visible = true;
        foreach (var p in _plots.Where(p => p.Elevation > 0 && p.IsWaterConnected))
        {
            _waterNetwork.Disconnect("ana_kanal", p.Logic.WaterNodeId!);
            _waterNetwork.Connect("water_pump", p.Logic.WaterNodeId!);
        }
        _hud.ShowToast("Teras Su Pompası Kuruldu!");
        RefreshHud();
    }

    private void OnToggleMainValve()
    {
        if (GuardReadOnlyVisit()) return;
        var valve = _waterNetwork.Nodes["ana_vana"];
        valve.IsValveOpen = !valve.IsValveOpen;
        UpdateWaterCanalVisuals();
        _hud.ShowToast(valve.IsValveOpen ? "Ana Su Vanası Açıldı" : "Ana Su Vanası Kapatıldı");
        RefreshHud();
    }

    private void OnApplyCompost()
    {
        if (GuardReadOnlyVisit()) return;
        if (_selectedPlotIndex < 0 || _selectedPlotIndex >= _plots.Count) return;

        (CompostTier Tier, string ItemId)[] priority =
        {
            (CompostTier.Gold, "compost_gold"),
            (CompostTier.Enriched, "compost_enriched"),
            (CompostTier.StandardOrganic, "compost_standard")
        };

        foreach (var entry in priority)
        {
            if (_warehouse.GetQuantity(entry.ItemId) > 0 && _catalog.CompostTiers.TryGetValue(entry.Tier, out var tier))
            {
                if (_plots[_selectedPlotIndex].Logic.TryApplyCompost(tier))
                {
                    _warehouse.TryConsume(entry.ItemId, 1);
                    _hud.ShowToast($"{tier.DisplayName} uygulandı!");
                    RefreshHud();
                    return;
                }
                _hud.ShowToast("Tarlada ekili ürün yok veya zaten gübreli.");
                return;
            }
        }
        _hud.ShowToast("Ambarda kompost yok.");
        RefreshHud();
    }

    private void SpawnWaterSplash(Vector3 basePos)
    {
        var splash = new Node3D { Name = "WaterSplash", Position = basePos, Scale = Vector3.One * 1.6f };
        var dropMat = new StandardMaterial3D
        {
            AlbedoColor = new Color("#7ED6EC"),
            EmissionEnabled = true,
            Emission = new Color("#4FC3DF"),
            EmissionEnergyMultiplier = 0.55f,
            Roughness = 0.15f
        };
        foreach (var off in new[]
        {
            new Vector3(-0.35f, 0.15f, -0.25f),
            new Vector3(0.35f, 0.22f, -0.2f),
            new Vector3(-0.22f, 0.25f, 0.35f),
            new Vector3(0.28f, 0.18f, 0.32f),
            new Vector3(0f, 0.35f, 0f)
        })
        {
            splash.AddChild(new MeshInstance3D
            {
                Position = off,
                Mesh = new SphereMesh { Radius = 0.085f, Height = 0.17f },
                MaterialOverride = dropMat
            });
        }
        AddChild(splash);
        _waterSplashes.Add((splash, basePos, 0f));
    }

    private void OnBatchWater()
    {
        if (GuardReadOnlyVisit()) return;
        var res = _waterNetwork.Nodes.GetValueOrDefault("ana_reservoir");
        var targets = _plots
            .Where(p => p.PlotRoot.Visible && p.IsTilled && p.Logic.Moisture < 60)
            .OrderByDescending(p => p.Logic.ActiveCrop is not null)
            .ToList();
        var count = 0;
        foreach (var p in targets)
        {
            if (res is not null && res.StoredWater < 2.0)
            {
                _hud.ShowToast("Rezervuar suyu tükendi — Taş Kuyu'dan doldur!");
                break;
            }
            if (res is not null) res.StoredWater = Math.Max(0, res.StoredWater - 2.0);
            p.Logic.WaterManually(60);
            SpawnWaterSplash(p.PlotRoot.GlobalPosition + new Vector3(0, 0.35f, 0));
            count++;
        }
        if (count > 0)
        {
            _audio.PlayWaterChime();
            _hud.ShowToast($"{count} kuru tarla sulandı.");
        }
        else
        {
            _hud.ShowToast("Sulama gereken kuru tarla yok.");
        }
        RefreshHud();
    }

    private void OnBatchHarvest()
    {
        if (GuardReadOnlyVisit()) return;
        var harvestedPlots = 0;
        var prevLevel = _progression.Level;
        foreach (var p in _plots)
        {
            if (!p.PlotRoot.Visible || !p.Logic.IsReadyToHarvest) continue;
            var cropId = p.Logic.ActiveCrop?.Id ?? "carrot";
            var res = p.Logic.TryHarvest(_backpack);
            if (!res.Success)
            {
                _hud.ShowToast("Sırt çantası doldu; kalan ürünler korundu!");
                break;
            }
            harvestedPlots++;
            _festival.AddPoints(5);
            QuestService.RecordProgress(_quests, "q_harvest_3", 1);
            if (_catalog.Crops.TryGetValue(cropId, out var cdef))
                _progression.AddEarnedXp(cdef.HarvestXp, _catalog.Levels);
        }

        if (harvestedPlots > 0)
        {
            if (_progression.Level > prevLevel) _audio.PlayLevelUpChime();
            else _audio.PlayHarvestChime();
            _hud.ShowToast($"{harvestedPlots} tarla hasat edildi!");
        }
        else
        {
            _hud.ShowToast("Hasada hazır tarla yok.");
        }
        RefreshHud();
    }

    private void OnTransferToWarehouse()
    {
        if (GuardReadOnlyVisit()) return;
        var moved = InventoryTransferService.TransferAllToWarehouse(_backpack, _warehouse);
        _hud.ShowToast(moved > 0 ? $"{moved} ürün ambara aktarıldı." : "Çantada aktarılacak ürün yok.");
        RefreshHud();
    }

    private void OnSellAllWarehouse()
    {
        if (GuardReadOnlyVisit()) return;
        var earned = 0;
        var season = Seasons[_seasonIndex].Key;
        foreach (var kvp in new Dictionary<string, int>(_warehouse.Items))
        {
            if (_catalog.Items.TryGetValue(kvp.Key, out var itemDef)
                && itemDef.Category != ItemCategory.Compost
                && _warehouse.TryConsume(kvp.Key, kvp.Value))
            {
                earned += MarketPriceService.GetAdjustedSellPrice(itemDef, season, _marketTick) * kvp.Value;
            }
        }
        if (earned > 0)
        {
            if (_unlockedRegionIds.Contains("pazar_meydani"))
                earned = (int)Math.Round(earned * 1.15);
            _audio.PlayCoinChime();
            _popups.Spawn(DioramaBuilder.ExpandPos(12.6f, 1.5f, 3.8f), $"+{earned} Altın", new Color("#FFD27D"));
            _progression.AddGold(earned);
            _progression.AddEarnedXp(Math.Max(1, earned / 10), _catalog.Levels);
            _marketTick = (_marketTick + 1) % 10;
            _hud.ShowToast($"Ambar satıldı: +{earned} Altın!");
        }
        else
        {
            _hud.ShowToast("Ambarda satılacak ürün yok.");
        }
        RefreshHud();
    }

    private void OnFulfillOrder(int index)
    {
        if (GuardReadOnlyVisit()) return;
        if (index < 0 || index >= _orders.Count) return;
        var order = _orders[index];
        if (OrderService.TryFulfill(order, _warehouse, _progression, _catalog.Levels))
        {
            var bonusGold = _unlockedRegionIds.Contains("pazar_meydani") ? (int)Math.Round(order.RewardGold * 0.25) : 0;
            if (bonusGold > 0) _progression.AddGold(bonusGold);
            _audio.PlayCoinChime();
            _festival.AddPoints(20);
            _leaguePoints += 15;
            QuestService.RecordProgress(_quests, "q_order_1", 1);
            RecordDailyWeeklyProgress("w_order_5", 1);
            _hud.ShowToast($"Sipariş Tamam: +{order.RewardGold + bonusGold}A!");
            _orders[index] = OrderService.CreateDynamicOrder(_orderSequence++, _progression.Level);
        }
        else
            _hud.ShowToast("Ambarda gerekli ürünler eksik.");
        RefreshHud();
    }

    private void OnRefreshOrders()
    {
        if (GuardReadOnlyVisit()) return;
        if (!_progression.TrySpendGold(10))
        {
            _hud.ShowToast("Sipariş yenilemek için 10 Altın gerekir.");
            return;
        }
        for (var i = 0; i < _orders.Count; i++)
        {
            _orders[i] = OrderService.CreateDynamicOrder(_orderSequence++, _progression.Level);
        }
        _audio.PlayCoinChime();
        _hud.ShowToast("Pazar siparişleri yenilendi!");
        RefreshHud();
    }

    private void OnBatchAnimalCare()
    {
        if (GuardReadOnlyVisit()) return;
        var anyAction = false;
        foreach (var kv in _animals)
        {
            if (IsAnimalUnlocked(kv.Key))
            {
                OnSmartAnimalCare(kv.Key);
                anyAction = true;
            }
        }
        if (!anyAction)
            _hud.ShowToast("Henüz açık hayvan barınağı yok (Sv.2+).");
    }

    private void OnStartRecipe(string recipeId)
    {
        if (GuardReadOnlyVisit()) return;
        if (!_catalog.Recipes.TryGetValue(recipeId, out var recipe)) return;
        if (!_buildings.TryGetValue(recipe.BuildingId, out var building)) return;

        if (building.TryEnqueue(recipe, _warehouse))
        {
            _festival.AddPoints(10);
            _hud.ShowToast($"{GetItemDisplayName(recipe.OutputItemId)} üretimi başladı.");
        }
        else
            _hud.ShowToast(building.GetReadableStatusMessage());
        RefreshHud();
    }

    private void OnUpgradeBuilding(string buildingId)
    {
        if (GuardReadOnlyVisit()) return;
        if (!_buildings.TryGetValue(buildingId, out var building)) return;
        if (!building.CanUpgrade) return;
        var cost = building.NextUpgradeCostGold;
        if (building.TryUpgrade(_progression))
        {
            if (_diorama.WorkshopUpgradeBadges.TryGetValue(buildingId, out var badge))
                badge.Visible = building.Level >= 2;
            _audio.PlayLevelUpChime();
            _hud.ShowToast($"{building.Definition.DisplayName} Sv.{building.Level} Oldu!");
        }
        else
        {
            _hud.ShowToast($"Yükseltme için {cost} Altın gerekir.");
        }
        RefreshHud();
    }

    private void ApplySeasonAtmosphere()
    {
        if (_sunLight is null) return;
        var seasonKey = Seasons[_seasonIndex].Key;
        var (sunColor, sunEnergy, skyTop, skyHorizon, fogColor) = seasonKey switch
        {
            "Summer" => (new Color(1.00f, 0.96f, 0.84f), 2.05f, new Color(0.22f, 0.56f, 0.92f), new Color(0.76f, 0.91f, 0.98f), new Color(0.86f, 0.93f, 0.98f)),
            "Autumn" => (new Color(1.00f, 0.85f, 0.66f), 1.80f, new Color(0.32f, 0.52f, 0.78f), new Color(0.92f, 0.82f, 0.72f), new Color(0.92f, 0.84f, 0.74f)),
            _        => (new Color(1.00f, 0.93f, 0.80f), 1.92f, new Color(0.26f, 0.58f, 0.90f), new Color(0.76f, 0.90f, 0.98f), new Color(0.84f, 0.92f, 0.98f))
        };

        var isRain = _weatherIndex == 1;
        _sunLight.LightColor = isRain ? sunColor.Lerp(new Color(0.70f, 0.79f, 0.92f), 0.50f) : sunColor;
        _sunLight.LightEnergy = isRain ? sunEnergy * 0.72f : sunEnergy;

        var worldEnv = GetNodeOrNull<WorldEnvironment>("WorldEnvironment");
        if (worldEnv?.Environment is { } env)
        {
            env.FogLightColor = isRain ? new Color(0.68f, 0.75f, 0.84f) : fogColor;
            env.AmbientLightEnergy = isRain ? 0.52f : 0.58f;
            if (env.Sky?.SkyMaterial is ProceduralSkyMaterial psm)
            {
                var top = isRain ? new Color(0.36f, 0.45f, 0.58f) : skyTop;
                var horizon = isRain ? new Color(0.64f, 0.71f, 0.79f) : skyHorizon;
                psm.SkyTopColor = top;
                psm.SkyHorizonColor = horizon;
                // Isometric orthogonal camera views downward rays — keep lower hemisphere sky-matched so floating islands float in crisp sky!
                psm.GroundHorizonColor = horizon;
                psm.GroundBottomColor = top.Lerp(horizon, 0.35f);
            }
        }
    }

    private void OnSmartAnimalCare(string animalId)
    {
        if (GuardReadOnlyVisit()) return;
        if (!_animals.TryGetValue(animalId, out var pen)) return;
        if (!IsAnimalUnlocked(animalId))
        {
            _hud.ShowToast($"{pen.Definition.DisplayName} Seviye {pen.Definition.UnlockLevel} ile açılır.");
            return;
        }

        var actions = new List<string>();
        if (pen.Cleanliness < 95)
        {
            pen.Clean();
            actions.Add("temizlendi");
        }
        if (pen.Hunger < 90 && pen.TryFeed(_warehouse))
            actions.Add("beslendi");
        var collected = pen.PendingOutput;
        if (collected > 0 && pen.TryCollect(_backpack, out _))
        {
            var unitXp = _catalog.Items.TryGetValue(pen.Definition.OutputItemId, out var outDef) ? outDef.BaseXp : 6;
            var gainXp = Math.Max(4, unitXp * collected);
            _progression.AddEarnedXp(gainXp, _catalog.Levels);
            QuestService.RecordProgress(_quests, "q_animals_3", 1);
            RecordDailyWeeklyProgress("d_care_2", 1);
            _audio.PlayHarvestChime();
            var popPos = _diorama.AnimalHomePositions.GetValueOrDefault(animalId, DioramaBuilder.ExpandPos(-18.5f, 0f, 12.6f));
            _popups.Spawn(popPos, $"+{collected} {GetItemDisplayName(pen.Definition.OutputItemId)} (+{gainXp} XP)", new Color("#FFD27D"));
            actions.Add("toplandı");
        }
        else if (pen.PendingOutput > 0)
        {
            _hud.ShowToast("Sırt çantası dolu; ürünleri ambara aktar!");
        }

        if (actions.Count > 0)
            _hud.ShowToast($"{pen.Definition.DisplayName}: {string.Join(", ", actions)}.");
        else if (pen.Hunger < 90)
            _hud.ShowToast($"Yem eksik: {GetItemDisplayName(pen.Definition.FeedItemId)}");
        RefreshHud();
    }

    private void OnStartCompost()
    {
        if (GuardReadOnlyVisit()) return;
        if (_compostStation.TryStartStandardBatch(_warehouse))
            _hud.ShowToast("2 Organik Atık ile kompost başlatıldı.");
        else
            _hud.ShowToast("Ambarda 2 Organik Atık gerekir.");
        RefreshHud();
    }

    private void OnCollectCompost()
    {
        if (GuardReadOnlyVisit()) return;
        if (_compostStation.TryCollectToWarehouse(_warehouse))
            _hud.ShowToast("Kompost ambara eklendi!");
        else
            _hud.ShowToast("Hazır kompost yok veya ambar dolu.");
        RefreshHud();
    }

    private void OnCraftEnrichedCompost()
    {
        if (GuardReadOnlyVisit()) return;
        if (_compostStation.TryCraftEnrichedCompost(_warehouse))
            _hud.ShowToast("Zengin Kompost ambara eklendi!");
        else
            _hud.ShowToast("1 Standart Kompost ve 1 Buğday gerekir.");
        RefreshHud();
    }

    private void OnCraftGoldCompost()
    {
        if (GuardReadOnlyVisit()) return;
        if (_compostStation.TryCraftGoldCompost(_warehouse))
            _hud.ShowToast("Altın Süper Kompost üretildi!");
        else
            _hud.ShowToast("1 Zengin Kompost ve 1 Bal/Yan Ürün gerekir.");
        RefreshHud();
    }

    private void OnUpgradeBackpack()
    {
        if (GuardReadOnlyVisit()) return;
        if (_progression.TrySpendGold(40))
        {
            _backpack.UpgradeCapacity(10);
            _hud.ShowToast($"Çanta kapasitesi: {_backpack.Capacity}");
        }
        else
        {
            _hud.ShowToast("Çanta +10 için 40 Altın gerekir.");
        }
        RefreshHud();
    }

    private void OnUpgradeWarehouse()
    {
        if (GuardReadOnlyVisit()) return;
        if (_progression.TrySpendGold(80))
        {
            _warehouse.UpgradeCapacity(50);
            _hud.ShowToast($"Ambar kapasitesi: {_warehouse.Capacity}");
        }
        else
        {
            _hud.ShowToast("Ambar +50 için 80 Altın gerekir.");
        }
        RefreshHud();
    }

    private void OnToggleVisitNeighbor()
    {
        _isVisitingNeighbor = !_isVisitingNeighbor;
        ApplyRoofTheme(_isVisitingNeighbor ? "sage" : _activeRoofTheme);
        _hud.ShowToast(_isVisitingNeighbor ? "ZİYARET MODU: Elif Vadisi (Salt Okunur)" : "Kendi Çiftliğine Döndün");
        RefreshHud();
    }

    private void OnLikeNeighborFarm()
    {
        _neighborLikes++;
        _hud.ShowToast($"Elif Vadisi beğenildi ({_neighborLikes})!");
        RefreshDynamicTabSummary();
    }

    private void OnBuyCosmetic(string cosmeticId)
    {
        var item = new StoreItemDefinition(cosmeticId, "Çatı Teması", StoreItemKind.CosmeticSkin, 0);
        if (!StoreFairnessValidator.IsAllowed(item)) return;
        _activeRoofTheme = cosmeticId;
        ApplyRoofTheme(cosmeticId);
        _hud.ShowToast($"Çatı teması uygulandı: {cosmeticId}");
    }

    private void OnUnlockOrFocusRegion(string regionId)
    {
        if (_unlockedRegionIds.Contains(regionId))
        {
            OnFocusCameraRegion(regionId);
            _hud.CloseModal();
            return;
        }
        OnUnlockRegion(regionId);
    }

    private void OnUnlockRegion(string regionId)
    {
        if (GuardReadOnlyVisit()) return;
        if (!_catalog.Regions.TryGetValue(regionId, out var region)) return;
        if (RegionService.TryUnlock(region, _progression, _unlockedRegionIds, out var reason))
        {
            UpdateRegionVisuals();
            QuestService.RecordProgress(_quests, "q_region_2", 1);
            _audio.PlayLevelUpChime();
            _hud.ShowToast($"Yeni Bölge Açıldı: {region.DisplayName}!");
        }
        else
        {
            _hud.ShowToast(reason ?? "Bölge açılamadı.");
        }
        RefreshHud();
    }

    private void UpdateRegionVisuals()
    {
        foreach (var kv in _diorama.RegionBarriers)
            kv.Value.Visible = !_unlockedRegionIds.Contains(kv.Key);
        if (_diorama.MarketPlazaExpansion is not null)
            _diorama.MarketPlazaExpansion.Visible = _unlockedRegionIds.Contains("pazar_meydani");
        foreach (var p in _plots)
            p.PlotRoot.Visible = IsPlotUnlocked(p);
    }

    private void OnBuyExtraPlot()
    {
        if (GuardReadOnlyVisit()) return;
        if (_extraPlotsUnlocked >= 2) return;
        var cost = _extraPlotsUnlocked == 0 ? 50 : 75;
        if (!_progression.TrySpendGold(cost))
        {
            _hud.ShowToast($"Ek parsel için {cost} Altın gerekir.");
            return;
        }
        _extraPlotsUnlocked++;
        UpdateRegionVisuals();
        _audio.PlayCoinChime();
        _hud.ShowToast($"Yeni Tarla Parseli Açıldı! ({_extraPlotsUnlocked}/2)");
        RefreshHud();
    }

    private void OnRefillReservoir()
    {
        if (_waterNetwork.Nodes.TryGetValue("ana_reservoir", out var res))
        {
            res.StoredWater = res.Capacity;
            _hud.ShowToast("Su Rezervuarı %100 Dolduruldu!");
        }
        RefreshHud();
    }

    private void OnFocusCameraRegion(string regionId)
    {
        var raw = regionId switch
        {
            "gunes_teraslari" => new Vector3(15.5f, 0, 10.5f),
            "cinar_avlusu" => new Vector3(-16.5f, 0, 13.5f),
            "degirmen_deresi" => new Vector3(9.0f, 0, -5.5f),
            "zeytin_tepesi" => new Vector3(-25.5f, 0, -16.5f),
            "sis_bahceleri" => new Vector3(-0.2f, 0, -9.0f),
            "pazar_meydani" => new Vector3(14.5f, 0, 3.2f),
            "altin_ovasi" => new Vector3(15.5f, 0, 24.0f),
            "vadi_konagi" => new Vector3(-11.2f, 0, -23.0f),
            _ => new Vector3(-2.6f, 0, 1.8f)
        };
        _cameraRig.FocusOn(DioramaBuilder.ExpandPos(raw));
    }

    private void OnPlaceDecoration(string kind)
    {
        if (GuardReadOnlyVisit()) return;
        var cost = kind switch { "flower" => 15, "lantern" => 25, "bench" => 30, "tree" => 40, _ => 20 };
        if (!_progression.TrySpendGold(cost))
        {
            _hud.ShowToast($"Bu dekorasyon için {cost} Altın gerekir.");
            return;
        }
        var idx = _placedDecorations.Count;
        Vector3[] decorSlots =
        {
            new(-6.0f, 0, 1.8f), new(-3.6f, 0, 2.2f), new(-1.2f, 0, 2.2f), new(0.2f, 0, 2.2f),
            new(-6.4f, 0, 5.2f), new(-6.4f, 0, 9.6f), new(-6.4f, 0, 12.2f), new(-3.4f, 0, 13.8f),
            new(4.8f, 0, 5.2f),  new(4.8f, 0, 8.0f),  new(10.6f, 0, 7.2f),  new(13.2f, 0, 6.8f)
        };
        var baseSlot = DioramaBuilder.ExpandPos(decorSlots[idx % decorSlots.Length]);
        var ringOffset = (idx / decorSlots.Length) * 1.6f;
        var pos = baseSlot + new Vector3(-ringOffset, 0, ringOffset * 0.5f);
        var state = new DecorationSaveState { Kind = kind, X = pos.X, Y = pos.Y, Z = pos.Z };
        _placedDecorations.Add(state);
        DioramaBuilder.SpawnDecoration(this, kind, pos);
        QuestService.RecordProgress(_quests, "q_decor_2", 1);
        _audio.PlayCoinChime();
        _hud.ShowToast($"Dekorasyon yerleştirildi: {kind}");
        RefreshHud();
    }

    private void OnUpgradeFarmhouse()
    {
        if (GuardReadOnlyVisit()) return;
        if (_farmhouseLevel >= 3) return;
        var cost = _farmhouseLevel * 100;
        if (!_progression.TrySpendGold(cost))
        {
            _hud.ShowToast($"Ev yükseltmesi için {cost} Altın gerekir.");
            return;
        }
        _farmhouseLevel++;
        ApplyFarmhouseVisualLevel();
        _audio.PlayLevelUpChime();
        _hud.ShowToast($"Ana Çiftlik Evi Sv.{_farmhouseLevel} Oldu!");
        RefreshHud();
    }

    private void ApplyFarmhouseVisualLevel()
    {
        if (_diorama.FarmhouseLv2Details is not null) _diorama.FarmhouseLv2Details.Visible = _farmhouseLevel >= 2;
        if (_diorama.FarmhouseLv3Details is not null) _diorama.FarmhouseLv3Details.Visible = _farmhouseLevel >= 3;
    }

    private void OnClaimQuest(int index)
    {
        if (index < 0 || index >= _quests.Count) return;
        var q = _quests[index];
        if (QuestService.TryClaimReward(q, _progression, _catalog.Levels, _offlineService.TryClaimRewardOnce))
        {
            _audio.PlayCoinChime();
            _hud.ShowToast($"Görev Ödülü: +{q.RewardGold}A, +{q.RewardXp} XP");
        }
        RefreshHud();
    }

    private void OnClaimFestivalTier(int tier)
    {
        if (_festival.TryClaimTier(tier, _progression, _warehouse, _offlineService.TryClaimRewardOnce))
        {
            _audio.PlayLevelUpChime();
            TelemetryService.LogEvent(TelemetryLogPath, "Festival", $"Claimed tier {tier} at {_festival.EventPoints} pts");
            _hud.ShowToast($"Hasat Festivali Kademe {tier} Ödülü Alındı!");
        }
        RefreshHud();
    }

    private void OnToggleMute()
    {
        _audio.IsMuted = !_audio.IsMuted;
        RefreshHud();
    }

    private void OnToggleLanguage()
    {
        _language = _language == GameLanguage.Turkish ? GameLanguage.English : GameLanguage.Turkish;
        _hud.ApplyLanguage(_language);
        _hud.ShowToast(LocalizationService.Get("msg.lang_switched", _language));
        RefreshHud();
    }

    private void OnCycleTimeOfDay()
    {
        _timeOfDayIndex = (_timeOfDayIndex + 1) % 4;
        if (_sunLight is not null)
        {
            (_sunLight.LightColor, _sunLight.LightEnergy, var label) = _timeOfDayIndex switch
            {
                0 => (new Color(1.0f, 0.96f, 0.86f), 1.52f, "☀ Sabah"),
                1 => (new Color(1.0f, 0.99f, 0.94f), 1.78f, "☀ Öğle"),
                2 => (new Color(1.0f, 0.90f, 0.74f), 1.66f, "☀ Altın Saat"),
                _ => (new Color(0.74f, 0.78f, 0.96f), 0.95f, "🌙 Akşam")
            };
            _hud.UpdateTimeOfDayLabel(label);
            _hud.ShowToast($"Günün Saati: {label}");
        }
    }

    private void OnClaimDailyGift()
    {
        if (GuardReadOnlyVisit() || _dailyGiftCooldown > 0) return;
        _dailyGiftCooldown = 120.0;
        _progression.AddGold(35);
        _progression.AddDiamonds(1);
        _warehouse.TryAddAll("compost_standard", 1);
        _audio.PlayLevelUpChime();
        _popups.Spawn(_farmer.Position + new Vector3(0, 2.2f, 0), "🎁 +35A +1E +Kompost!", new Color("#FFD76E"));
        _hud.ShowToast("Hediye Sandığı: +35 Altın, +1 Elmas, +1 Kompost!");
        RefreshHud();
    }

    private void OnResetSave()
    {
        _resetPending = true;
        if (File.Exists(SaveFilePath)) File.Delete(SaveFilePath);
        _hud.ShowToast("Kayıt sıfırlandı! Oyunu yeniden başlatabilirsin.");
    }

    private void ApplyRoofTheme(string themeId)
    {
        if (_diorama.FarmhouseRoofMatA is null || _diorama.FarmhouseRoofMatB is null) return;
        (Color a, Color b) = themeId switch
        {
            "sage" => (new Color("#2F5D3A"), new Color("#214329")),
            "copper" => (new Color("#B87333"), new Color("#8A5422")),
            _ => (new Color("#C85A32"), new Color("#9E4222"))
        };
        _diorama.FarmhouseRoofMatA.AlbedoColor = a;
        _diorama.FarmhouseRoofMatB.AlbedoColor = b;
    }

    private string GetItemDisplayName(string itemId)
    {
        if (_catalog.Items.TryGetValue(itemId, out var item)) return item.DisplayName;
        if (_catalog.Crops.TryGetValue(itemId, out var crop)) return crop.DisplayName;
        return itemId switch
        {
            "animal_waste" => "Organik Atık",
            "compost_standard" => "Standart Kompost",
            "compost_enriched" => "Zengin Kompost",
            "compost_gold" => "Altın Kompost",
            _ => itemId
        };
    }

    private void RefreshDynamicTabSummary()
    {
        var seasonKey = Seasons[_seasonIndex].Key;
        var highDemand = _catalog.Items.Values
            .OrderByDescending(it => MarketPriceService.GetDemandMultiplier(it.Id, seasonKey, _marketTick))
            .FirstOrDefault();
        var demandText = highDemand is null
            ? ""
            : $"\nYüksek Talep: {highDemand.DisplayName} ({MarketPriceService.GetDemandMultiplier(highDemand.Id, seasonKey, _marketTick):0.00}x)";

        var myFarmValue = LeaderboardService.CalculateFarmValue(
            _progression.EarnedXp,
            _farmhouseLevel,
            _unlockedRegionIds.Count,
            _buildings.Values.Sum(b => b.Level),
            _placedDecorations.Count,
            _waterPumpBuilt);

        var bpText = _backpack.Items.Count == 0
            ? "Çanta boş."
            : "Çanta: " + string.Join(", ", _backpack.Items.Select(kv => $"{GetItemDisplayName(kv.Key)} {kv.Value}"));
        var whText = _warehouse.Items.Count == 0
            ? "Ambar boş."
            : "Ambar: " + string.Join(", ", _warehouse.Items.Select(kv =>
            {
                var unitGold = _catalog.Items.TryGetValue(kv.Key, out var itDef) ? $" ({itDef.BaseSellGold}A)" : "";
                return $"{GetItemDisplayName(kv.Key)} ×{kv.Value}{unitGold}";
            }));

        var text = _hud.CurrentTab switch
        {
            HudTab.WarehouseAndOrders => $"{bpText}\n{whText}{demandText}",
            HudTab.Regions => $"Açık Bölge: {_unlockedRegionIds.Count}/9  •  Ev Sv.{_farmhouseLevel}",
            _ => $"Liderlik: Sen ({_progression.EarnedXp} XP • Değer:{myFarmValue}) | Lig: {_leaguePoints}P"
        };
        _hud.UpdateDynamicTabInfo(text);
    }

    private string GetDynamicGoalHint()
    {
        if (_plots.All(p => !p.IsTilled)) return "İşaretli tarlaya dokun ve sür";
        if (_plots.All(p => p.Logic.ActiveCrop is null) && _backpack.UsedSpace == 0 && _warehouse.UsedSpace == 0)
            return "Sürülü tarlaya basıp tohum ek";
        if (_plots.Any(p => p.Logic.ActiveCrop is not null && !p.Logic.IsReadyToHarvest && p.Logic.Moisture < 15))
            return "💧 İşaretli tarlayı sula";
        if (_plots.Any(p => p.Logic.IsReadyToHarvest))
            return "★ İşaretli tarlayı hasat et";
        if (_animals.Any(kv => IsAnimalUnlocked(kv.Key) && kv.Value.State != AnimalHealthState.Happy))
            return "Hayvan işaretine dokun";
        if (_backpack.UsedSpace > 0)
            return "Ambar'a dokun ve aktar";
        return "Sipariş teslim et veya bölge aç";
    }

    private void RefreshHud()
    {
        var nextLvlXp = _catalog.Levels
            .Where(l => l.Level > _progression.Level)
            .OrderBy(l => l.Level)
            .Select(l => l.RequiredTotalXp)
            .FirstOrDefault();

        var seasonKey = $"season.{Seasons[_seasonIndex].Key.ToLowerInvariant()}";
        var weatherBadge = _weatherIndex switch { 1 => "🌧️", 2 => "🍃", _ => "☀️" };
        _hud.UpdateStats(
            _progression.Level,
            _progression.EarnedXp,
            nextLvlXp,
            _progression.Gold,
            _progression.Diamonds,
            _backpack.UsedSpace,
            _backpack.Capacity,
            _warehouse.UsedSpace,
            _warehouse.Capacity,
            $"{LocalizationService.Get(seasonKey, _language)} • {weatherBadge}",
            GetDynamicGoalHint());

        var unlockMap = _catalog.Crops.ToDictionary(kv => kv.Key, kv => kv.Value.UnlockLevel);
        _hud.UpdateCropSelection(_selectedCropId, _progression.Level, unlockMap);

        var estSellGold = 0;
        foreach (var kvp in _warehouse.Items)
        {
            if (_catalog.Items.TryGetValue(kvp.Key, out var itemDef) && itemDef.Category != ItemCategory.Compost)
                estSellGold += MarketPriceService.GetAdjustedSellPrice(itemDef, Seasons[_seasonIndex].Key, _marketTick) * kvp.Value;
        }
        if (estSellGold > 0 && _unlockedRegionIds.Contains("pazar_meydani"))
            estSellGold = (int)Math.Round(estSellGold * 1.15);
        _hud.UpdateWarehouseSellPreview(estSellGold);

        for (var i = 0; i < _orders.Count; i++)
        {
            var o = _orders[i];
            var reqStr = string.Join(", ", o.Requirements.Select(r => $"{r.Quantity}x {GetItemDisplayName(r.ItemId)}"));
            var label = o.IsCompleted ? $"{o.Title} (Tamamlandı)" : $"{o.Title}: {reqStr} → +{o.RewardGold}A";
            _hud.UpdateOrderButton(i, label, OrderService.CanFulfill(o, _warehouse));
        }

        _hud.UpdateExtraPlotButton(_extraPlotsUnlocked);

        foreach (var r in _catalog.Regions.Values)
        {
            var unlocked = _unlockedRegionIds.Contains(r.Id);
            var text = unlocked ? $"{r.DisplayName} (Odaklan ↗)" : $"{r.DisplayName} (Sv.{r.UnlockLevel} • {r.UnlockCostGold}A)";
            _hud.UpdateRegionButton(r.Id, text, unlocked);
        }

        var visibleQuests = 0;
        for (var i = 0; i < _quests.Count; i++)
        {
            var q = _quests[i];
            var show = !q.IsClaimed && visibleQuests < 3;
            if (show) visibleQuests++;
            var qText = $"{q.Title} [{q.CurrentCount}/{q.TargetCount}] (+{q.RewardGold}A)";
            _hud.UpdateQuestButton(i, qText, q.IsReadyToClaim, show);
        }
        _hud.UpdateHouseAndAudio(_farmhouseLevel, _audio.IsMuted);

        for (var i = 0; i < FestivalProgress.Milestones.Count; i++)
        {
            var m = FestivalProgress.Milestones[i];
            var claimed = _festival.ClaimedTiers.Contains(m.Tier);
            var fText = claimed
                ? $"{m.Title} ✓"
                : $"{m.Title} [{_festival.EventPoints}/{m.RequiredPoints}P] (+{m.RewardDiamonds} E)";
            _hud.UpdateFestivalButton(i, fText, _festival.CanClaimTier(m.Tier));
        }

        RefreshDynamicTabSummary();
    }

    private void SaveGame()
    {
        var data = new FarmSaveData
        {
            SaveVersion = _saveVersion++,
            LastVerifiedServerUtc = DateTimeOffset.UtcNow,
            Gold = _progression.Gold,
            Diamonds = _progression.Diamonds,
            EarnedXp = _progression.EarnedXp,
            BackpackCapacity = _backpack.Capacity,
            WarehouseCapacity = _warehouse.Capacity,
            ExtraPlotsUnlocked = _extraPlotsUnlocked,
            ReservoirStoredWater = _waterNetwork.Nodes["ana_reservoir"].StoredWater,
            ActiveRoofTheme = _activeRoofTheme,
            UnlockedRegionIds = _unlockedRegionIds.ToList(),
            BackpackItems = new Dictionary<string, int>(_backpack.Items),
            WarehouseItems = new Dictionary<string, int>(_warehouse.Items),
            CompletedOrderIds = _orders.Where(o => o.IsCompleted).Select(o => o.OrderId).ToList(),
            ActiveOrders = _orders.Select(o => new OrderSaveState
            {
                OrderId = o.OrderId,
                Title = o.Title,
                Requirements = o.Requirements.Select(r => new OrderRequirementSaveState { ItemId = r.ItemId, Quantity = r.Quantity }).ToList(),
                RewardGold = o.RewardGold,
                RewardXp = o.RewardXp,
                IsCompleted = o.IsCompleted
            }).ToList(),
            ConnectedPlotWaterIds = _plots.Where(p => p.IsWaterConnected).Select(p => p.Logic.WaterNodeId!).ToList(),
            Plots = _plots.Select(p => new PlotSaveState
            {
                PlotId = p.Logic.Id,
                IsTilled = p.IsTilled,
                CropId = p.Logic.ActiveCrop?.Id,
                GrowthElapsedSeconds = p.Logic.GrowthElapsedSeconds,
                Moisture = p.Logic.Moisture,
                CompostId = p.Logic.AppliedCompost?.Id
            }).ToList(),
            Animals = _animals.Select(kv => new AnimalSaveState
            {
                AnimalId = kv.Key,
                Hunger = kv.Value.Hunger,
                Cleanliness = kv.Value.Cleanliness,
                ProgressSeconds = kv.Value.ProgressSeconds,
                PendingOutput = kv.Value.PendingOutput,
                PendingWaste = kv.Value.PendingWaste,
                AnimalCount = kv.Value.AnimalCount
            }).ToList(),
            CompostActiveBatches = _compostStation.ActiveBatches,
            CompostReadyStandard = _compostStation.ReadyStandardCompost,
            CompostBatchElapsedSeconds = _compostStation.BatchElapsedSeconds,
            ProductionJobs = _buildings.SelectMany(kv => kv.Value.Queue.Select(j => new ProductionJobSaveState
            {
                BuildingId = kv.Key,
                RecipeId = j.Recipe.Id,
                ElapsedSeconds = j.ElapsedSeconds
            })).ToList(),
            MainValveOpen = _waterNetwork.Nodes["ana_vana"].IsValveOpen,
            WaterPumpBuilt = _waterPumpBuilt,
            SeasonIndex = _seasonIndex,
            OrderSequence = _orderSequence,
            NeighborLikesGiven = _neighborLikes,
            FarmhouseLevel = _farmhouseLevel,
            BuildingLevels = _buildings.ToDictionary(kv => kv.Key, kv => kv.Value.Level),
            LeaguePoints = _leaguePoints,
            FestivalEventPoints = _festival.EventPoints,
            ClaimedFestivalTiers = _festival.ClaimedTiers.ToList(),
            QuestProgress = _quests.ToDictionary(q => q.Id, q => q.CurrentCount),
            ClaimedQuestIds = _quests.Where(q => q.IsClaimed).Select(q => q.Id).ToList(),
            PlacedDecorations = _placedDecorations.ToList()
        };
        PopulateSaveDataNewFeatures(data);
        LocalSaveService.Save(SaveFilePath, data);
    }

    private void LoadAndReconcileSave()
    {
        var saved = LocalSaveService.Load(SaveFilePath);
        if (saved is null)
        {
            _warehouse.TryAddAll("compost_standard", 1);
            _hud.ShowToast("Farm Villa'ya Hoş Geldin! Eski Kaynak seni bekliyor.");
            return;
        }

        _saveVersion = saved.SaveVersion;
        if (saved.BackpackCapacity > _backpack.Capacity) _backpack.UpgradeCapacity(saved.BackpackCapacity - _backpack.Capacity);
        if (saved.WarehouseCapacity > _warehouse.Capacity) _warehouse.UpgradeCapacity(saved.WarehouseCapacity - _warehouse.Capacity);
        _extraPlotsUnlocked = Math.Clamp(saved.ExtraPlotsUnlocked, 0, 2);
        if (_waterNetwork.Nodes.TryGetValue("ana_reservoir", out var res))
            res.StoredWater = Math.Clamp(saved.ReservoirStoredWater, 0, res.Capacity);
        _activeRoofTheme = saved.ActiveRoofTheme;
        ApplyRoofTheme(_activeRoofTheme);
        _farmhouseLevel = Math.Clamp(saved.FarmhouseLevel, 1, 3);
        ApplyFarmhouseVisualLevel();
        foreach (var kv in saved.BuildingLevels)
        {
            if (_buildings.TryGetValue(kv.Key, out var b))
            {
                b.RestoreLevel(kv.Value);
                if (_diorama.WorkshopUpgradeBadges.TryGetValue(kv.Key, out var badge))
                    badge.Visible = b.Level >= 2;
            }
        }
        _festival.Restore(saved.FestivalEventPoints, saved.ClaimedFestivalTiers);
        _leaguePoints = saved.LeaguePoints;
        foreach (var t in saved.ClaimedFestivalTiers) _offlineService.TryClaimRewardOnce($"festival_tier_{t}");
        foreach (var rid in saved.UnlockedRegionIds) _unlockedRegionIds.Add(rid);
        foreach (var q in _quests)
        {
            if (saved.QuestProgress.TryGetValue(q.Id, out var cnt)) q.CurrentCount = Math.Min(q.TargetCount, cnt);
            if (saved.ClaimedQuestIds.Contains(q.Id))
            {
                q.IsClaimed = true;
                _offlineService.TryClaimRewardOnce($"quest_{q.Id}");
            }
        }
        foreach (var deco in saved.PlacedDecorations)
        {
            _placedDecorations.Add(deco);
            DioramaBuilder.SpawnDecoration(this, deco.Kind, new Vector3(deco.X, deco.Y, deco.Z));
        }
        _neighborLikes = Math.Max(_neighborLikes, saved.NeighborLikesGiven);
        LoadSaveDataNewFeatures(saved);

        if (saved.Gold > _progression.Gold) _progression.AddGold(saved.Gold - _progression.Gold);
        else if (saved.Gold < _progression.Gold) _progression.TrySpendGold(_progression.Gold - saved.Gold);
        if (saved.EarnedXp > 0) _progression.AddEarnedXp(saved.EarnedXp, _catalog.Levels);
        if (saved.Diamonds > 0) _progression.AddDiamonds(saved.Diamonds);

        foreach (var kv in saved.BackpackItems) _backpack.TryAddAll(kv.Key, kv.Value);
        foreach (var kv in saved.WarehouseItems) _warehouse.TryAddAll(kv.Key, kv.Value);
        if (saved.ActiveOrders is { Count: > 0 })
        {
            _orders = saved.ActiveOrders.Select(so => new MarketOrder
            {
                OrderId = so.OrderId,
                Title = so.Title,
                Requirements = so.Requirements.Select(r => new OrderRequirement(r.ItemId, r.Quantity)).ToList(),
                RewardGold = so.RewardGold,
                RewardXp = so.RewardXp,
                IsCompleted = so.IsCompleted
            }).ToList();
        }
        else
        {
            foreach (var o in _orders)
            {
                if (saved.CompletedOrderIds.Contains(o.OrderId)) o.IsCompleted = true;
            }
        }

        _waterNetwork.Nodes["ana_vana"].IsValveOpen = saved.MainValveOpen;
        _waterPumpBuilt = saved.WaterPumpBuilt;
        if (_waterPumpBuilt)
        {
            _waterNetwork.Connect("ana_kanal", "water_pump");
            if (_diorama.WaterPumpMesh is not null) _diorama.WaterPumpMesh.Visible = true;
        }
        _seasonIndex = Math.Clamp(saved.SeasonIndex, 0, Seasons.Length - 1);
        _orderSequence = Math.Max(4, saved.OrderSequence);
        UpdateWaterCanalVisuals();
        UpdateRegionVisuals();
        foreach (var p in _plots)
        {
            if (saved.ConnectedPlotWaterIds.Contains(p.Logic.WaterNodeId!) && !p.IsWaterConnected)
            {
                var src = (p.Elevation > 0 && _waterPumpBuilt) ? "water_pump" : "ana_kanal";
                _waterNetwork.Connect(src, p.Logic.WaterNodeId!);
                p.IsWaterConnected = true;
                p.BranchCanal.Visible = true;
            }

            var savedPlot = saved.Plots.FirstOrDefault(sp => sp.PlotId == p.Logic.Id);
            if (savedPlot is not null)
            {
                p.IsTilled = savedPlot.IsTilled;
                if (!string.IsNullOrWhiteSpace(savedPlot.CropId) && _catalog.Crops.TryGetValue(savedPlot.CropId, out var cropDef))
                {
                    p.Logic.TryPlant(cropDef);
                }
                CompostTierDefinition? compost = null;
                if (!string.IsNullOrWhiteSpace(savedPlot.CompostId))
                    compost = _catalog.CompostTiers.Values.FirstOrDefault(c => c.Id == savedPlot.CompostId);
                p.Logic.RestoreProgress(savedPlot.Moisture, savedPlot.GrowthElapsedSeconds, compost);
            }
        }

        foreach (var sa in saved.Animals)
        {
            if (_animals.TryGetValue(sa.AnimalId, out var pen))
                pen.RestoreState(sa.Hunger, sa.Cleanliness, sa.ProgressSeconds, sa.PendingOutput, sa.PendingWaste, sa.AnimalCount);
        }
        _compostStation.RestoreState(saved.CompostActiveBatches, saved.CompostReadyStandard, saved.CompostBatchElapsedSeconds);
        foreach (var pj in saved.ProductionJobs)
        {
            if (_buildings.TryGetValue(pj.BuildingId, out var bld) && _catalog.Recipes.TryGetValue(pj.RecipeId, out var rec))
            {
                bld.RestoreQueueJob(rec, pj.ElapsedSeconds);
            }
        }

        var recon = _offlineService.Reconcile(saved.LastVerifiedServerUtc, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, saved.SaveVersion, saved.SaveVersion);
        if (recon.Accepted)
        {
            _saveVersion = Math.Max(1, recon.NewSaveVersion);
            if (recon.WasClockTamperDetected)
            {
                _hud.ShowToast(recon.Reason);
            }
            else if (recon.ApprovedElapsedSeconds > 0)
            {
                SimulateWorld(Math.Min(recon.ApprovedElapsedSeconds, 600));
                if (recon.ApprovedElapsedSeconds >= 5)
                {
                    var mins = Math.Max(1, (int)Math.Round(recon.ApprovedElapsedSeconds / 60.0));
                    _hud.ShowToast($"Hoş Geldin! Çevrimdışı {mins} dk ilerleme uygulandı.");
                }
            }
        }
    }
}
