using System;
using System.Collections.Generic;
using System.Linq;
using FarmVilla.Core.Economy;
using FarmVilla.Core.Social;
using FarmVilla.Services;
using Godot;

namespace FarmVilla.GameClient;

public partial class FarmValleyController
{
    private FeatureHubOverlay _featureHub = null!;
    private readonly IBillingService _billingService = new SandboxPlayBillingService();

    private string _playerName = "Çiftçi";
    private string _friendCode = string.Empty;
    private string _equippedOutfitId = "pink_dress";
    private string _equippedHatId = "straw_pink";
    private string _equippedShoesId = "magenta_heels";
    private string _equippedAccessoryId = "none";
    private readonly HashSet<string> _ownedCosmeticIds = new(StringComparer.OrdinalIgnoreCase) { "pink_dress", "straw_pink", "magenta_heels", "none" };
    private readonly HashSet<string> _ownedPremiumAnimalIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _unlockedIslandIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _repairedIslandHouseIds = new(StringComparer.OrdinalIgnoreCase);
    private List<FriendProfile> _friends = new();
    private readonly Dictionary<string, SavedVector3> _movedBuildingPositions = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _sandboxBillingReceipts = new();
    private List<FarmQuest> _dailyQuests = new();
    private List<FarmQuest> _weeklyQuests = new();
    private DateTimeOffset _dailyQuestResetUtc = DateTimeOffset.UtcNow;
    private DateTimeOffset _weeklyQuestResetUtc = DateTimeOffset.UtcNow;
    private readonly Dictionary<string, double> _islandHarvestCooldowns = new(StringComparer.OrdinalIgnoreCase);

    private string? _movingBuildingId;
    private string? _visitingFriendName;
    private string? _previewingIslandId;
    private string? _previewIslandArg;
    private bool _previewFeatureHub;
    private FeatureTab _previewFeatureTab = FeatureTab.Profile;

    private static readonly (string Id, string DisplayName)[] MovableBuildingLabels =
    {
        ("farmhouse", "Ana Ev"),
        ("warehouse", "Ambar"),
        ("bakery", "Taş Fırın"),
        ("well", "Taş Kuyu"),
        ("windmill", "Yel Değirmeni"),
        ("mill", "Su Değirmeni"),
        ("dairy", "Mandıra"),
        ("loom", "Dokuma Tezgâhı"),
        ("jam_kitchen", "Reçel Atölyesi"),
        ("compost", "Kompost Alanı"),
        ("reservoir", "Su Rezervuarı"),
        ("farm_bell", "Bereket Çanı"),
        ("chicken_coop", "Tavuk Kümesi"),
        ("cow_barn", "İnek Ahırı"),
        ("sheep_pen", "Koyun Ağılı"),
        ("pig_pen", "Domuz Ağılı"),
        ("apiary", "Arılık")
    };

