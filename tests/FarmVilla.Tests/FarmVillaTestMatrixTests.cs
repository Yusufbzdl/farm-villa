using FarmVilla.Core.Animals;
using FarmVilla.Core.Compost;
using FarmVilla.Core.Crops;
using FarmVilla.Core.Economy;
using FarmVilla.Core.Inventory;
using FarmVilla.Core.Production;
using FarmVilla.Core.Social;
using FarmVilla.Core.Water;
using FarmVilla.Data;
using FarmVilla.Data.Models;
using FarmVilla.Services;
using Xunit;

namespace FarmVilla.Tests;

public class FarmVillaTestMatrixTests
{
    [Fact]
    public void DataCatalog_LoadsAllSeedJsonFiles_WithZeroValidationIssues()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, issues) = GameDataLoader.LoadFromDirectory(dataPath);

        Assert.Empty(issues);
        Assert.True(catalog.Items.Count >= 20);
        Assert.Equal(7, catalog.Crops.Count);
        Assert.Equal(9, catalog.Regions.Count);
        Assert.Equal(3, catalog.CompostTiers.Count);
    }

    [Fact]
    public void InventoryOverflow_WhenBackpackFull_HarvestPausesAndNeverDeletesCrop()
    {
        var backpack = new Backpack(capacity: 1);
        var crop = new CropDefinition
        {
            Id = "wheat",
            DisplayName = "Buğday",
            HarvestItemId = "wheat",
            Rhythm = CropRhythm.ShortMedium,
            GrowthDurationSeconds = 10,
            WaterConsumptionPerMinute = 1,
            HarvestQuantity = 2
        };

        var plot = new CropPlot { Id = "p1" };
        plot.TryPlant(crop);
        plot.WaterManually(100);
        plot.Tick(15);

        Assert.True(plot.IsReadyToHarvest);

        var result = plot.TryHarvest(backpack);

        Assert.False(result.Success);
        Assert.Equal(0, result.HarvestedQuantity);
        Assert.True(plot.IsReadyToHarvest); // Crop is preserved!
        Assert.NotNull(plot.ActiveCrop);
    }

    [Fact]
    public void WaterConnectionAndCapacity_HandlesElevationBrokenChannelAndLowCapacity()
    {
        var network = new WaterNetwork();
        network.AddNode(new WaterNode { Id = "well", Kind = WaterNodeKind.Source, Elevation = 0 });
        network.AddNode(new WaterNode { Id = "res", Kind = WaterNodeKind.Reservoir, Elevation = 0, Capacity = 100, StoredWater = 10 }); // 10% -> low capacity
        network.AddNode(new WaterNode { Id = "high_plot", Kind = WaterNodeKind.PlotEndpoint, Elevation = 2 }); // Too high without pump
        network.AddNode(new WaterNode { Id = "low_plot", Kind = WaterNodeKind.PlotEndpoint, Elevation = 0 });

        network.Connect("well", "res");
        network.Connect("res", "high_plot");
        network.Connect("res", "low_plot");

        var lowResult = network.EvaluateTarget("low_plot");
        Assert.True(lowResult.HasWaterAccess);
        Assert.Equal(WaterIndicatorColor.Yellow, lowResult.Indicator);

        var highResult = network.EvaluateTarget("high_plot");
        Assert.False(highResult.HasWaterAccess);
        Assert.Equal(WaterIndicatorColor.Red, highResult.Indicator);

        // Add pump to reach high_plot
        network.Disconnect("res", "high_plot");
        network.AddNode(new WaterNode { Id = "pump", Kind = WaterNodeKind.Pump, Elevation = 0, PumpMaxLift = 2 });
        network.Connect("res", "pump");
        network.Connect("pump", "high_plot");

        var pumpedResult = network.EvaluateTarget("high_plot");
        Assert.True(pumpedResult.HasWaterAccess);
    }

    [Fact]
    public void CropMoisture_DisconnectedPlotCannotGainMoistureFromNetwork()
    {
        var network = new WaterNetwork();
        network.AddNode(new WaterNode { Id = "plot_node", Kind = WaterNodeKind.PlotEndpoint, Elevation = 0 });

        var plot = new CropPlot { Id = "p1", WaterNodeId = "plot_node" };
        var indicator = plot.Tick(30, network);

        Assert.Equal(0, plot.Moisture);
        Assert.Equal(WaterIndicatorColor.Red, indicator);
    }

    [Fact]
    public void CropGrowth_StopsAtTheMomentMoistureRunsOut()
    {
        var crop = new CropDefinition
        {
            Id = "wheat",
            DisplayName = "Buğday",
            HarvestItemId = "wheat",
            Rhythm = CropRhythm.ShortMedium,
            GrowthDurationSeconds = 100,
            WaterConsumptionPerMinute = 60,
            HarvestQuantity = 1
        };
        var plot = new CropPlot { Id = "drying_plot" };
        plot.TryPlant(crop);
        plot.WaterManually(5);

        plot.Tick(10);

        Assert.Equal(5, plot.GrowthElapsedSeconds);
        Assert.Equal(0, plot.Moisture);
    }

    [Fact]
    public void ProductionOutput_WhenWarehouseFull_PausesSafelyAndPreservesOutput()
    {
        var warehouse = new Warehouse(capacity: 2);
        warehouse.TryAddAll("wheat", 2);

        var building = new ProductionBuilding
        {
            Definition = new BuildingDefinition
            {
                Id = "mill",
                DisplayName = "Değirmen",
                Category = "production",
                RegionId = "degirmen_deresi",
                MaxQueueSlots = 2
            }
        };

        var recipe = new RecipeDefinition
        {
            Id = "mill_flour",
            BuildingId = "mill",
            OutputItemId = "flour",
            OutputQuantity = 1,
            DurationSeconds = 10,
            Inputs = new[] { new RecipeIngredient { ItemId = "wheat", Quantity = 2 } }
        };

        Assert.True(building.TryEnqueue(recipe, warehouse));
        // Fill warehouse to capacity before job completes
        warehouse.TryAddAll("carrot", 2);
        Assert.True(warehouse.IsFull);

        var delivered = building.Tick(15, warehouse);
        Assert.Equal(0, delivered);
        Assert.Equal(ProductionStatus.OutputWarehouseFull, building.LastStatus);
        Assert.Single(building.Queue); // Output preserved in queue

        // Free space and tick again -> output delivers cleanly
        warehouse.TryConsume("carrot", 1);
        delivered = building.Tick(0, warehouse);
        Assert.Equal(1, delivered);
        Assert.Equal(1, warehouse.GetQuantity("flour"));
    }

    [Fact]
    public void CompostBonusCap_GoldCompostNeverExceedsDefinedCap()
    {
        var gold = new CompostTierDefinition
        {
            Tier = CompostTier.Gold,
            Id = "compost_gold",
            DisplayName = "Altın Süper Kompost",
            GrowthSpeedBonusRatio = 0.90, // even if misconfigured higher
            YieldBonusRatio = 0.80,
            MaxCapRatio = 0.50,
            PurchasableWithRealMoney = false
        };

        Assert.Equal(0.50, CompostStation.GetCappedGrowthBonus(gold));
        Assert.Equal(0.50, CompostStation.GetCappedYieldBonus(gold));
    }

    [Fact]
    public void OfflineTimerAndClockTamper_RejectsRollbackAndClampsForwardJump()
    {
        var service = new OfflineReconciliationService { MaxOfflineSimulationWindow = TimeSpan.FromHours(12) };
        var lastServer = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var nowServer = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        // 1. Device clock rolled back
        var rollback = service.Reconcile(lastServer, nowServer, lastServer.AddHours(-2), 1, 1);
        Assert.True(rollback.WasClockTamperDetected);
        Assert.Equal(0, rollback.ApprovedElapsedSeconds);

        // 2. Device clock jumped 48h forward, server says 2h
        var forwardJump = service.Reconcile(lastServer, nowServer, nowServer.AddHours(48), 2, 2);
        Assert.True(forwardJump.WasClockTamperDetected);
        Assert.Equal(7200, forwardJump.ApprovedElapsedSeconds);

        // 3. Long offline (24h server) clamped to 12h
        var longOffline = service.Reconcile(lastServer, lastServer.AddHours(24), lastServer.AddHours(24), 3, 3);
        Assert.True(longOffline.WasClampedByMaxWindow);
        Assert.Equal(12 * 3600, longOffline.ApprovedElapsedSeconds);
    }

    [Fact]
    public void RewardIdempotency_SecondClaimDoesNotPayOut()
    {
        var service = new OfflineReconciliationService();
        Assert.True(service.TryClaimRewardOnce("quest_daily_01"));
        Assert.False(service.TryClaimRewardOnce("quest_daily_01"));
    }

    [Fact]
    public void LeaderboardFairness_PremiumCurrencyCannotAffectRanking()
    {
        var whale = new PlayerLeaderboardProfile
        {
            PlayerId = "p_whale",
            DisplayName = "Whale",
            EarnedXp = 100,
            FarmValue = 500,
            LeaguePoints = 50,
            PremiumCurrencySpent = 999999,
            DiamondsBalance = 999999
        };
        var grinder = new PlayerLeaderboardProfile
        {
            PlayerId = "p_grinder",
            DisplayName = "Grinder",
            EarnedXp = 1500,
            FarmValue = 3000,
            LeaguePoints = 400,
            PremiumCurrencySpent = 0,
            DiamondsBalance = 10
        };

        var ranked = LeaderboardService.RankByEarnedXp(new[] { whale, grinder });
        Assert.Equal("p_grinder", ranked[0].PlayerId);
    }

    [Fact]
    public void StoreFairness_PayToWinAdvantagesAreRejected()
    {
        var p2wYield = new StoreItemDefinition("boost", "Permanent +25%", StoreItemKind.CosmeticSkin, 100, PermanentYieldMultiplier: 0.25);
        var p2wAuto = new StoreItemDefinition("auto", "Best Auto", StoreItemKind.BoundedConvenience, 200, UnlocksBestAutomation: true);
        var cosmetic = new StoreItemDefinition("roof", "Terracotta Çatı", StoreItemKind.CosmeticSkin, 50);

        Assert.False(StoreFairnessValidator.IsAllowed(p2wYield));
        Assert.False(StoreFairnessValidator.IsAllowed(p2wAuto));
        Assert.True(StoreFairnessValidator.IsAllowed(cosmetic));
    }

    [Fact]
    public void AnimalCare_NeglectSlowsProductionWithoutDeletingAnimal()
    {
        var def = new AnimalDefinition
        {
            Id = "cow",
            DisplayName = "İnek",
            OutputItemId = "milk",
            FeedItemId = "corn",
            FeedQuantity = 1,
            ProductionIntervalSeconds = 60,
            OutputQuantity = 1,
            WasteOutputQuantity = 1
        };
        var pen = new AnimalPen { Id = "pen1", Definition = def };
        pen.Tick(3000); // heavy neglect

        Assert.Equal(AnimalHealthState.SlowedNoLoss, pen.State);
        Assert.NotNull(pen.Definition); // Animal is never lost
    }

    [Fact]
    public void MarketOrder_TryFulfill_ConsumesFromWarehouseAndAwardsGoldAndXpOnce()
    {
        var warehouse = new Warehouse(capacity: 50);
        warehouse.TryAddAll("carrot", 2);
        warehouse.TryAddAll("wheat", 2);
        var prog = new PlayerProgression(startingGold: 100);
        var levels = new[] { new LevelDefinition { Level = 1, RequiredTotalXp = 0 }, new LevelDefinition { Level = 2, RequiredTotalXp = 10 } };
        var order = OrderService.CreateStarterOrders()[0];

        Assert.True(OrderService.TryFulfill(order, warehouse, prog, levels));
        Assert.Equal(165, prog.Gold);
        Assert.Equal(2, prog.Level);
        Assert.Equal(0, warehouse.GetQuantity("carrot"));

        // Second fulfillment is blocked
        Assert.False(OrderService.TryFulfill(order, warehouse, prog, levels));
    }

    [Fact]
    public void WaterValveToggle_ClosingValveBlocksDownstreamAndReopeningRestores()
    {
        var network = new WaterNetwork();
        network.AddNode(new WaterNode { Id = "well", Kind = WaterNodeKind.Source, Elevation = 0 });
        network.AddNode(new WaterNode { Id = "valve", Kind = WaterNodeKind.Valve, Elevation = 0, IsValveOpen = true });
        network.AddNode(new WaterNode { Id = "plot", Kind = WaterNodeKind.PlotEndpoint, Elevation = 0 });
        network.Connect("well", "valve");
        network.Connect("valve", "plot");

        Assert.True(network.EvaluateTarget("plot").HasWaterAccess);

        network.Nodes["valve"].IsValveOpen = false;
        var closed = network.EvaluateTarget("plot");
        Assert.False(closed.HasWaterAccess);
        Assert.Equal(WaterIndicatorColor.Red, closed.Indicator);

        network.Nodes["valve"].IsValveOpen = true;
        Assert.True(network.EvaluateTarget("plot").HasWaterAccess);
    }

    [Fact]
    public void LocalSaveService_RoundtripsSaveDataCleanly()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"farmvilla_test_{Guid.NewGuid():N}.json");
        try
        {
            var data = new FarmSaveData
            {
                Gold = 420,
                EarnedXp = 95,
                SaveVersion = 7,
                MainValveOpen = false
            };
            data.WarehouseItems["bread"] = 3;

            LocalSaveService.Save(tempFile, data);
            var loaded = LocalSaveService.Load(tempFile);

            Assert.NotNull(loaded);
            Assert.Equal(420, loaded!.Gold);
            Assert.Equal(95, loaded.EarnedXp);
            Assert.Equal(7, loaded.SaveVersion);
            Assert.False(loaded.MainValveOpen);
            Assert.Equal(3, loaded.WarehouseItems["bread"]);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void EnrichedCompostAndRestore_WorkWithoutDataLoss()
    {
        var warehouse = new Warehouse(20);
        warehouse.TryAddAll("compost_standard", 1);
        warehouse.TryAddAll("wheat", 1);
        var station = new CompostStation();

        Assert.True(station.TryCraftEnrichedCompost(warehouse));
        Assert.Equal(1, warehouse.GetQuantity("compost_enriched"));

        var plot = new CropPlot { Id = "p_restore" };
        var crop = new CropDefinition { Id = "wheat", DisplayName = "Buğday", HarvestItemId = "wheat", Rhythm = CropRhythm.ShortMedium, GrowthDurationSeconds = 40, WaterConsumptionPerMinute = 1 };
        plot.TryPlant(crop);
        plot.RestoreProgress(80, 25, null);

        Assert.Equal(80, plot.Moisture);
        Assert.Equal(25, plot.GrowthElapsedSeconds);
    }

    [Fact]
    public void RegionService_EnforcesLevelAndGoldBeforeUnlocking()
    {
        var region = new RegionDefinition
        {
            Id = "gunes_teraslari",
            DisplayName = "Güneş Terasları",
            Role = "Tarım",
            Landmark = "Teraslar",
            UnlockLevel = 4,
            UnlockCostGold = 120
        };
        var prog = new PlayerProgression(startingGold: 200);
        var unlocked = new HashSet<string> { "eski_kaynak" };

        // Level 1 -> blocked
        Assert.False(RegionService.TryUnlock(region, prog, unlocked, out _));

        // Reach Level 4 -> unlocks and deducts 120 gold
        var levels = new[] { new LevelDefinition { Level = 4, RequiredTotalXp = 100 } };
        prog.AddEarnedXp(100, levels);

        Assert.True(RegionService.TryUnlock(region, prog, unlocked, out _));
        Assert.Contains("gunes_teraslari", unlocked);
        Assert.Equal(80, prog.Gold);
    }

    [Fact]
    public void DynamicOrderAndGoldCompost_AndSeasonBonus_WorkCorrectly()
    {
        var dynOrder = OrderService.CreateDynamicOrder(4, playerLevel: 10);
        Assert.NotEmpty(dynOrder.Requirements);
        Assert.True(dynOrder.RewardGold > 0);

        var wh = new Warehouse(20);
        wh.TryAddAll("compost_enriched", 1);
        wh.TryAddAll("honey", 1);
        var station = new CompostStation();
        Assert.True(station.TryCraftGoldCompost(wh));
        Assert.Equal(1, wh.GetQuantity("compost_gold"));

        var crop = new CropDefinition
        {
            Id = "strawberry",
            DisplayName = "Çilek",
            HarvestItemId = "strawberry",
            Rhythm = CropRhythm.ShortMedium,
            GrowthDurationSeconds = 50,
            WaterConsumptionPerMinute = 1,
            PreferredSeasons = new[] { "Spring" }
        };
        var pSpring = new CropPlot { Id = "p_sp" };
        var pWinter = new CropPlot { Id = "p_wi" };
        pSpring.TryPlant(crop);
        pWinter.TryPlant(crop);
        pSpring.WaterManually(100);
        pWinter.WaterManually(100);

        pSpring.Tick(20, currentSeason: "Spring");
        pWinter.Tick(20, currentSeason: "Autumn");

        Assert.True(pSpring.GrowthElapsedSeconds > pWinter.GrowthElapsedSeconds);
    }

    [Fact]
    public void QuestService_TracksProgressAndClaimsRewardIdempotently()
    {
        var quests = QuestService.CreateStarterQuests();
        var prog = new PlayerProgression(100);
        var levels = new[] { new LevelDefinition { Level = 1, RequiredTotalXp = 0 }, new LevelDefinition { Level = 2, RequiredTotalXp = 15 } };
        var offline = new OfflineReconciliationService();

        QuestService.RecordProgress(quests, "q_harvest_3", 2);
        Assert.False(quests[0].IsReadyToClaim);

        QuestService.RecordProgress(quests, "q_harvest_3", 1);
        Assert.True(quests[0].IsReadyToClaim);

        Assert.True(QuestService.TryClaimReward(quests[0], prog, levels, offline.TryClaimRewardOnce));
        Assert.Equal(145, prog.Gold);
        Assert.Equal(2, prog.Level);

        // Second claim blocked
        Assert.False(QuestService.TryClaimReward(quests[0], prog, levels, offline.TryClaimRewardOnce));
        Assert.Equal(145, prog.Gold);
    }

    [Fact]
    public void FestivalProgress_AwardsEarnedDiamondsAndGoldCompostIdempotently()
    {
        var fest = new FestivalProgress();
        var prog = new PlayerProgression(100, 0);
        var wh = new Warehouse(20);
        var offline = new OfflineReconciliationService();

        fest.AddPoints(150);
        Assert.True(fest.TryClaimTier(3, prog, wh, offline.TryClaimRewardOnce));
        Assert.Equal(320, prog.Gold);
        Assert.Equal(6, prog.Diamonds);
        Assert.Equal(1, wh.GetQuantity("compost_gold"));

        // Duplicate claim blocked
        Assert.False(fest.TryClaimTier(3, prog, wh, offline.TryClaimRewardOnce));
        Assert.Equal(6, prog.Diamonds);

        // Restore roundtrip preserves claimed tiers
        var restored = new FestivalProgress();
        restored.Restore(150, fest.ClaimedTiers);
        Assert.False(restored.CanClaimTier(3));
        Assert.True(restored.CanClaimTier(1));
    }

    [Fact]
    public void ProductionBuilding_UpgradeIncreasesQueueSlotsAndSpeed()
    {
        var def = new BuildingDefinition
        {
            Id = "mill",
            DisplayName = "Değirmen",
            Category = "production",
            RegionId = "degirmen_deresi",
            MaxQueueSlots = 1,
            MaxLevel = 3
        };
        var building = new ProductionBuilding { Definition = def };
        var prog = new PlayerProgression(startingGold: 300);
        var wh = new Warehouse(50);
        wh.TryAddAll("wheat", 10);
        var recipe = new RecipeDefinition
        {
            Id = "mill_flour",
            BuildingId = "mill",
            OutputItemId = "flour",
            OutputQuantity = 1,
            DurationSeconds = 20,
            Inputs = new[] { new RecipeIngredient { ItemId = "wheat", Quantity = 2 } }
        };

        Assert.True(building.TryEnqueue(recipe, wh));
        Assert.False(building.TryEnqueue(recipe, wh)); // Queue full at Lv.1 (1 slot)

        Assert.True(building.TryUpgrade(prog));
        Assert.Equal(2, building.Level);
        Assert.Equal(2, building.EffectiveMaxQueueSlots);
        Assert.True(building.TryEnqueue(recipe, wh)); // 2nd slot now allowed!

        building.Tick(16, wh); // 16s * 1.25x = 20s -> completes 1st job!
        Assert.Equal(1, wh.GetQuantity("flour"));
    }

    [Fact]
    public void BatchHarvest_StopsSafelyWhenBackpackReachesCapacity()
    {
        var backpack = new Backpack(capacity: 2);
        var crop = new CropDefinition
        {
            Id = "carrot",
            DisplayName = "Havuç",
            HarvestItemId = "carrot",
            Rhythm = CropRhythm.Short,
            GrowthDurationSeconds = 5,
            WaterConsumptionPerMinute = 1,
            HarvestQuantity = 2
        };

        var p1 = new CropPlot { Id = "p1" };
        var p2 = new CropPlot { Id = "p2" };
        p1.TryPlant(crop); p1.WaterManually(100); p1.Tick(10);
        p2.TryPlant(crop); p2.WaterManually(100); p2.Tick(10);

        Assert.True(p1.TryHarvest(backpack).Success);
        var second = p2.TryHarvest(backpack);
        Assert.False(second.Success);
        Assert.True(p2.IsReadyToHarvest); // Never lost
        Assert.Equal(2, backpack.UsedSpace);
    }

    [Fact]
    public void MarketPriceAndFarmValue_StayWithinControlledBounds()
    {
        var item = new ItemDefinition { Id = "bread", DisplayName = "Köy Ekmeği", Category = ItemCategory.ProcessedFood, BaseSellGold = 36 };
        for (var tick = 0; tick < 10; tick++)
        {
            var mult = MarketPriceService.GetDemandMultiplier(item.Id, "Spring", tick);
            Assert.InRange(mult, 0.85, 1.30);
            Assert.True(MarketPriceService.GetAdjustedSellPrice(item, "Spring", tick) >= 30);
        }

        var fv = LeaderboardService.CalculateFarmValue(100, 2, 3, 5, 4, true);
        Assert.Equal(100 + 240 + 450 + 400 + 140 + 100, fv);
    }

    [Fact]
    public void MarketDemand_IsStableAcrossCallsAndCaseInsensitive()
    {
        var lowerCase = MarketPriceService.GetDemandMultiplier("wheat", "spring", 7);
        var separatelyAllocated = MarketPriceService.GetDemandMultiplier(new string("WHEAT"), new string("SPRING"), 7);

        Assert.Equal(lowerCase, separatelyAllocated);
        Assert.InRange(lowerCase, 0.85, 1.30);
    }

    [Fact]
    public void Reservoir_DrainingAndRefilling_UpdatesWaterIndicatorCorrectly()
    {
        var net = new WaterNetwork();
        net.AddNode(new WaterNode { Id = "res", Kind = WaterNodeKind.Reservoir, Elevation = 0, Capacity = 100, StoredWater = 80 });
        net.AddNode(new WaterNode { Id = "plot", Kind = WaterNodeKind.PlotEndpoint, Elevation = 0 });
        net.Connect("res", "plot");

        Assert.Equal(WaterIndicatorColor.Blue, net.EvaluateTarget("plot").Indicator);

        net.Nodes["res"].StoredWater = 15; // <25% -> Yellow
        Assert.Equal(WaterIndicatorColor.Yellow, net.EvaluateTarget("plot").Indicator);

        net.Nodes["res"].StoredWater = 0;  // Empty -> Red
        Assert.Equal(WaterIndicatorColor.Red, net.EvaluateTarget("plot").Indicator);
    }

    [Fact]
    public void SaveMigrationAndAnimalCycle_WorkEndToEnd()
    {
        var legacy = new FarmSaveData { SchemaVersion = 1, ReservoirStoredWater = 0, LastDeviceId = "" };
        var migrated = LocalSaveService.MigrateIfNeeded(legacy);
        Assert.Equal(6, migrated.SchemaVersion);
        Assert.Equal(200, migrated.ReservoirStoredWater);
        Assert.False(string.IsNullOrWhiteSpace(migrated.LastDeviceId));

        var cowDef = new AnimalDefinition
        {
            Id = "cow",
            DisplayName = "İnek",
            OutputItemId = "milk",
            FeedItemId = "corn",
            FeedQuantity = 2,
            ProductionIntervalSeconds = 30,
            OutputQuantity = 2,
            WasteOutputQuantity = 2
        };
        var pen = new AnimalPen { Id = "pen_cow", Definition = cowDef };
        var wh = new Warehouse(20);
        wh.TryAddAll("corn", 2);
        Assert.True(pen.TryFeed(wh));
        pen.Tick(35);

        var bp = new Backpack(10);
        Assert.True(pen.TryCollect(bp, out _));
        Assert.Equal(2, bp.GetQuantity("milk"));
        Assert.Equal(2, bp.GetQuantity("animal_waste"));
    }

    [Fact]
    public void QuestService_IncludesAllSixStarterAndMidgameQuests()
    {
        var quests = QuestService.CreateStarterQuests();
        Assert.Equal(6, quests.Count);
        QuestService.RecordProgress(quests, "q_animals_3", 3);
        Assert.True(quests.First(q => q.Id == "q_animals_3").IsReadyToClaim);
    }

    [Fact]
    public void LocalSaveService_CreatesBackupOnOverwrite()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"farmvilla_bak_{Guid.NewGuid():N}.json");
        var bakFile = tempFile + ".bak";
        try
        {
            LocalSaveService.Save(tempFile, new FarmSaveData { Gold = 100 });
            LocalSaveService.Save(tempFile, new FarmSaveData { Gold = 250 });

            Assert.True(File.Exists(bakFile));
            var bakData = LocalSaveService.Load(bakFile);
            var latestData = LocalSaveService.Load(tempFile);
            Assert.Equal(100, bakData!.Gold);
            Assert.Equal(250, latestData!.Gold);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
            if (File.Exists(bakFile)) File.Delete(bakFile);
        }
    }

    [Fact]
    public void LocalSaveService_RecoversFromBackupWhenPrimaryCorrupted()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"farmvilla_corrupt_{Guid.NewGuid():N}.json");
        var bakFile = tempFile + ".bak";
        try
        {
            LocalSaveService.Save(tempFile, new FarmSaveData { Gold = 333 });
            LocalSaveService.Save(tempFile, new FarmSaveData { Gold = 555 });
            File.WriteAllText(tempFile, "{ corrupted json !!!");

            var recovered = LocalSaveService.Load(tempFile);
            Assert.NotNull(recovered);
            Assert.Equal(333, recovered!.Gold);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
            if (File.Exists(bakFile)) File.Delete(bakFile);
        }
    }

    [Fact]
    public void FarmVisitSnapshot_DefaultsAndRepresentsReadOnlySocialView()
    {
        var visit = new FarmVisitSnapshot("n1", "Elif Vadisi", 12, 1650, 14, IsReadOnly: true);
        Assert.True(visit.IsReadOnly);
        Assert.Equal("Elif Vadisi", visit.OwnerName);
    }

    [Fact]
    public void FullGameplayLoop_EndToEndProgression_WorksWithoutLoss()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, issues) = GameDataLoader.LoadFromDirectory(dataPath);
        Assert.Empty(issues);

        var bp = new Backpack(20);
        var wh = new Warehouse(100);
        var prog = new PlayerProgression(150);
        var fest = new FestivalProgress();
        var plot = new CropPlot { Id = "p_e2e" };

        var wheat = catalog.Crops["wheat"];
        Assert.True(prog.TrySpendGold(wheat.SeedCostGold));
        Assert.True(plot.TryPlant(wheat));
        plot.WaterManually(100);
        plot.Tick(wheat.GrowthDurationSeconds + 1);
        Assert.True(plot.TryHarvest(bp).Success);

        Assert.Equal(2, InventoryTransferService.TransferAllToWarehouse(bp, wh));

        var mill = new ProductionBuilding { Definition = catalog.Buildings["mill"] };
        Assert.True(mill.TryEnqueue(catalog.Recipes["mill_flour"], wh));
        Assert.Equal(1, mill.Tick(catalog.Recipes["mill_flour"].DurationSeconds + 1, wh));
        Assert.Equal(1, wh.GetQuantity("flour"));

        fest.AddPoints(30);
        var offline = new OfflineReconciliationService();
        Assert.True(fest.TryClaimTier(1, prog, wh, offline.TryClaimRewardOnce));
        Assert.True(prog.Diamonds >= 2);
    }

    [Fact]
    public void FullWaterPipeline_SourceReservoirValvePumpElevation_WorksEndToEnd()
    {
        var net = new WaterNetwork();
        net.AddNode(new WaterNode { Id = "well", Kind = WaterNodeKind.Source, Elevation = 0 });
        net.AddNode(new WaterNode { Id = "res", Kind = WaterNodeKind.Reservoir, Elevation = 0, Capacity = 200, StoredWater = 150 });
        net.AddNode(new WaterNode { Id = "valve", Kind = WaterNodeKind.Valve, Elevation = 0, IsValveOpen = true });
        net.AddNode(new WaterNode { Id = "pump", Kind = WaterNodeKind.Pump, Elevation = 0, PumpMaxLift = 2 });
        net.AddNode(new WaterNode { Id = "upper_plot", Kind = WaterNodeKind.PlotEndpoint, Elevation = 1 });

        net.Connect("well", "res");
        net.Connect("res", "valve");
        net.Connect("valve", "pump");
        net.Connect("pump", "upper_plot");

        Assert.Equal(WaterIndicatorColor.Blue, net.EvaluateTarget("upper_plot").Indicator);

        net.Nodes["valve"].IsValveOpen = false;
        Assert.Equal(WaterIndicatorColor.Red, net.EvaluateTarget("upper_plot").Indicator);
    }

    [Fact]
    public void WaterNetwork_StepReservoirBalance_KeepsHealthyReserveUnderStarterLoad()
    {
        var net = new WaterNetwork();
        net.AddNode(new WaterNode { Id = "ana_reservoir", Kind = WaterNodeKind.Reservoir, Capacity = 200, StoredWater = 60 });

        // 4 starter plots connected with starter well inflow (0.75/s vs 0.32/s demand) should recover over 600s
        var remaining = net.StepReservoirBalance("ana_reservoir", activeConnectedPlots: 4, sourceInflowPerSecond: 0.75, deltaSeconds: 600);
        Assert.Equal(200, remaining);

        // Overloaded 16 plots without pump/creek upgrades gently draws down reservoir
        var drawn = net.StepReservoirBalance("ana_reservoir", activeConnectedPlots: 16, sourceInflowPerSecond: 0.75, deltaSeconds: 100);
        Assert.True(drawn < 200 && drawn > 0);
    }

    [Fact]
    public void DataCatalog_CropAndRegionUnlockLevels_MatchLevelsJsonExactly()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, issues) = GameDataLoader.LoadFromDirectory(dataPath);
        Assert.Empty(issues);

        var levelMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var lv in catalog.Levels)
        {
            foreach (var uid in lv.UnlockedIds)
                levelMap[uid] = lv.Level;
        }

        foreach (var crop in catalog.Crops.Values)
            Assert.Equal(crop.UnlockLevel, levelMap[crop.Id]);

        foreach (var region in catalog.Regions.Values)
            Assert.Equal(region.UnlockLevel, levelMap[region.Id]);
    }

    [Fact]
    public void ProductionQueue_AndCompostTimer_PersistAndRestoreCleanly()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, _) = GameDataLoader.LoadFromDirectory(dataPath);

        var wh = new Warehouse(10);
        wh.TryAddAll("wheat", 2);
        var mill = new ProductionBuilding { Definition = catalog.Buildings["mill"] };
        var flourRecipe = catalog.Recipes["mill_flour"];

        Assert.True(mill.TryEnqueue(flourRecipe, wh));
        mill.Tick(12.5, wh);
        Assert.Single(mill.Queue);
        Assert.Equal(12.5, mill.Queue[0].ElapsedSeconds, 2);

        // Simulate save + restart
        var restoredMill = new ProductionBuilding { Definition = catalog.Buildings["mill"] };
        restoredMill.RestoreQueueJob(flourRecipe, mill.Queue[0].ElapsedSeconds);
        Assert.Single(restoredMill.Queue);
        Assert.Equal(1, restoredMill.Tick(flourRecipe.DurationSeconds, wh));
        Assert.Equal(1, wh.GetQuantity("flour"));

        // Compost partial timer persistence
        var comp = new CompostStation();
        comp.RestoreState(activeBatches: 1, readyStandard: 0, batchElapsedSeconds: 20);
        comp.Tick(11);
        Assert.Equal(0, comp.ActiveBatches);
        Assert.Equal(1, comp.ReadyStandardCompost);
    }

    [Fact]
    public void LocalSaveService_ProtectsBackupFromCorruptPrimary_AndMigratesV3ToV5()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"farmvilla_save_v5_{Guid.NewGuid():N}.json");
        var bakFile = tempFile + ".bak";
        try
        {
            LocalSaveService.Save(tempFile, new FarmSaveData { Gold = 777, SchemaVersion = 3, ReservoirStoredWater = 0 });
            // Simulate corruption on primary before a subsequent save
            File.WriteAllText(tempFile, "{ CORRUPTED");
            var recoveredFromCorrupt = LocalSaveService.Load(tempFile);
            Assert.Null(recoveredFromCorrupt); // No .bak yet on first save

            LocalSaveService.Save(tempFile, new FarmSaveData { Gold = 888, SchemaVersion = 5 });
            File.WriteAllText(tempFile, "{ CORRUPTED_PRIMARY");
            // Save with healthy object must NOT copy corrupt primary over valid .bak
            LocalSaveService.Save(tempFile, new FarmSaveData { Gold = 999, SchemaVersion = 5 });
            Assert.True(File.Exists(tempFile));
            var loaded = LocalSaveService.Load(tempFile);
            Assert.Equal(999, loaded!.Gold);

            var v3 = LocalSaveService.MigrateIfNeeded(new FarmSaveData { SchemaVersion = 3, ReservoirStoredWater = 0 });
            Assert.Equal(6, v3.SchemaVersion);
            Assert.Equal(200, v3.ReservoirStoredWater);
            Assert.NotNull(v3.ProductionJobs);
            Assert.NotNull(v3.ActiveOrders);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
            if (File.Exists(bakFile)) File.Delete(bakFile);
        }
    }

    [Fact]
    public void EndToEndChain_CropHarvestWarehouseProductionOrderGoldRegionUnlock_WorksSeamlessly()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, _) = GameDataLoader.LoadFromDirectory(dataPath);

        var bp = new Backpack(20);
        var wh = new Warehouse(100);
        var prog = new PlayerProgression(startingGold: 100);
        var plot = new CropPlot { Id = "p_chain" };

        // 1. Crop -> Harvest
        var wheat = catalog.Crops["wheat"];
        for (var i = 0; i < 3; i++)
        {
            Assert.True(plot.TryPlant(wheat));
            plot.WaterManually(100);
            plot.Tick(wheat.GrowthDurationSeconds + 1);
            Assert.True(plot.TryHarvest(bp).Success);
        }

        // 2. Backpack -> Warehouse
        Assert.Equal(6, InventoryTransferService.TransferAllToWarehouse(bp, wh));

        // 3. Warehouse -> Mill (Flour) -> Bakery (Bread)
        var mill = new ProductionBuilding { Definition = catalog.Buildings["mill"] };
        var bakery = new ProductionBuilding { Definition = catalog.Buildings["bakery"] };
        Assert.True(mill.TryEnqueue(catalog.Recipes["mill_flour"], wh));
        Assert.True(mill.TryEnqueue(catalog.Recipes["mill_flour"], wh));
        mill.Tick(100, wh);
        Assert.Equal(2, wh.GetQuantity("flour"));

        Assert.True(bakery.TryEnqueue(catalog.Recipes["bake_bread"], wh));
        bakery.Tick(100, wh);
        Assert.Equal(1, wh.GetQuantity("bread"));

        // 4. Order Fulfillment -> Gold + XP -> Unlock Region
        var order = new MarketOrder
        {
            OrderId = "ord_chain",
            Title = "Ekmek Siparişi",
            Requirements = new[] { new OrderRequirement("bread", 1), new OrderRequirement("wheat", 2) },
            RewardGold = 80,
            RewardXp = 140
        };
        Assert.True(OrderService.TryFulfill(order, wh, prog, catalog.Levels));
        Assert.Equal(180, prog.Gold);
        Assert.True(prog.Level >= 4);

        Assert.True(RegionService.TryUnlock(catalog.Regions["gunes_teraslari"], prog, new HashSet<string> { "eski_kaynak" }, out _));
        Assert.Equal(70, prog.Gold);
    }

    [Fact]
    public void AnimalPen_NeglectSlowsProduction_ThenRecoveryResumesWithoutEntityLoss()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, _) = GameDataLoader.LoadFromDirectory(dataPath);

        var wh = new Warehouse(20);
        wh.TryAddAll("wheat", 2);
        var pen = new AnimalPen { Id = "pen_chicken", Definition = catalog.Animals["chicken"] };

        // Neglect completely (drop hunger & cleanliness to 0)
        pen.RestoreState(0, 0, 0, 0, 0);
        Assert.Equal(AnimalHealthState.SlowedNoLoss, pen.State);
        pen.Tick(60);
        Assert.Equal(0, pen.PendingOutput); // Paused safely, no animal death/deletion

        // Care & Feed -> Resumes full production
        pen.Clean();
        Assert.True(pen.TryFeed(wh));
        Assert.Equal(AnimalHealthState.Happy, pen.State);
        pen.Tick(pen.Definition.ProductionIntervalSeconds + 1);
        Assert.True(pen.PendingOutput > 0);
    }

    [Fact]
    public void LocalizationService_AllKeysHaveValidTurkishAndEnglishTranslations()
    {
        Assert.NotEmpty(FarmVilla.Core.Localization.LocalizationService.AllKeys);
        foreach (var key in FarmVilla.Core.Localization.LocalizationService.AllKeys)
        {
            var tr = FarmVilla.Core.Localization.LocalizationService.Get(key, FarmVilla.Core.Localization.GameLanguage.Turkish);
            var en = FarmVilla.Core.Localization.LocalizationService.Get(key, FarmVilla.Core.Localization.GameLanguage.English);
            Assert.False(string.IsNullOrWhiteSpace(tr));
            Assert.False(string.IsNullOrWhiteSpace(en));
            Assert.NotEqual(key, tr);
            Assert.NotEqual(key, en);
        }
        Assert.Equal("unknown.key", FarmVilla.Core.Localization.LocalizationService.Get("unknown.key", FarmVilla.Core.Localization.GameLanguage.English));
    }

    [Fact]
    public void ProductionBuilding_CarryoverTimeAndWarehouseFullPause_PreserveQueuedItems()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, _) = GameDataLoader.LoadFromDirectory(dataPath);

        var wh = new Warehouse(4);
        wh.TryAddAll("wheat", 4); // Full at 4/4! Consuming 2 frees 2 slots; 1st flour leaves 3/4, 2nd flour leaves 2/4
        var mill = new ProductionBuilding { Definition = catalog.Buildings["mill"] };
        var flour = catalog.Recipes["mill_flour"];

        Assert.True(mill.TryEnqueue(flour, wh));
        Assert.True(mill.TryEnqueue(flour, wh)); // 2 wheat consumed -> 0/4 used!
        // Fill remaining 4 slots artificially so output pauses
        wh.TryAddAll("carrot", 4);

        Assert.Equal(0, mill.Tick(100, wh));
        Assert.Equal(ProductionStatus.OutputWarehouseFull, mill.LastStatus);
        Assert.Equal(2, mill.Queue.Count); // Both items safely preserved in queue!

        // Free space -> delivers paused Slot 1 immediately, then Slot 2 completes after its duration
        Assert.True(wh.TryConsume("carrot", 2));
        Assert.Equal(1, mill.Tick(1, wh));
        Assert.Equal(1, mill.Tick(flour.DurationSeconds, wh));
        Assert.Equal(2, wh.GetQuantity("flour"));
    }

    [Fact]
    public void OrderService_DynamicOrders_DoNotRequireLockedEggsBelowLevel3()
    {
        for (var seq = 0; seq < 12; seq++)
        {
            var lv1Order = OrderService.CreateDynamicOrder(seq, playerLevel: 1);
            Assert.DoesNotContain(lv1Order.Requirements, r => r.ItemId == "egg");
        }

        var lv3Orders = Enumerable.Range(0, 12)
            .Select(seq => OrderService.CreateDynamicOrder(seq, playerLevel: 3))
            .ToList();
        Assert.Contains(lv3Orders, o => o.Requirements.Any(r => r.ItemId == "egg"));
    }

    [Fact]
    public void LevelsAndAnimals_ContinuousLevels1To20AndValidAnimalUnlocks()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, errors) = GameDataLoader.LoadFromDirectory(dataPath);
        Assert.Empty(errors);

        var sortedLevels = catalog.Levels.OrderBy(l => l.Level).ToList();
        Assert.Equal(20, sortedLevels.Count);
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(i + 1, sortedLevels[i].Level);
            if (i > 0) Assert.True(sortedLevels[i].RequiredTotalXp > sortedLevels[i - 1].RequiredTotalXp);
        }

        Assert.Equal(2, catalog.Animals["chicken"].UnlockLevel);
        Assert.Equal(4, catalog.Animals["cow"].UnlockLevel);
        Assert.Equal(6, catalog.Animals["sheep"].UnlockLevel);
        Assert.Equal(8, catalog.Animals["pig"].UnlockLevel);
        Assert.Equal(10, catalog.Animals["bee"].UnlockLevel);
    }

    [Fact]
    public void AnimalPen_TryBuyExtraAnimal_ScalesOutputAndPersistsInSaveService()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, _) = GameDataLoader.LoadFromDirectory(dataPath);

        var prog = new PlayerProgression(startingGold: 300);
        var wh = new Warehouse(40);
        var bp = new Backpack(20);
        wh.TryAddAll("wheat", 20);

        var pen = new AnimalPen { Id = "pen_chicken", Definition = catalog.Animals["chicken"] };
        Assert.Equal(1, pen.AnimalCount);
        Assert.True(pen.TryBuyExtraAnimal(prog));
        Assert.Equal(2, pen.AnimalCount);
        Assert.True(pen.TryBuyExtraAnimal(prog));
        Assert.Equal(3, pen.AnimalCount);
        Assert.Equal(3, pen.RequiredFeedCount);

        Assert.True(pen.TryFeed(wh));
        pen.Tick(pen.Definition.ProductionIntervalSeconds + 1);
        var expectedOutput = pen.Definition.OutputQuantity * 3;
        Assert.Equal(expectedOutput, pen.PendingOutput);
        Assert.True(pen.TryCollect(bp, out _));
        Assert.Equal(expectedOutput, bp.GetQuantity(pen.Definition.OutputItemId));

        var tempFile = Path.Combine(Path.GetTempPath(), $"farmvilla_herd_{Guid.NewGuid():N}.json");
        try
        {
            LocalSaveService.Save(tempFile, new FarmSaveData
            {
                Animals = new List<AnimalSaveState>
                {
                    new() { AnimalId = "chicken", Hunger = 90, Cleanliness = 85, ProgressSeconds = 10, PendingOutput = 2, PendingWaste = 1, AnimalCount = pen.AnimalCount }
                }
            });
            var loaded = LocalSaveService.Load(tempFile);
            Assert.NotNull(loaded);
            Assert.Equal(3, loaded!.Animals[0].AnimalCount);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
            if (File.Exists(tempFile + ".bak")) File.Delete(tempFile + ".bak");
        }
    }

    [Fact]
    public void Recipes_AllProcessingChainsStrictlyIncreaseMarketValueAndAwardXp()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, _) = GameDataLoader.LoadFromDirectory(dataPath);

        foreach (var rec in catalog.Recipes.Values)
        {
            var inputGold = rec.Inputs.Sum(inp => catalog.Items[inp.ItemId].BaseSellGold * inp.Quantity);
            var outputGold = catalog.Items[rec.OutputItemId].BaseSellGold * rec.OutputQuantity;
            Assert.True(outputGold > inputGold, $"Recipe {rec.Id} output ({outputGold}A) must exceed inputs ({inputGold}A).");
            Assert.True(rec.XpReward > 0, $"Recipe {rec.Id} must award positive XP.");
        }

        // Verify ProductionBuilding exposes LastCompletedXp on completion
        var wh = new Warehouse(20);
        wh.TryAddAll("wheat", 2);
        var mill = new ProductionBuilding { Definition = catalog.Buildings["mill"] };
        var flourRec = catalog.Recipes["mill_flour"];
        Assert.True(mill.TryEnqueue(flourRec, wh));
        Assert.Equal(1, mill.Tick(flourRec.DurationSeconds + 1, wh));
        Assert.Equal(flourRec.XpReward, mill.LastCompletedXp);
    }

    [Fact]
    public void OrchardAndPierRecipes_ApplePieCornmealAppleJam_WorkEndToEnd()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var (catalog, errors) = GameDataLoader.LoadFromDirectory(dataPath);
        Assert.Empty(errors);

        Assert.True(catalog.Items.ContainsKey("apple"));
        Assert.True(catalog.Items.ContainsKey("trout"));
        Assert.True(catalog.Recipes.ContainsKey("mill_cornmeal"));
        Assert.True(catalog.Recipes.ContainsKey("make_apple_jam"));
        Assert.True(catalog.Recipes.ContainsKey("bake_apple_pie"));

        var wh = new Warehouse(40);
        wh.TryAddAll("corn", 2);
        wh.TryAddAll("flour", 1);
        wh.TryAddAll("apple", 4);
        wh.TryAddAll("egg", 1);

        var mill = new ProductionBuilding { Definition = catalog.Buildings["mill"] };
        var jamKitchen = new ProductionBuilding { Definition = catalog.Buildings["jam_kitchen"] };
        var bakery = new ProductionBuilding { Definition = catalog.Buildings["bakery"] };

        Assert.True(mill.TryEnqueue(catalog.Recipes["mill_cornmeal"], wh));
        Assert.True(jamKitchen.TryEnqueue(catalog.Recipes["make_apple_jam"], wh));
        Assert.True(bakery.TryEnqueue(catalog.Recipes["bake_apple_pie"], wh));

        Assert.Equal(1, mill.Tick(60, wh));
        Assert.Equal(1, jamKitchen.Tick(60, wh));
        Assert.Equal(1, bakery.Tick(80, wh));

        Assert.Equal(1, wh.GetQuantity("cornmeal"));
        Assert.Equal(1, wh.GetQuantity("apple_jam"));
        Assert.Equal(1, wh.GetQuantity("apple_pie"));
        Assert.Equal(catalog.Recipes["bake_apple_pie"].XpReward, bakery.LastCompletedXp);
    }

    [Fact]
    public void AnimalPen_SupportsExpandedMaxCountOfEight()
    {
        var def = new AnimalDefinition { Id = "chicken", DisplayName = "Tavuk", OutputItemId = "egg", FeedItemId = "wheat", FeedQuantity = 1, PurchaseGold = 10 };
        var pen = new AnimalPen { Id = "pen_chicken", Definition = def };
        Assert.Equal(8, pen.MaxAnimalCount);
        var prog = new PlayerProgression(startingGold: 100);
        for (var i = 0; i < 7; i++)
            Assert.True(pen.TryBuyExtraAnimal(prog));
        Assert.Equal(8, pen.AnimalCount);
        Assert.False(pen.TryBuyExtraAnimal(prog));
    }

    [Fact]
    public void FriendDirectory_ValidatesAddDuplicateSelfAndRemove()
    {
        var ownCode = FriendDirectoryService.GeneratePlayerFriendCode("TEST-DEVICE");
        Assert.StartsWith("FV-", ownCode);
        var list = FriendDirectoryService.CreateDefaultNeighbors();
        var startCount = list.Count;

        Assert.False(FriendDirectoryService.TryAddFriend(list, ownCode, ownCode, out _));
        Assert.True(FriendDirectoryService.TryAddFriend(list, "7788", ownCode, out _));
        Assert.Equal(startCount + 1, list.Count);
        Assert.False(FriendDirectoryService.TryAddFriend(list, "FV-7788", ownCode, out _));
        Assert.True(FriendDirectoryService.TryRemoveFriend(list, "FV-7788"));
        Assert.Equal(startCount, list.Count);
    }

    [Fact]
    public void SandboxPlayBilling_CreditsExpectedDiamondsAndReceipt()
    {
        var billing = new SandboxPlayBillingService();
        Assert.True(billing.IsSandboxMode);
        Assert.Equal(4, billing.AvailablePacks.Count);

        var ok = billing.PurchasePack("diamonds_250");
        Assert.True(ok.Success);
        Assert.True(ok.IsSandbox);
        Assert.Equal(250, ok.CreditedDiamonds);
        Assert.StartsWith("SANDBOX-", ok.ReceiptId);

        var bad = billing.PurchasePack("nonexistent_pack");
        Assert.False(bad.Success);
        Assert.Equal(0, bad.CreditedDiamonds);
    }

    [Fact]
    public void Wardrobe_PremiumAnimals_AndFloatingIslands_CatalogsValid()
    {
        Assert.NotNull(FarmerWardrobeCatalog.Find("pink_dress"));
        Assert.NotNull(FarmerWardrobeCatalog.Find("magenta_heels"));
        Assert.NotNull(FarmerWardrobeCatalog.Find("bouquet"));
        Assert.Equal(4, PremiumAnimalCatalog.All.Count);
        Assert.All(PremiumAnimalCatalog.All, a => Assert.True(a.DiamondPrice > 0));
        Assert.Equal(3, FloatingIslandCatalog.All.Count);
        Assert.NotNull(FloatingIslandCatalog.Find("orange_island"));
        Assert.NotNull(FloatingIslandCatalog.Find("cherry_island"));
        Assert.NotNull(FloatingIslandCatalog.Find("mango_island"));
    }

    [Fact]
    public void DailyAndWeeklyQuests_AwardDiamondsAndDetectResets()
    {
        var daily = QuestService.CreateDailyQuests();
        var weekly = QuestService.CreateWeeklyQuests();
        Assert.NotEmpty(daily);
        Assert.NotEmpty(weekly);

        var dFish = daily.First(q => q.Id == "d_fish_2");
        QuestService.RecordProgress(daily, "d_fish_2", 2);
        Assert.True(dFish.IsReadyToClaim);

        var prog = new PlayerProgression(0, 0);
        var levels = new List<LevelDefinition> { new() { Level = 1, RequiredTotalXp = 0 } };
        var claimed = new HashSet<string>();
        Assert.True(QuestService.TryClaimReward(dFish, prog, levels, id => claimed.Add(id)));
        Assert.True(prog.Diamonds >= 1);
        Assert.False(QuestService.TryClaimReward(dFish, prog, levels, id => claimed.Add(id)));

        var now = DateTimeOffset.UtcNow;
        Assert.True(QuestService.ShouldResetDaily(now.AddDays(-1), now));
        Assert.False(QuestService.ShouldResetDaily(now, now));
        Assert.True(QuestService.ShouldResetWeekly(now.AddDays(-8), now));
        Assert.False(QuestService.ShouldResetWeekly(now.AddDays(-2), now));
    }

    [Fact]
    public void FarmValue_IncludesPremiumAnimalsAndFloatingIslands()
    {
        var baseVal = LeaderboardService.CalculateFarmValue(100, 1, 1, 1, 0, false, 0, 0);
        var boostedVal = LeaderboardService.CalculateFarmValue(100, 1, 1, 1, 0, false, 2, 1);
        var repairedVal = LeaderboardService.CalculateFarmValue(100, 1, 1, 1, 0, false, 2, 1, 2);
        Assert.Equal(baseVal + 2 * 200 + 350, boostedVal);
        Assert.Equal(boostedVal + 2 * 220, repairedVal);
    }

    [Fact]
    public void FloatingIslands_HaveRepairHouseCostsAndContentsSummary()
    {
        Assert.Equal(3, FloatingIslandCatalog.All.Count);
        foreach (var isl in FloatingIslandCatalog.All)
        {
            Assert.True(isl.RepairHouseGold > 0);
            Assert.False(string.IsNullOrWhiteSpace(isl.ContentsSummary));
            Assert.Contains("Taş Ev", isl.ContentsSummary);
        }
    }

    [Fact]
    public void SaveMigrationV5ToV6_PreservesAndInitializesNewFeatureFields()
    {
        var v5 = new FarmSaveData { SchemaVersion = 5, Gold = 321, PlayerName = "" };
        var migrated = LocalSaveService.MigrateIfNeeded(v5);
        Assert.Equal(6, migrated.SchemaVersion);
        Assert.Equal(321, migrated.Gold);
        Assert.Equal("Çiftçi", migrated.PlayerName);
        Assert.Equal("pink_dress", migrated.EquippedOutfitId);
        Assert.NotNull(migrated.MovedBuildingPositions);
        Assert.NotNull(migrated.OwnedPremiumAnimalIds);
        Assert.NotNull(migrated.UnlockedIslandIds);
        Assert.NotNull(migrated.RepairedIslandHouseIds);
    }

    [Fact]
    public void LocalSaveService_PersistsRepairedIslandHouseIds()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"farmvilla_island_repair_{Guid.NewGuid():N}.json");
        try
        {
            var data = new FarmSaveData
            {
                UnlockedIslandIds = new List<string> { "orange_island" },
                RepairedIslandHouseIds = new List<string> { "orange_island" }
            };
            LocalSaveService.Save(tempPath, data);
            var loaded = LocalSaveService.Load(tempPath);
            Assert.NotNull(loaded);
            Assert.Contains("orange_island", loaded!.UnlockedIslandIds);
            Assert.Contains("orange_island", loaded.RepairedIslandHouseIds);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
            if (File.Exists(tempPath + ".bak")) File.Delete(tempPath + ".bak");
        }
    }
}