    private void InitializeNewFeatures(string[] cliArgs)
    {
        _friendCode = FriendDirectoryService.GeneratePlayerFriendCode(System.Environment.MachineName);
        _friends = FriendDirectoryService.CreateDefaultNeighbors();
        _dailyQuests = QuestService.CreateDailyQuests();
        _weeklyQuests = QuestService.CreateWeeklyQuests();

        _featureHub = new FeatureHubOverlay { Name = "FeatureHub" };
        AddChild(_featureHub);
        _hud.ExtraUiHitTest = pos => _featureHub.IsPointOverUi(pos);

        _hud.ProfileRequested += () => OpenFeatureTab(FeatureTab.Profile);
        _hud.StoreRequested += () => OpenFeatureTab(FeatureTab.Store);
        _hud.QuestsRequested += () => OpenFeatureTab(FeatureTab.Quests);
        _hud.SocialRequested += () => OpenFeatureTab(FeatureTab.Social);
        _hud.IslandsRequested += () => OpenFeatureTab(FeatureTab.Islands);
        _hud.MoveModeRequested += () => OpenFeatureTab(FeatureTab.MoveBuildings);
        _hud.ModalOpened += () => _featureHub.Close();
        _featureHub.OverlayOpened += () =>
        {
            _hud.CloseAllPopups();
            _featureHub.HideIslandPreviewBanner();
            _hud.SetSideShortcutsVisible(false);
        };

        _featureHub.OverlayClosed += () =>
        {
            _cameraRig.InputBlocked = _hud.IsModalOpen || _fishingView.IsActive;
            if (_previewingIslandId is null)
                _hud.SetSideShortcutsVisible(true);
        };
        _featureHub.PlayerNameChanged += OnPlayerNameChanged;
        _featureHub.WardrobeItemClicked += OnWardrobeItemClicked;
        _featureHub.DiamondPackPurchaseRequested += OnDiamondPackPurchaseRequested;
        _featureHub.PremiumAnimalPurchaseRequested += OnPremiumAnimalPurchaseRequested;
        _featureHub.StoreDecorOrSeedRequested += OnStoreDecorOrSeedRequested;
        _featureHub.QuestClaimRequested += OnFeatureQuestClaimRequested;
        _featureHub.AddFriendRequested += OnAddFriendRequested;
        _featureHub.VisitFriendRequested += OnVisitFriendRequested;
        _featureHub.LikeFriendRequested += OnLikeFriendRequested;
        _featureHub.RemoveFriendRequested += OnRemoveFriendRequested;
        _featureHub.IslandPreviewRequested += OnIslandPreviewRequested;
        _featureHub.IslandUnlockRequested += OnIslandUnlockRequested;
        _featureHub.IslandRepairHouseRequested += OnIslandRepairHouseRequested;
        _featureHub.IslandHarvestRequested += OnIslandHarvestRequested;
        _featureHub.ExitIslandPreviewRequested += OnExitIslandPreviewRequested;
        _featureHub.StartMoveBuildingRequested += OnStartMoveBuildingRequested;
        _featureHub.CancelMoveBuildingRequested += OnCancelMoveBuildingRequested;
        _featureHub.ExitVisitRequested += OnExitFriendVisitRequested;

        foreach (var arg in cliArgs)
        {
            if (arg.StartsWith("--preview-hub=", StringComparison.OrdinalIgnoreCase))
            {
                _previewFeatureHub = true;
                var tabName = arg["--preview-hub=".Length..];
                _previewFeatureTab = tabName.ToLowerInvariant() switch
                {
                    "store" => FeatureTab.Store,
                    "quests" => FeatureTab.Quests,
                    "social" => FeatureTab.Social,
                    "islands" => FeatureTab.Islands,
                    "move" => FeatureTab.MoveBuildings,
                    _ => FeatureTab.Profile
                };
            }
            else if (arg.StartsWith("--preview-island=", StringComparison.OrdinalIgnoreCase))
            {
                _previewIslandArg = arg["--preview-island=".Length..];
            }
            else if (arg.Equals("--preview-island-repaired", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var isl in FloatingIslandCatalog.All)
                {
                    _unlockedIslandIds.Add(isl.Id);
                    _repairedIslandHouseIds.Add(isl.Id);
                }
            }
        }
    }

    private void ApplyStartupNewFeatureState()
    {
        _farmer.ApplyWardrobe(_equippedOutfitId, _equippedHatId, _equippedShoesId, _equippedAccessoryId);
        ApplyPremiumAnimalVisibility();
        ApplyMovedBuildingPositions();
        ApplyIslandVisualStates();
        CheckQuestResets();

        if (!string.IsNullOrWhiteSpace(_previewIslandArg))
            EnterIslandPreview(_previewIslandArg, snapCamera: true);
        else if (_previewFeatureHub)
            OpenFeatureTab(_previewFeatureTab);
    }

    private void TickNewFeatures(double delta)
    {
        // Gently bob the 3 floating sky islands
        var idx = 0;
        foreach (var kv in _diorama.FloatingIslandNodes)
        {
            if (_diorama.FloatingIslandBasePos.TryGetValue(kv.Key, out var basePos))
                kv.Value.Position = new Vector3(basePos.X, basePos.Y + Mathf.Sin((float)_ambientTime * 0.85f + idx * 1.9f) * 0.55f, basePos.Z);
            idx++;
        }

        // Decrement island fruit harvest cooldowns
        var keys = _islandHarvestCooldowns.Keys.ToList();
        foreach (var k in keys)
        {
            if (_islandHarvestCooldowns[k] > 0)
                _islandHarvestCooldowns[k] = Math.Max(0, _islandHarvestCooldowns[k] - delta);
        }
    }

    private void OpenFeatureTab(FeatureTab tab)
    {
        _hud.CloseAllPopups();
        _cameraRig.InputBlocked = true;
        _featureHub.Open(tab, BuildFeatureSnapshot());
    }

    private void RefreshFeatureHub()
    {
        if (_featureHub is not null && _featureHub.IsOpen)
            _featureHub.Refresh(BuildFeatureSnapshot());
    }

    private int CalculateCurrentFarmValue()
    {
        var totalBldgLvls = _buildings.Values.Sum(b => b.Level);
        return LeaderboardService.CalculateFarmValue(
            _progression.EarnedXp,
            _farmhouseLevel,
            _unlockedRegionIds.Count,
            totalBldgLvls,
            _placedDecorations.Count,
            _waterPumpBuilt,
            _ownedPremiumAnimalIds.Count,
            _unlockedIslandIds.Count,
            _repairedIslandHouseIds.Count);
    }

    private FeatureHubSnapshot BuildFeatureSnapshot()
    {
        var farmValue = CalculateCurrentFarmValue();
        var totalAnimals = _animals.Values.Sum(a => a.AnimalCount) + _ownedPremiumAnimalIds.Count;
        var allProfiles = new List<PlayerLeaderboardProfile>
        {
            new()
            {
                PlayerId = "local_player",
                DisplayName = $"{_playerName} (Sen)",
                EarnedXp = _progression.EarnedXp,
                FarmValue = farmValue,
                LeaguePoints = _leaguePoints
            }
        };
        foreach (var f in _friends)
        {
            allProfiles.Add(new PlayerLeaderboardProfile
            {
                PlayerId = f.FriendCode,
                DisplayName = f.DisplayName,
                EarnedXp = f.EarnedXp,
                FarmValue = f.FarmValue
            });
        }

        var movable = MovableBuildingLabels
            .Where(m => _diorama.MovableBuildings.ContainsKey(m.Id))
            .ToList();

        return new FeatureHubSnapshot(
            _playerName,
            _friendCode,
            _progression.Level,
            _progression.EarnedXp,
            _progression.Gold,
            _progression.Diamonds,
            farmValue,
            _unlockedRegionIds.Count,
            _unlockedIslandIds.Count,
            totalAnimals,
            _equippedOutfitId,
            _equippedHatId,
            _equippedShoesId,
            _equippedAccessoryId,
            _ownedCosmeticIds,
            _ownedPremiumAnimalIds,
            _unlockedIslandIds,
            _repairedIslandHouseIds,
            _billingService.AvailablePacks,
            _dailyQuests,
            _weeklyQuests,
            _friends,
            LeaderboardService.RankByEarnedXp(allProfiles),
            LeaderboardService.RankByFarmValue(allProfiles),
            movable,
            _isVisitingNeighbor,
            _visitingFriendName);
    }

    // --- 1. Building Move Mode (Mountains, Rivers, Aqueduct, Bridges, and Pond EXCLUDED) ---
    private void OnStartMoveBuildingRequested(string buildingId)
    {
        if (GuardReadOnlyVisit()) return;
        if (!_diorama.MovableBuildings.ContainsKey(buildingId))
        {
            _hud.ShowToast("Bu yapı taşınamaz (dağ, nehir, köprü ve gölet sabit).");
            return;
        }
        _movingBuildingId = buildingId;
        var label = MovableBuildingLabels.FirstOrDefault(m => m.Id == buildingId).DisplayName ?? buildingId;
        _featureHub.SetMoveModeBanner(true, label);
        _hud.ShowToast($"Taşıma modu aktif: {label} için yeni konuma dokun!");
    }

    private void OnCancelMoveBuildingRequested()
    {
        _movingBuildingId = null;
        _featureHub.SetMoveModeBanner(false);
    }

    private static string ResolveHotspotIdForBuilding(string buildingId) => buildingId switch
    {
        "chicken_coop" => "chicken",
        "cow_barn" => "cow",
        "sheep_pen" => "sheep",
        "pig_pen" => "pig",
        _ => buildingId
    };

    private void RelocateBuildingAndLinks(string buildingId, Node3D node, Vector3 targetPos)
    {
        var delta = targetPos - node.Position;
        node.Position = targetPos;
        var hotspotId = ResolveHotspotIdForBuilding(buildingId);
        for (var i = 0; i < _diorama.Hotspots.Count; i++)
        {
            var hs = _diorama.Hotspots[i];
            if (hs.Id.Equals(hotspotId, StringComparison.OrdinalIgnoreCase))
            {
                _diorama.Hotspots[i] = hs with { WorldPos = targetPos, PinPos = hs.PinPos + delta };
                if (_diorama.InteractivePins.TryGetValue(hs.Id, out var pin))
                    pin.GlobalPosition += delta;
            }
        }
        if (_diorama.AnimalHomePositions.ContainsKey(hotspotId))
            _diorama.AnimalHomePositions[hotspotId] = targetPos;
    }

    private bool TryHandleMoveBuildingClick(Vector2 screenPos)
    {
        if (_movingBuildingId is null) return false;
        var cam = _cameraRig.Camera;
        if (cam is null) return false;

        var origin = cam.ProjectRayOrigin(screenPos);
        var dir = cam.ProjectRayNormal(screenPos);
        if (Mathf.Abs(dir.Y) < 0.0001f) return true;

        var t = (0.0f - origin.Y) / dir.Y;
        if (t < 0) return true;
        var hit = origin + dir * t;

        // Protect Mountains (north Z), River channel, and Enlarged Fishing Pond!
        if (hit.Z < -42.0f)
        {
            _hud.ShowToast("Dağ bölgesine yapı taşınamaz!");
            return true;
        }
        var rawZ = hit.Z / DioramaBuilder.Spread;
        var riverX = DioramaBuilder.RiverCenterX(rawZ) * DioramaBuilder.Spread;
        if (Math.Abs(hit.X - riverX) < 9.5f)
        {
            _hud.ShowToast("Nehir ve kıyı şeridi üzerine yapı taşınamaz!");
            return true;
        }
        var pondWorld = DioramaBuilder.ExpandPos(1.6f, 0.0f, 17.4f);
        if (new Vector2(hit.X - pondWorld.X, hit.Z - pondWorld.Z).Length() < 9.5f)
        {
            _hud.ShowToast("Balık göleti üzerine yapı taşınamaz!");
            return true;
        }

        if (_diorama.MovableBuildings.TryGetValue(_movingBuildingId, out var node))
        {
            var newPos = new Vector3(hit.X, node.Position.Y, hit.Z);
            RelocateBuildingAndLinks(_movingBuildingId, node, newPos);
            _movedBuildingPositions[_movingBuildingId] = new SavedVector3 { X = newPos.X, Y = newPos.Y, Z = newPos.Z };

            var label = MovableBuildingLabels.FirstOrDefault(m => m.Id == _movingBuildingId).DisplayName ?? _movingBuildingId;
            _hud.ShowToast($"✓ {label} yeni konumuna taşındı!");
            _audio.PlayHarvestChime();
            SaveGame();
        }

        OnCancelMoveBuildingRequested();
        return true;
    }

    private void ApplyMovedBuildingPositions()
    {
        foreach (var kv in _movedBuildingPositions)
        {
            if (_diorama.MovableBuildings.TryGetValue(kv.Key, out var node))
                RelocateBuildingAndLinks(kv.Key, node, new Vector3(kv.Value.X, kv.Value.Y, kv.Value.Z));
        }
    }

    // --- 2 & 3. Profile Name & Wardrobe ---
    private void OnPlayerNameChanged(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
        {
            _hud.ShowToast("İsim boş olamaz.");
            return;
        }
        _playerName = newName.Length > 24 ? newName[..24] : newName;
        _hud.ShowToast($"Profil adı güncellendi: {_playerName}");
        RefreshFeatureHub();
        SaveGame();
    }

    private void OnWardrobeItemClicked(string itemId)
    {
        if (GuardReadOnlyVisit()) return;
        var item = FarmerWardrobeCatalog.Find(itemId);
        if (item is null) return;

        var owned = item.StarterOwned || _ownedCosmeticIds.Contains(item.Id);
        if (!owned)
        {
            if (item.DiamondPrice > 0)
            {
                if (!_progression.TrySpendDiamonds(item.DiamondPrice))
                {
                    _hud.ShowToast($"Yetersiz Elmas ({item.DiamondPrice}E gerekiyor). Mağaza'dan yükleyebilirsin!");
                    return;
                }
            }
            else if (item.GoldPrice > 0)
            {
                if (!_progression.TrySpendGold(item.GoldPrice))
                {
                    _hud.ShowToast($"Yetersiz Altın ({item.GoldPrice}A gerekiyor).");
                    return;
                }
            }
            _ownedCosmeticIds.Add(item.Id);
            _hud.ShowToast($"🛍 {item.DisplayName} satın alındı ve giyildi!");
        }

        switch (item.Slot)
        {
            case WardrobeSlot.Outfit: _equippedOutfitId = item.Id; break;
            case WardrobeSlot.Hat: _equippedHatId = item.Id; break;
            case WardrobeSlot.Shoes: _equippedShoesId = item.Id; break;
            case WardrobeSlot.Accessory: _equippedAccessoryId = item.Id; break;
        }

        _farmer.ApplyWardrobe(_equippedOutfitId, _equippedHatId, _equippedShoesId, _equippedAccessoryId);
        _audio.PlayHarvestChime();
        RefreshHud();
        RefreshFeatureHub();
        SaveGame();
    }

    // --- 4 & 5 & 8. Store, Sandbox Play Store Top-Up & Premium Animals ---
    private void OnDiamondPackPurchaseRequested(string productId)
    {
        var result = _billingService.PurchasePack(productId);
        if (!result.Success)
        {
            _hud.ShowToast(result.Message);
            return;
        }
        _progression.AddDiamonds(result.CreditedDiamonds);
        _sandboxBillingReceipts.Add(result.ReceiptId);
        _audio.PlayHarvestChime();
        _hud.ShowToast(result.Message);
        RefreshHud();
        RefreshFeatureHub();
        SaveGame();
    }

    private void OnPremiumAnimalPurchaseRequested(string animalId)
    {
        if (GuardReadOnlyVisit()) return;
        var def = PremiumAnimalCatalog.Find(animalId);
        if (def is null) return;
        if (_ownedPremiumAnimalIds.Contains(def.Id))
        {
            _hud.ShowToast($"{def.DisplayName} zaten çiftliğinde!");
            return;
        }
        if (!_progression.TrySpendDiamonds(def.DiamondPrice))
        {
            _hud.ShowToast($"Yetersiz Elmas ({def.DiamondPrice}E). Mağaza'dan Elmas yükleyebilirsin!");
            return;
        }
        _ownedPremiumAnimalIds.Add(def.Id);
        ApplyPremiumAnimalVisibility();
        _audio.PlayHarvestChime();
        _hud.ShowToast($"🐾 {def.DisplayName} çiftliğine katıldı!");
        RefreshHud();
        RefreshFeatureHub();
        SaveGame();
    }

    private void ApplyPremiumAnimalVisibility()
    {
        foreach (var kv in _diorama.PremiumAnimalNodes)
            kv.Value.Visible = _ownedPremiumAnimalIds.Contains(kv.Key);
    }

    private void OnStoreDecorOrSeedRequested(string key)
    {
        if (GuardReadOnlyVisit()) return;
        switch (key)
        {
            case "tree":
            case "flower":
            case "bench":
            case "lantern":
                OnPlaceDecoration(key);
                break;
            case "compost_pack":
                if (!_progression.TrySpendGold(25)) { _hud.ShowToast("25 Altın gerekiyor."); return; }
                _warehouse.TryAddAll("compost_standard", 2);
                _hud.ShowToast("♻ +2 Standart Kompost ambara eklendi!");
                break;
            case "water_refill":
                if (!_progression.TrySpendGold(15)) { _hud.ShowToast("15 Altın gerekiyor."); return; }
                if (_waterNetwork.Nodes.TryGetValue("ana_reservoir", out var res))
                    res.StoredWater = res.Capacity;
                _audio.PlayWaterChime();
                _hud.ShowToast("💧 Su rezervuarı tamamen dolduruldu!");
                break;
        }
        RefreshHud();
        RefreshFeatureHub();
        SaveGame();
    }

    // --- 6 & 7. Friends & Visit & Leaderboards ---
    private void OnAddFriendRequested(string rawCode)
    {
        if (FriendDirectoryService.TryAddFriend(_friends, rawCode, _friendCode, out var msg))
        {
            _audio.PlayHarvestChime();
            SaveGame();
        }
        _hud.ShowToast(msg);
        RefreshFeatureHub();
    }

    private void OnVisitFriendRequested(string friendCode)
    {
        var f = _friends.FirstOrDefault(x => x.FriendCode.Equals(friendCode, StringComparison.OrdinalIgnoreCase));
        if (f is null) return;
        _isVisitingNeighbor = true;
        _visitingFriendName = f.DisplayName;
        _hud.ShowToast($"👀 {f.DisplayName} çiftliğini ziyaret ediyorsun (salt-okunur mod).");
        _featureHub.Close();
        RefreshHud();
    }

    private void OnExitFriendVisitRequested()
    {
        _isVisitingNeighbor = false;
        _visitingFriendName = null;
        _hud.ShowToast("🏠 Kendi çiftliğine döndün.");
        RefreshFeatureHub();
        RefreshHud();
    }

    private void OnLikeFriendRequested(string friendCode)
    {
        var idx = _friends.FindIndex(x => x.FriendCode.Equals(friendCode, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) return;
        var f = _friends[idx];
        _friends[idx] = f with { LikesCount = f.LikesCount + 1 };
        _neighborLikes++;
        _hud.ShowToast($"❤ {f.DisplayName} çiftliğine beğeni bıraktın!");
        RefreshFeatureHub();
        SaveGame();
    }

    private void OnRemoveFriendRequested(string friendCode)
    {
        if (FriendDirectoryService.TryRemoveFriend(_friends, friendCode))
        {
            _hud.ShowToast($"{friendCode} arkadaş listesinden çıkarıldı.");
            RefreshFeatureHub();
            SaveGame();
        }
    }

    // --- 9. Daily & Weekly Quests ---
    private void CheckQuestResets()
    {
        var now = DateTimeOffset.UtcNow;
        if (QuestService.ShouldResetDaily(_dailyQuestResetUtc, now))
        {
            _dailyQuests = QuestService.CreateDailyQuests();
            _dailyQuestResetUtc = now;
        }
        if (QuestService.ShouldResetWeekly(_weeklyQuestResetUtc, now))
        {
            _weeklyQuests = QuestService.CreateWeeklyQuests();
            _weeklyQuestResetUtc = now;
        }
    }

    private void RecordDailyWeeklyProgress(string questId, int delta = 1)
    {
        QuestService.RecordProgress(_dailyQuests, questId, delta);
        QuestService.RecordProgress(_weeklyQuests, questId, delta);
    }

    private void OnFeatureQuestClaimRequested(string questId)
    {
        if (GuardReadOnlyVisit()) return;
        var q = _dailyQuests.Concat(_weeklyQuests).FirstOrDefault(x => x.Id.Equals(questId, StringComparison.OrdinalIgnoreCase));
        if (q is null || !q.IsReadyToClaim) return;

        if (QuestService.TryClaimReward(q, _progression, _catalog.Levels, id => _offlineService.TryClaimRewardOnce($"{id}_{DateTimeOffset.UtcNow:yyyyMMdd}")))
        {
            _audio.PlayHarvestChime();
            var dText = q.RewardDiamonds > 0 ? $", +{q.RewardDiamonds}E" : "";
            _hud.ShowToast($"🎉 Ödül alındı: +{q.RewardGold}A, +{q.RewardXp} XP{dText}");
            RefreshHud();
            RefreshFeatureHub();
            SaveGame();
        }
    }

    // --- 10. Floating Sky Islands ---
    private void ApplyIslandVisualStates(bool animateGrowthForId = false, string? growIslandId = null)
    {
        foreach (var def in FloatingIslandCatalog.All)
        {
            var unlocked = _unlockedIslandIds.Contains(def.Id);
            var repaired = _repairedIslandHouseIds.Contains(def.Id);

            if (_diorama.FloatingIslandNodes.TryGetValue(def.Id, out var node))
            {
                var targetScale = Vector3.One * (DioramaBuilder.ModelScale * (unlocked ? 1.0f : 0.62f));
                if (animateGrowthForId && string.Equals(growIslandId, def.Id, StringComparison.OrdinalIgnoreCase))
                {
                    var tw = CreateTween();
                    tw.SetTrans(Tween.TransitionType.Back);
                    tw.SetEase(Tween.EaseType.Out);
                    tw.TweenProperty(node, "scale", targetScale, 0.75);
                }
                else
                {
                    node.Scale = targetScale;
                }
            }

            if (_diorama.IslandRuinedHouses.TryGetValue(def.Id, out var ruined))
                ruined.Visible = !repaired;
            if (_diorama.IslandRepairedHouses.TryGetValue(def.Id, out var restored))
                restored.Visible = repaired;

            if (_diorama.InteractivePins.TryGetValue($"island_{def.Id}", out var pin))
            {
                pin.Visible = !string.Equals(_previewingIslandId, def.Id, StringComparison.OrdinalIgnoreCase);
                pin.Text = unlocked
                    ? (repaired ? $"☁ {def.DisplayName} ✓" : $"☁ {def.DisplayName} (Evi Onar)")
                    : $"☁ {def.DisplayName} (Önizle)";
            }
        }
    }

    private void RefreshIslandPreviewBannerIfActive()
    {
        if (_previewingIslandId is null) return;
        var def = FloatingIslandCatalog.Find(_previewingIslandId);
        if (def is null) return;
        _featureHub.ShowIslandPreviewBanner(
            def,
            _unlockedIslandIds.Contains(def.Id),
            _repairedIslandHouseIds.Contains(def.Id),
            _progression.Gold,
            _progression.Diamonds);
    }

    private void OnIslandPreviewRequested(string islandId) => EnterIslandPreview(islandId, snapCamera: false);

    private void EnterIslandPreview(string islandId, bool snapCamera)
    {
        var def = FloatingIslandCatalog.Find(islandId);
        if (def is null || !_diorama.FloatingIslandBasePos.TryGetValue(def.Id, out var pos)) return;

        _previewingIslandId = def.Id;
        _hud.CloseAllPopups();
        _featureHub.Close();
        _hud.SetSideShortcutsVisible(false);

        var unlocked = _unlockedIslandIds.Contains(def.Id);
        var targetOrtho = unlocked ? 43.0f : 34.0f;
        ApplyIslandVisualStates();
        var focusTarget = new Vector3(pos.X, pos.Y, pos.Z);
        if (snapCamera)
            _cameraRig.SnapTo(focusTarget, targetOrtho);
        else
            _cameraRig.FocusOn(focusTarget);

        _cameraRig.InputBlocked = false;
        RefreshIslandPreviewBannerIfActive();
        _hud.ShowToast(unlocked
            ? $"☁ {def.DisplayName} adasındasın."
            : $"👁 {def.DisplayName} önizleme modu — Satın alınca tam çiftlik boyutuna büyür!");
    }

    private void OnExitIslandPreviewRequested()
    {
        _previewingIslandId = null;
        ApplyIslandVisualStates();
        _featureHub.HideIslandPreviewBanner();
        _hud.SetSideShortcutsVisible(true);
        _cameraRig.FocusOn(new Vector3(-2.6f * 2.4f, 0, 1.2f * 2.4f));
        _hud.ShowToast("🏠 Ana çiftliğe dönüldü.");
    }

    private void OnIslandUnlockRequested(string islandRequest)
    {
        if (GuardReadOnlyVisit()) return;
        var parts = islandRequest.Split('|');
        var islandId = parts[0];
        var payWithDiamonds = parts.Length > 1 && parts[1] == "diamond";

        var def = FloatingIslandCatalog.Find(islandId);
        if (def is null) return;
        if (_unlockedIslandIds.Contains(def.Id)) return;

        if (_progression.Level < def.RequiredLevel)
        {
            _hud.ShowToast($"Bu ada Seviye {def.RequiredLevel} ile açılır.");
            return;
        }
        var paid = payWithDiamonds
            ? _progression.TrySpendDiamonds(def.UnlockDiamonds)
            : _progression.TrySpendGold(def.UnlockGold);

        if (paid)
        {
            _unlockedIslandIds.Add(def.Id);
            ApplyIslandVisualStates(animateGrowthForId: true, growIslandId: def.Id);
            _audio.PlayHarvestChime();
            _hud.ShowToast($"☁ {def.DisplayName} açıldı ve tam çiftlik boyutuna büyüdü! Şimdi eski taş evi onarabilirsin.");
            RefreshHud();
            RefreshFeatureHub();
            RefreshIslandPreviewBannerIfActive();
            SaveGame();
        }
        else
        {
            _hud.ShowToast(payWithDiamonds
                ? $"Yetersiz Elmas ({def.UnlockDiamonds}E gerekiyor)."
                : $"Yetersiz Altın ({def.UnlockGold}A gerekiyor).");
        }
    }

    private void OnIslandRepairHouseRequested(string islandId)
    {
        if (GuardReadOnlyVisit()) return;
        var def = FloatingIslandCatalog.Find(islandId);
        if (def is null) return;
        if (!_unlockedIslandIds.Contains(def.Id))
        {
            _hud.ShowToast("Eski taş evi onarmak için önce adayı satın almalısın.");
            return;
        }
        if (_repairedIslandHouseIds.Contains(def.Id))
        {
            _hud.ShowToast("Bu adanın taş evi zaten onarıldı!");
            return;
        }
        if (!_progression.TrySpendGold(def.RepairHouseGold))
        {
            _hud.ShowToast($"Taş evi onarmak için {def.RepairHouseGold} Altın gerekiyor.");
            return;
        }

        _repairedIslandHouseIds.Add(def.Id);
        _progression.AddEarnedXp(65, _catalog.Levels);
        ApplyIslandVisualStates();
        _audio.PlayHarvestChime();
        _hud.ShowToast($"🏠 {def.DisplayName} eski taş evi onarıldı! (+65 XP, Çiftlik Değeri +220, 2× {def.ExclusiveFruitName} bonusu)");
        RefreshHud();
        RefreshFeatureHub();
        RefreshIslandPreviewBannerIfActive();
        SaveGame();
    }

    private void OnIslandHarvestRequested(string islandId)
    {
        if (GuardReadOnlyVisit()) return;
        var def = FloatingIslandCatalog.Find(islandId);
        if (def is null || !_unlockedIslandIds.Contains(def.Id)) return;

        if (_islandHarvestCooldowns.TryGetValue(def.Id, out var rem) && rem > 0)
        {
            _hud.ShowToast($"Meyveler olgunlaşıyor ({rem:0} sn).");
            return;
        }
        var harvestAmount = _repairedIslandHouseIds.Contains(def.Id) ? 2 : 1;
        if (!_backpack.CanFitAll(harvestAmount))
        {
            _hud.ShowToast("Sırt çantası dolu; önce ambara aktar!");
            return;
        }

        _islandHarvestCooldowns[def.Id] = 45.0;
        _backpack.TryAddAll(def.ExclusiveFruitItemId, harvestAmount);
        var xpGain = harvestAmount * 24;
        _progression.AddEarnedXp(xpGain, _catalog.Levels);
        RecordDailyWeeklyProgress("d_harvest_5", harvestAmount);
        RecordDailyWeeklyProgress("w_harvest_25", harvestAmount);
        _audio.PlayHarvestChime();
        _hud.ShowToast($"☁ +{harvestAmount} {def.ExclusiveFruitName} (+{xpGain} XP)!");
        RefreshHud();
        RefreshFeatureHub();
        RefreshIslandPreviewBannerIfActive();
        SaveGame();
    }

    private void PopulateSaveDataNewFeatures(FarmSaveData data)
    {
        data.PlayerName = _playerName;
        data.FriendCode = _friendCode;
        data.EquippedOutfitId = _equippedOutfitId;
        data.EquippedHatId = _equippedHatId;
        data.EquippedShoesId = _equippedShoesId;
        data.EquippedAccessoryId = _equippedAccessoryId;
        data.OwnedCosmeticIds = _ownedCosmeticIds.ToList();
        data.OwnedPremiumAnimalIds = _ownedPremiumAnimalIds.ToList();
        data.UnlockedIslandIds = _unlockedIslandIds.ToList();
        data.RepairedIslandHouseIds = _repairedIslandHouseIds.ToList();
        data.Friends = _friends.Select(f => new FriendSaveState
        {
            FriendCode = f.FriendCode,
            DisplayName = f.DisplayName,
            Level = f.Level,
            EarnedXp = f.EarnedXp,
            FarmValue = f.FarmValue,
            LikesCount = f.LikesCount
        }).ToList();
        data.MovedBuildingPositions = new Dictionary<string, SavedVector3>(_movedBuildingPositions);
        data.DailyQuestResetUtc = _dailyQuestResetUtc;
        data.WeeklyQuestResetUtc = _weeklyQuestResetUtc;
        foreach (var q in _dailyQuests.Concat(_weeklyQuests))
        {
            data.QuestProgress[q.Id] = q.CurrentCount;
            if (q.IsClaimed && !data.ClaimedQuestIds.Contains(q.Id))
                data.ClaimedQuestIds.Add(q.Id);
        }
        data.SandboxBillingReceipts = _sandboxBillingReceipts.ToList();
    }

    private void LoadSaveDataNewFeatures(FarmSaveData saved)
    {
        if (!string.IsNullOrWhiteSpace(saved.PlayerName)) _playerName = saved.PlayerName;
        if (!string.IsNullOrWhiteSpace(saved.FriendCode)) _friendCode = saved.FriendCode;
        if (!string.IsNullOrWhiteSpace(saved.EquippedOutfitId)) _equippedOutfitId = saved.EquippedOutfitId;
        if (!string.IsNullOrWhiteSpace(saved.EquippedHatId)) _equippedHatId = saved.EquippedHatId;
        if (!string.IsNullOrWhiteSpace(saved.EquippedShoesId)) _equippedShoesId = saved.EquippedShoesId;
        if (!string.IsNullOrWhiteSpace(saved.EquippedAccessoryId)) _equippedAccessoryId = saved.EquippedAccessoryId;
        foreach (var c in saved.OwnedCosmeticIds) _ownedCosmeticIds.Add(c);
        foreach (var a in saved.OwnedPremiumAnimalIds) _ownedPremiumAnimalIds.Add(a);
        foreach (var isl in saved.UnlockedIslandIds) _unlockedIslandIds.Add(isl);
        foreach (var rep in saved.RepairedIslandHouseIds) _repairedIslandHouseIds.Add(rep);
        if (saved.Friends is { Count: > 0 })
        {
            _friends = saved.Friends.Select(f => new FriendProfile(f.FriendCode, f.DisplayName, f.Level, f.EarnedXp, f.FarmValue, f.LikesCount)).ToList();
        }
        foreach (var kv in saved.MovedBuildingPositions)
            _movedBuildingPositions[kv.Key] = kv.Value;
        _dailyQuestResetUtc = saved.DailyQuestResetUtc == default ? DateTimeOffset.UtcNow : saved.DailyQuestResetUtc;
        _weeklyQuestResetUtc = saved.WeeklyQuestResetUtc == default ? DateTimeOffset.UtcNow : saved.WeeklyQuestResetUtc;
        foreach (var q in _dailyQuests.Concat(_weeklyQuests))
        {
            if (saved.QuestProgress.TryGetValue(q.Id, out var cnt))
                q.CurrentCount = Math.Min(q.TargetCount, cnt);
            if (saved.ClaimedQuestIds.Contains(q.Id))
                q.IsClaimed = true;
        }
        _sandboxBillingReceipts.AddRange(saved.SandboxBillingReceipts);
    }
}
