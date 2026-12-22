using System;
using System.Collections.Generic;
using Godot;

namespace FarmVilla.GameClient;

/// <summary>
/// Builds Farm Villa's expansive 9-region stylized-realistic 3D valley diorama:
/// - All structures, animals, trees, and plots scaled 2.0x and spaced 2.4x apart for wide open meadows
/// - Clean overhead 3D interactive Action Pins ONLY on actionable structures, animals, and locked gates
/// - Backed by 2K CC0 Poly Haven PBR textures & realistic CC0 models
/// </summary>
public static class DioramaBuilder
{
    public const float Spread = 2.4f;
    public const float ModelScale = 2.0f;
    public const float ElevScale = 1.45f;

    public static Vector3 ExpandPos(float x, float y, float z) => new(x * Spread, y * ElevScale, z * Spread);
    public static Vector3 ExpandPos(Vector3 p) => new(p.X * Spread, p.Y * ElevScale, p.Z * Spread);

    public sealed record BuildingHotspot(string Id, string Title, Vector3 WorldPos, float Radius, Vector3 PinPos);

    public sealed class DioramaResult
    {
        public Node3D? WindmillBlades { get; set; }
        public Node3D? WaterWheel { get; set; }
        public Node3D? ButterfliesOrbit { get; set; }
        public Node3D? WaterfallFoam { get; set; }
        public Node3D? StreamRipples { get; set; }
        public Node3D? WaterPumpMesh { get; set; }
        public Node3D? ReservoirWaterMesh { get; set; }
        public Node3D? RiverBoatNode { get; set; }
        public Vector3 RiverBoatBasePos { get; set; }
        public Node3D? ChimneySmokeGroup { get; set; }
        public Node3D? WellBucketWater { get; set; }
        public Dictionary<string, Node3D> AnimalWastePiles { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<MeshInstance3D> CompostBinHeaps { get; } = new();
        public Dictionary<string, Node3D> AnimalVisualGroups { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, List<Node3D>> AnimalExtraMembers { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Vector3> AnimalHomePositions { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Label3D> InteractivePins { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Node3D? FarmhouseLv2Details { get; set; }
        public Node3D? FarmhouseLv3Details { get; set; }
        public Node3D? MarketPlazaExpansion { get; set; }
        public StandardMaterial3D? MainCanalWaterMat { get; set; }
        public ShaderMaterial? CanalWaterShaderMat { get; set; }
        public List<Node3D> PondFishNodes { get; } = new();
        public Node3D? PondRippleRing { get; set; }
        public Node3D? PondRippleRing2 { get; set; }
        public Node3D? PondRestingRod { get; set; }
        public Vector3 PondDockEyePos { get; set; }
        public Vector3 PondLookTarget { get; set; }
        public Vector3 PondWaterSurfaceCenter { get; set; }
        public float PondWaterSurfaceY { get; set; }
        public Vector3 PierDockEyePos { get; set; }
        public Vector3 PierLookTarget { get; set; }
        public Vector3 PierWaterSurfaceCenter { get; set; }
        public float PierWaterSurfaceY { get; set; }
        public Node3D? ValleyBirdsOrbit { get; set; }
        public GpuParticles3D? RainParticles { get; set; }
        public StandardMaterial3D? ValveHandleMat { get; set; }
        public StandardMaterial3D? FarmhouseRoofMatA { get; set; }
        public StandardMaterial3D? FarmhouseRoofMatB { get; set; }
        public Dictionary<string, Node3D> RegionBarriers { get; } = new();
        public Dictionary<string, Node3D> WorkshopUpgradeBadges { get; } = new();
        public Dictionary<string, Node3D> MovableBuildings { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Node3D> FloatingIslandNodes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Vector3> FloatingIslandBasePos { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Node3D> IslandRuinedHouses { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Node3D> IslandRepairedHouses { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Node3D> PremiumAnimalNodes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<BuildingHotspot> Hotspots { get; } = new();
    }

    private static readonly Color ForestGreen = new("#247A36");
    private static readonly Color OliveGreen = new("#428A33");
    private static readonly Color MeadowGreen = new("#54A13B");
    private static readonly Color WarmCream = new("#FFF8EC");
    private static readonly Color StoneLight = new("#CEC3AA");
    private static readonly Color StoneMid = new("#9E9482");
    private static readonly Color Terracotta = new("#E25B34");
    private static readonly Color TerracottaDark = new("#B84220");
    private static readonly Color TealRoof = new("#229BB5");
    private static readonly Color TealRoofDark = new("#18748A");
    private static readonly Color TimberDark = new("#633F26");
    private static readonly Color CopperMatte = new("#D6862E");
    private static readonly Color RiverBlue = new("#1AAAD4");
    private static readonly Color RiverFoam = new("#E6FBFF");
    private static readonly Color WindowGlow = new("#FFE07A");
    private static readonly Color OvenEmber = new("#FF6B2B");

    private static StandardMaterial3D? _stonePbr;
    private static StandardMaterial3D? _plasterPbr;
    private static StandardMaterial3D? _roofPbr;
    private static StandardMaterial3D? _roofDarkPbr;
    private static StandardMaterial3D? _oakPbr;
    private static StandardMaterial3D? _oakDarkPbr;
    private static StandardMaterial3D? _barkPbr;

    public static DioramaResult BuildValley(Node3D parent)
    {
        InitSharedMaterials();
        var result = new DioramaResult();

        BuildTerracesAndCliffs(parent);
        BuildRiverAqueductAndBridge(parent, result);
        BuildCobblestonePaths(parent);

        // Region 1: Eski Kaynak (Evler yukarı terasta; Ambar, Fırın ve Kuyu aşağı çalışma alanında)
        BuildDetailedFarmhouse(parent, ExpandPos(-7.5f, 1.2f, -8.0f), result);
        RegisterActionSpot(parent, result, "farmhouse", "Ana Çiftlik Evi", ExpandPos(-7.5f, 1.2f, -8.0f), 5.8f, 9.2f, "🏠 Ev", new Color("#FFE07A"));

        BuildRusticCottage(parent, "GuestCottage", ExpandPos(-16.8f, 1.2f, -8.5f), Terracotta, rotYDeg: 18f, hasSideWing: true);

        BuildWarehouseBarn(parent, ExpandPos(-9.0f, 0.0f, 2.2f));
        RegisterActionSpot(parent, result, "warehouse", "Ana Ambar", ExpandPos(-9.0f, 0.0f, 2.2f), 4.8f, 7.2f, "📦 Ambar", new Color("#FFF0B8"));

        BuildStoneBakery(parent, ExpandPos(-14.6f, 0.0f, 2.2f));
        RegisterActionSpot(parent, result, "bakery", "Taş Fırın", ExpandPos(-14.6f, 0.0f, 2.2f), 4.6f, 7.6f, "🍞 Fırın", new Color("#FFD27D"));

        result.WellBucketWater = BuildStoneWell(parent, ExpandPos(1.8f, 0.0f, 1.8f));
        RegisterActionSpot(parent, result, "well", "Taş Kuyu", ExpandPos(1.8f, 0.0f, 1.8f), 3.4f, 5.8f, "💧 Kuyu", new Color("#7EE8FA"));
        BuildFarmBell(parent, ExpandPos(-3.4f, 0.0f, 3.6f), result);

        // Region 2: Güneş Terasları (L-shaped Vineyard Cottage)
        BuildRusticCottage(parent, "VineyardCottage", ExpandPos(21.2f, 0.76f, 12.2f), TerracottaDark, rotYDeg: -90f, hasSideWing: true);

        // Region 3 & Distributed Animal Habitats
        BuildRusticCottage(parent, "HerderCottage", ExpandPos(-26.5f, 0.0f, 6.2f), OliveGreen, rotYDeg: 75f, hasSideWing: true);
        BuildAnimalHabitats(parent, result);
        BuildCompostStation(parent, ExpandPos(-8.5f, 0.0f, 7.2f), result);
        RegisterActionSpot(parent, result, "compost", "Kompost Alanı", ExpandPos(-8.5f, 0.0f, 7.2f), 4.0f, 3.6f, "♻ Kompost", new Color("#B8E986"));

        // Region 4: Değirmen Deresi (Miller Cottage + Canal + Reservoir + Dairy + Loom + Jam + Windmill + WaterMill)
        BuildRusticCottage(parent, "MillerHouse", ExpandPos(12.6f, 1.5f, -5.0f), TealRoof, rotYDeg: -25f);
        BuildMainIrrigationCanalAndValve(parent, result);
        BuildWaterReservoir(parent, result);
        BuildDairyAndLoom(parent, result);
        result.WindmillBlades = BuildWindmill(parent, ExpandPos(15.5f, 1.5f, -10.8f));
        var millPos = ExpandPos(5.0f, 0.0f, -7.2f);
        result.WaterWheel = BuildWaterMillAndWheel(parent, millPos);
        RegisterActionSpot(parent, result, "mill", "Su Değirmeni", millPos, 4.6f, 6.8f, "⚙ Değirmen", new Color("#9CE5F5"));

        // Region 5: Zeytin & Bağ Tepesi
        BuildRusticCottage(parent, "OliveHillHouse", ExpandPos(-24.8f, 0.9f, -14.2f), OliveGreen, rotYDeg: 25f, hasSideWing: true);

        // Region 6: Sis Bahçeleri (Twin Glazed Greenhouses)
        BuildGlassGreenhouse(parent, ExpandPos(-0.2f, 1.2f, -5.8f), "GreenhouseMain");
        BuildGlassGreenhouse(parent, ExpandPos(-0.2f, 1.2f, -11.5f), "GreenhouseNorth");
        RegisterActionSpot(parent, result, "greenhouse", "Sera", ExpandPos(-0.2f, 1.2f, -5.8f), 4.6f, 5.4f, "🌿 Sera", new Color("#9BF29B"));
        BuildRusticCottage(parent, "BotanicalHouse", ExpandPos(-4.8f, 1.2f, -13.8f), TealRoofDark, rotYDeg: 0f);

        // Region 7: Pazar Meydanı
        BuildMarketStall(parent, ExpandPos(12.6f, 0.0f, 3.8f), result);
        RegisterActionSpot(parent, result, "market", "Pazar Tezgâhı", ExpandPos(12.6f, 0.0f, 3.8f), 4.8f, 6.4f, "🪙 Pazar", new Color("#FFD76E"));
        BuildRusticCottage(parent, "MerchantInn", ExpandPos(19.5f, 0.0f, 2.2f), CopperMatte, rotYDeg: -90f, scale: 1.25f, hasSideWing: true);

        // Region 8: Altın Tahıl Ovası
        BuildRusticCottage(parent, "HarvestHouse", ExpandPos(21.0f, 0.0f, 22.2f), Terracotta, rotYDeg: -135f, hasSideWing: true);
        BuildGrainSilo(parent, ExpandPos(16.8f, 0.0f, 22.8f));

        // Region 9: Vadi Konağı & Seyir
        BuildGrandValleyManor(parent, ExpandPos(-11.2f, 1.4f, -22.8f));
        BuildScenicGazebo(parent, ExpandPos(-3.8f, 1.4f, -22.0f));

        BuildOrchardAndPond(parent, result);
        BuildLivingButterflies(parent, result);
        BuildRealisticFoliageAndProps(parent);
        BuildRegionBarriers(parent, result);
        BuildWorkshopUpgradeBadges(parent, result);
        BuildFloatingSkyIslands(parent, result);
        BuildPremiumAnimals(parent, result);
        BindMovableBuildings(parent, result);

        return result;
    }

    private static void BindMovableBuildings(Node3D parent, DioramaResult result)
    {
        // Mountains, rivers, aqueduct, bridges, and fishing pond are STRICTLY excluded from movable structures.
        (string Id, string NodeName)[] movableMap =
        {
            ("farmhouse", "Farmhouse"),
            ("warehouse", "WarehouseBarn"),
            ("bakery", "StoneBakery"),
            ("well", "StoneWell"),
            ("windmill", "Windmill"),
            ("mill", "StreamMill"),
            ("dairy", "DairyBuilding"),
            ("loom", "LoomWorkshop"),
            ("jam_kitchen", "JamKitchen"),
            ("compost", "CompostStation"),
            ("reservoir", "WaterReservoir"),
            ("farm_bell", "FarmBell"),
            ("chicken_coop", "ChickenHabitat"),
            ("cow_barn", "CowHabitat"),
            ("sheep_pen", "SheepHabitat"),
            ("pig_pen", "PigHabitat"),
            ("apiary", "BeeHabitat")
        };
        foreach (var (id, nodeName) in movableMap)
        {
            var node = parent.GetNodeOrNull<Node3D>(nodeName);
            if (node is not null)
                result.MovableBuildings[id] = node;
        }
    }

    private static void BuildFloatingSkyIslands(Node3D parent, DioramaResult result)
    {
        // Positioned in distant sky sectors FAR OUTSIDE the main farm valley (nothing hovers over the farm!).
        // Each island starts compact in locked/preview state (0.62x) and expands to full farm scale (1.0x) on unlock.
        (string Id, Vector3 Pos, Color AccentRoof, Color AccentRoofDark)[] layout =
        {
            ("orange_island", ExpandPos(-80f, 3.0f, 20f),  new Color("#E06D2B"), new Color("#B34F1A")),
            ("cherry_island", ExpandPos(-64f, 3.5f, -68f), new Color("#C44B6E"), new Color("#93324F")),
            ("mango_island",  ExpandPos(84f, 3.2f, -16f),  new Color("#229BB5"), new Color("#18748A"))
        };

        var rockUnderMat = PbrMaterialFactory.Create("stone_wall", new Color("#7D766B"), 0.42f, 0.94f, 1.15f);
        var rockDarkMat = PbrMaterialFactory.Create("stone_wall", new Color("#5E584F"), 0.42f, 0.96f, 1.10f);
        var soilMat = PbrMaterialFactory.Create("farm_soil", new Color("#8A6546"), 0.65f, 0.95f, 0.95f);
        var pathStoneMat = PbrMaterialFactory.Create("stone_wall", new Color("#CFC4AE"), 0.48f, 0.88f, 0.85f);
        var mossMat = PbrMaterialFactory.Create("meadow_grass", new Color("#4F7D38"), 0.28f, 0.92f, 0.72f);
        var cloudTopMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.00f, 0.99f, 0.96f, 0.92f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.94f
        };
        var cloudShadeMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.84f, 0.91f, 0.98f, 0.82f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.96f
        };

        const float topRadius = 9.0f;

        foreach (var item in layout)
        {
            var def = FarmVilla.Core.Social.FloatingIslandCatalog.Find(item.Id);
            if (def is null) continue;

            // Default visual scale = compact preview (0.62f * ModelScale). Unlocked state scales to 1.0f * ModelScale.
            var island = new Node3D
            {
                Name = $"FloatingIsland_{def.Id}",
                Position = item.Pos,
                Scale = Vector3.One * (ModelScale * 0.62f)
            };
            parent.AddChild(island);

            // Sculpted rocky inverted-cone floating island underside
            island.AddChild(new MeshInstance3D
            {
                Name = "IslandRockBottom",
                Position = new Vector3(0, -3.4f, 0),
                Mesh = new CylinderMesh { TopRadius = topRadius * 0.96f, BottomRadius = 1.45f, Height = 6.6f, RadialSegments = 14 },
                MaterialOverride = rockUnderMat
            });
            for (var r = 0; r < 5; r++)
            {
                var rAng = r * Mathf.Tau / 5f + 0.3f;
                island.AddChild(new MeshInstance3D
                {
                    Position = new Vector3(Mathf.Cos(rAng) * (topRadius * 0.56f), -2.5f - (r % 2) * 0.85f, Mathf.Sin(rAng) * (topRadius * 0.56f)),
                    RotationDegrees = new Vector3((r % 2) * 8f, r * 35f, (r % 3 - 1) * 6f),
                    Mesh = new CylinderMesh { TopRadius = 2.6f, BottomRadius = 0.6f, Height = 4.2f, RadialSegments = 8 },
                    MaterialOverride = r % 2 == 0 ? rockDarkMat : rockUnderMat
                });
            }

            // Thick lush meadow top disc (keep sakura island grass fresh spring green rather than pink-brown!)
            var meadowTint = def.Id == "cherry_island"
                ? new Color("#6BAE52")
                : new Color(def.CanopyHex).Lightened(0.20f);
            var topMat = PbrMaterialFactory.Create("meadow_grass", meadowTint, 0.24f, 0.89f, 0.70f);
            island.AddChild(new MeshInstance3D
            {
                Name = "IslandTopGrass",
                Position = new Vector3(0, 0.0f, 0),
                Mesh = new CylinderMesh { TopRadius = topRadius, BottomRadius = topRadius * 0.98f, Height = 0.62f, RadialSegments = 20 },
                MaterialOverride = topMat
            });
            // Subtle grassy rim lip
            island.AddChild(new MeshInstance3D
            {
                Name = "IslandGrassRim",
                Position = new Vector3(0, -0.32f, 0),
                Mesh = new CylinderMesh { TopRadius = topRadius + 0.18f, BottomRadius = topRadius * 0.95f, Height = 0.36f, RadialSegments = 20 },
                MaterialOverride = mossMat
            });

            // Sculpted layered cumulus clouds underneath (sunlit warm crowns + cool sky-blue shadows)
            for (var c = 0; c < 7; c++)
            {
                var ang = c * Mathf.Tau / 7f + 0.25f;
                var cloudCluster = new Node3D
                {
                    Position = new Vector3(Mathf.Cos(ang) * 6.5f, -4.5f + (c % 2) * 0.85f, Mathf.Sin(ang) * 6.5f),
                    RotationDegrees = new Vector3(0, c * 52f, 0)
                };
                island.AddChild(cloudCluster);
                cloudCluster.AddChild(new MeshInstance3D { Position = new Vector3(0, -0.3f, 0), Scale = new Vector3(1.65f, 0.55f, 1.35f), Mesh = new SphereMesh { Radius = 1.65f, Height = 2.2f, RadialSegments = 12, Rings = 8 }, MaterialOverride = cloudShadeMat });
                cloudCluster.AddChild(new MeshInstance3D { Position = new Vector3(0.4f, 0.35f, 0.1f), Scale = new Vector3(1.15f, 0.72f, 1.05f), Mesh = new SphereMesh { Radius = 1.35f, Height = 2.0f, RadialSegments = 12, Rings = 8 }, MaterialOverride = cloudTopMat });
                cloudCluster.AddChild(new MeshInstance3D { Position = new Vector3(-0.9f, 0.15f, -0.2f), Scale = new Vector3(0.95f, 0.62f, 0.9f), Mesh = new SphereMesh { Radius = 1.15f, Height = 1.8f, RadialSegments = 10, Rings = 6 }, MaterialOverride = cloudTopMat });
            }
            // Distant soft sky cloud wisps floating lower in the sky sector around the island
            foreach (var cw in new[] { new Vector3(-13.5f, -8.5f, -6.5f), new Vector3(13.0f, -9.8f, 6.2f), new Vector3(1.5f, -11.2f, 11.8f) })
            {
                island.AddChild(new MeshInstance3D { Position = cw, Scale = new Vector3(2.8f, 0.65f, 1.8f), Mesh = new SphereMesh { Radius = 1.6f, Height = 2.2f, RadialSegments = 10, Rings = 6 }, MaterialOverride = cloudShadeMat });
                island.AddChild(new MeshInstance3D { Position = cw + new Vector3(0.8f, 0.5f, 0.1f), Scale = new Vector3(1.7f, 0.75f, 1.25f), Mesh = new SphereMesh { Radius = 1.25f, Height = 1.8f, RadialSegments = 10, Rings = 6 }, MaterialOverride = cloudTopMat });
            }

            // Stepping stone courtyard path connecting house -> garden plots -> fruit trees
            (float X, float Z, float S)[] stones =
            {
                (-1.0f, 0.1f, 0.72f), (0.0f, 0.6f, 0.62f), (1.0f, 1.0f, 0.66f),
                (-1.8f, 1.2f, 0.64f), (-2.6f, 1.9f, 0.58f), (0.6f, -0.6f, 0.60f), (1.6f, -1.6f, 0.62f)
            };
            foreach (var st in stones)
            {
                island.AddChild(new MeshInstance3D
                {
                    Position = new Vector3(st.X, 0.33f, st.Z),
                    Scale = new Vector3(st.S, 0.12f, st.S * 0.85f),
                    Mesh = new CylinderMesh { TopRadius = 0.85f, BottomRadius = 0.95f, Height = 0.4f, RadialSegments = 7 },
                    MaterialOverride = pathStoneMat
                });
            }

            // Rustic wooden edge fence segments along front-left & back-right arcs
            foreach (var fPos in new[] { new Vector3(-5.8f, 0.32f, -3.6f), new Vector3(-4.2f, 0.32f, -5.0f), new Vector3(5.6f, 0.32f, 2.2f), new Vector3(4.6f, 0.32f, 3.8f) })
            {
                AddMatBox(island, "FencePostL", fPos + new Vector3(-0.55f, 0.45f, 0), new Vector3(0.14f, 0.9f, 0.14f), _oakDarkPbr!);
                AddMatBox(island, "FencePostR", fPos + new Vector3(0.55f, 0.45f, 0), new Vector3(0.14f, 0.9f, 0.14f), _oakDarkPbr!);
                AddMatBox(island, "FenceRailHi", fPos + new Vector3(0, 0.66f, 0), new Vector3(1.35f, 0.1f, 0.1f), _oakPbr!);
                AddMatBox(island, "FenceRailLo", fPos + new Vector3(0, 0.34f, 0), new Vector3(1.35f, 0.1f, 0.1f), _oakPbr!);
            }

            // 1. OLD RUINED STONE HOUSE (visible until repaired!)
            var houseOrigin = new Vector3(-2.3f, 0.31f, -2.0f);
            var ruinedHouse = BuildIslandRuinedStoneHouse(island, $"IslandRuinedHouse_{def.Id}", houseOrigin, rockUnderMat, rockDarkMat, mossMat);
            // 2. RESTORED STONE VILLA (hidden until player repairs the ruined house!)
            var repairedHouse = BuildIslandRepairedStoneHouse(island, $"IslandRepairedHouse_{def.Id}", houseOrigin, item.AccentRoof, item.AccentRoofDark);
            repairedHouse.Visible = false;

            result.IslandRuinedHouses[def.Id] = ruinedHouse;
            result.IslandRepairedHouses[def.Id] = repairedHouse;

            // 3. TWO Exclusive Island Fruit Trees (Orange / Cherry / Mango)
            (Vector3 Pos, float Scale, float Yaw)[] trees =
            {
                (new Vector3(-4.4f, 0.31f, 2.0f), 0.72f, 28f),
                (new Vector3(3.1f, 0.31f, -3.2f), 0.66f, 145f)
            };
            var fruitColor = new Color(def.FruitHex);
            var treeTint = new Color(def.CanopyHex);
            for (var ti = 0; ti < trees.Length; ti++)
            {
                BuildOrganicTree(island, $"IslandTree_{def.Id}_{ti}", trees[ti].Pos, "apple", trees[ti].Scale, trees[ti].Yaw, foliageTint: treeTint);
                foreach (var fp in new[]
                {
                    new Vector3(1.12f, 2.55f, 0.68f),
                    new Vector3(-0.38f, 2.52f, 1.05f),
                    new Vector3(0.45f, 2.75f, 1.12f),
                    new Vector3(1.02f, 2.98f, -0.35f),
                    new Vector3(-0.20f, 3.45f, 0.35f),
                    new Vector3(0.55f, 3.32f, 0.42f)
                })
                {
                    AddSphere(island, $"IslandFruit_{ti}_{fp.X:0.0}", trees[ti].Pos + fp * trees[ti].Scale, 0.22f, fruitColor);
                }
            }

            // 4. FOUR Raised Soil Garden Plots (2x2 farm beds)
            var plotBase = new Vector3(2.2f, 0.32f, 1.1f);
            for (var r = 0; r < 2; r++)
            {
                for (var c = 0; c < 2; c++)
                {
                    var pPos = plotBase + new Vector3(c * 2.15f - 1.07f, 0f, r * 2.15f - 1.07f);
                    AddMatBox(island, $"PlotFrameN_{r}_{c}", pPos + new Vector3(0, 0.11f, -0.82f), new Vector3(1.80f, 0.22f, 0.14f), _oakDarkPbr!);
                    AddMatBox(island, $"PlotFrameS_{r}_{c}", pPos + new Vector3(0, 0.11f, 0.82f), new Vector3(1.80f, 0.22f, 0.14f), _oakDarkPbr!);
                    AddMatBox(island, $"PlotFrameW_{r}_{c}", pPos + new Vector3(-0.84f, 0.11f, 0), new Vector3(0.14f, 0.22f, 1.54f), _oakDarkPbr!);
                    AddMatBox(island, $"PlotFrameE_{r}_{c}", pPos + new Vector3(0.84f, 0.11f, 0), new Vector3(0.14f, 0.22f, 1.54f), _oakDarkPbr!);
                    AddMatBox(island, $"PlotSoil_{r}_{c}", pPos + new Vector3(0, 0.08f, 0), new Vector3(1.56f, 0.16f, 1.54f), soilMat);
                    // Lush sprout rows hinting future island harvests
                    for (var sr = -1; sr <= 1; sr++)
                    {
                        for (var sc = -1; sc <= 1; sc++)
                            AddSphere(island, $"Sprout_{r}_{c}_{sr}_{sc}", pPos + new Vector3(sc * 0.44f, 0.21f, sr * 0.44f), 0.10f, new Color(def.CanopyHex).Lightened(0.08f), 8, 6);
                    }
                }
            }

            // 5. Exclusive Island Animal (Cloud Alpaca / Sky Goat / Golden Peacock) — scaled nicely for visibility
            var animalRoot = new Node3D { Name = $"IslandAnimal_{def.Id}", Position = new Vector3(-1.3f, 0.32f, 3.6f), Scale = Vector3.One * 1.45f };
            island.AddChild(animalRoot);
            var aColor = new Color(def.AnimalHex);
            AddSphere(animalRoot, "Body", new Vector3(0, 0.46f, 0), 0.36f, aColor);
            if (def.Id == "orange_island")
            {
                // Cloud Alpaca: tall woolly neck + ears
                AddCylinder(animalRoot, "Neck", new Vector3(0.24f, 0.78f, 0), 0.13f, 0.46f, aColor);
                AddSphere(animalRoot, "Head", new Vector3(0.32f, 1.02f, 0), 0.18f, aColor);
                AddBox(animalRoot, "EarL", new Vector3(0.28f, 1.20f, 0.08f), new Vector3(0.06f, 0.16f, 0.06f), aColor);
                AddBox(animalRoot, "EarR", new Vector3(0.28f, 1.20f, -0.08f), new Vector3(0.06f, 0.16f, 0.06f), aColor);
            }
            else if (def.Id == "cherry_island")
            {
                // Sky Goat: sleek head + curved little horns
                AddSphere(animalRoot, "Head", new Vector3(0.32f, 0.78f, 0), 0.19f, aColor);
                AddCylinder(animalRoot, "HornL", new Vector3(0.26f, 0.98f, 0.09f), 0.03f, 0.22f, new Color("#CBB58E"), rotZ: 24f);
                AddCylinder(animalRoot, "HornR", new Vector3(0.26f, 0.98f, -0.09f), 0.03f, 0.22f, new Color("#CBB58E"), rotZ: 24f);
                AddSphere(animalRoot, "Beard", new Vector3(0.45f, 0.63f, 0), 0.06f, WarmCream);
            }
            else
            {
                // Golden Peacock: bright teal body + grand fanned tail with golden eye-spots
                AddCylinder(animalRoot, "Neck", new Vector3(0.24f, 0.72f, 0), 0.09f, 0.36f, aColor);
                AddSphere(animalRoot, "Head", new Vector3(0.28f, 0.92f, 0), 0.14f, aColor);
                AddBox(animalRoot, "Beak", new Vector3(0.42f, 0.90f, 0), new Vector3(0.14f, 0.06f, 0.06f), new Color("#F5B841"));
                AddBox(animalRoot, "PeacockTail", new Vector3(-0.36f, 0.80f, 0), new Vector3(0.10f, 0.88f, 1.05f), new Color("#1E9B8A"));
                foreach (var sideX in new[] { -0.42f, -0.30f })
                {
                    AddSphere(animalRoot, $"TailEye1_{sideX:0.0}", new Vector3(sideX, 0.96f, 0.28f), 0.10f, new Color("#FFD54F"));
                    AddSphere(animalRoot, $"TailEye2_{sideX:0.0}", new Vector3(sideX, 0.96f, -0.28f), 0.10f, new Color("#FFD54F"));
                    AddSphere(animalRoot, $"TailEye3_{sideX:0.0}", new Vector3(sideX, 1.08f, 0.0f), 0.10f, new Color("#FFD54F"));
                }
            }
            foreach (var lx in new[] { -0.18f, 0.18f })
                foreach (var lz in new[] { -0.14f, 0.14f })
                    AddCylinder(animalRoot, $"Leg_{lx}_{lz}", new Vector3(lx, 0.18f, lz), 0.055f, 0.34f, TimberDark);

            // Cozy real GLTF props, shrubs, ferns, wildflowers & lanterns grounding the entire floating sanctuary
            GlbHelper.Spawn(island, "res://assets/models/realistic/painted_wooden_bench/painted_wooden_bench.gltf", new Vector3(-3.9f, 0.31f, 4.3f), Vector3.One * 0.85f, rotYDeg: 32f);
            GlbHelper.Spawn(island, "res://assets/models/realistic/wooden_lantern_01/wooden_lantern_01.gltf", new Vector3(-0.3f, 0.31f, 0.35f), Vector3.One * 1.15f);
            GlbHelper.Spawn(island, "res://assets/models/realistic/wooden_crate_01/wooden_crate_01.gltf", new Vector3(0.65f, 0.31f, -2.5f), Vector3.One * 0.72f, rotYDeg: 18f);
            GlbHelper.Spawn(island, "res://assets/models/realistic/wooden_bucket_01/wooden_bucket_01.gltf", new Vector3(0.42f, 0.31f, -1.65f), Vector3.One * 0.82f);

            (string Path, Vector3 Pos, float Scale, float Yaw)[] islandFlora =
            {
                ("res://assets/models/realistic/fern_02/fern_02.gltf", new Vector3(-5.1f, 0.31f, -1.5f), 0.92f, 25f),
                ("res://assets/models/realistic/flower_gazania/flower_gazania.gltf", new Vector3(5.8f, 0.31f, -0.8f), 1.15f, 140f),
                ("res://assets/models/realistic/fern_02/fern_02.gltf", new Vector3(-4.6f, 0.31f, 0.4f), 0.85f, 40f),
                ("res://assets/models/realistic/fern_02/fern_02.gltf", new Vector3(1.1f, 0.31f, -4.4f), 0.82f, 195f),
                ("res://assets/models/realistic/fern_02/fern_02.gltf", new Vector3(5.1f, 0.31f, 4.1f), 0.78f, 75f),
                ("res://assets/models/realistic/flower_gazania/flower_gazania.gltf", new Vector3(-2.6f, 0.31f, 4.8f), 1.05f, 12f),
                ("res://assets/models/realistic/flower_ursinia/flower_ursinia.gltf", new Vector3(0.6f, 0.31f, 4.6f), 1.05f, 68f),
                ("res://assets/models/realistic/flower_gazania/flower_gazania.gltf", new Vector3(4.9f, 0.31f, -2.5f), 1.00f, 115f),
                ("res://assets/models/realistic/flower_ursinia/flower_ursinia.gltf", new Vector3(-0.6f, 0.31f, -4.8f), 1.02f, 210f)
            };
            foreach (var fl in islandFlora)
                GlbHelper.Spawn(island, fl.Path, fl.Pos, Vector3.One * fl.Scale, rotYDeg: fl.Yaw);

            // Soft golden ambiance pollen around the floating island
            island.AddChild(new GpuParticles3D
            {
                Name = "IslandMagicSparkles",
                Position = new Vector3(0, 1.8f, 0),
                Amount = 16,
                Lifetime = 3.8f,
                ProcessMaterial = new ParticleProcessMaterial
                {
                    EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                    EmissionSphereRadius = 6.5f,
                    Direction = new Vector3(0, 0.25f, 0),
                    Spread = 65f,
                    InitialVelocityMin = 0.2f,
                    InitialVelocityMax = 0.55f,
                    Gravity = Vector3.Zero,
                    ScaleMin = 0.5f,
                    ScaleMax = 1.0f
                },
                DrawPass1 = new SphereMesh
                {
                    Radius = 0.055f,
                    Height = 0.11f,
                    RadialSegments = 6,
                    Rings = 4,
                    Material = new StandardMaterial3D { AlbedoColor = fruitColor.Lightened(0.45f), EmissionEnabled = true, Emission = fruitColor, EmissionEnergyMultiplier = 1.1f }
                }
            });

            result.FloatingIslandNodes[def.Id] = island;
            result.FloatingIslandBasePos[def.Id] = item.Pos;
            RegisterActionSpot(parent, result, $"island_{def.Id}", def.DisplayName, item.Pos, 15.0f, 14.2f, $"☁ {def.DisplayName}", fruitColor);
        }
    }

    private static Node3D BuildIslandRuinedStoneHouse(Node3D parent, string name, Vector3 origin, Material rockMat, Material rockDarkMat, Material mossMat)
    {
        var grp = new Node3D { Name = name, Position = origin };
        parent.AddChild(grp);

        // Weathered stone foundation plinth
        AddMatBox(grp, "RuinPlinth", new Vector3(0, 0.16f, 0), new Vector3(4.4f, 0.32f, 3.6f), rockDarkMat);
        // Dark rubble floor inside
        AddMatBox(grp, "RuinFloor", new Vector3(0, 0.34f, 0), new Vector3(3.8f, 0.08f, 3.0f), new StandardMaterial3D { AlbedoColor = new Color("#5A5349"), Roughness = 0.96f });

        // Broken stone walls (irregular jagged heights to clearly read as an abandoned stone ruin)
        AddMatBox(grp, "WallBackFull", new Vector3(-0.6f, 1.38f, -1.52f), new Vector3(2.8f, 2.15f, 0.38f), rockMat);
        AddMatBox(grp, "WallBackBroken", new Vector3(1.3f, 0.96f, -1.52f), new Vector3(1.4f, 1.32f, 0.38f), rockDarkMat);
        AddMatBox(grp, "WallLeftFull", new Vector3(-1.92f, 1.24f, -0.3f), new Vector3(0.38f, 1.88f, 2.6f), rockMat);
        AddMatBox(grp, "WallLeftCrumble", new Vector3(-1.92f, 0.78f, 1.22f), new Vector3(0.38f, 0.96f, 0.85f), rockDarkMat);
        AddMatBox(grp, "WallRightLow", new Vector3(1.92f, 0.88f, -0.25f), new Vector3(0.38f, 1.15f, 2.7f), rockMat);
        // Front wall split around a weathered doorway gap
        AddMatBox(grp, "WallFrontL", new Vector3(-1.25f, 1.08f, 1.52f), new Vector3(1.55f, 1.55f, 0.38f), rockMat);
        AddMatBox(grp, "WallFrontR", new Vector3(1.25f, 0.82f, 1.52f), new Vector3(1.55f, 1.04f, 0.38f), rockDarkMat);

        // Broken timber door frame & fallen beam
        AddMatBox(grp, "DoorPostL", new Vector3(-0.46f, 1.06f, 1.54f), new Vector3(0.14f, 1.52f, 0.22f), _oakDarkPbr!);
        AddMatBox(grp, "DoorPostR", new Vector3(0.46f, 0.96f, 1.54f), new Vector3(0.14f, 1.34f, 0.22f), _oakDarkPbr!);
        AddMatBox(grp, "FallenLintel", new Vector3(0.06f, 1.62f, 1.54f), new Vector3(1.18f, 0.14f, 0.26f), _oakDarkPbr!, rotZ: -11f);
        AddMatBox(grp, "CollapsedRafter1", new Vector3(-0.55f, 1.85f, -0.25f), new Vector3(0.18f, 0.18f, 3.2f), _oakDarkPbr!, rotX: 16f, rotZ: -8f);
        AddMatBox(grp, "CollapsedRafter2", new Vector3(0.48f, 1.55f, 0.18f), new Vector3(0.16f, 0.16f, 2.8f), _oakDarkPbr!, rotX: -18f, rotZ: 14f);

        // Partial broken roof plank patch on left-back corner
        AddMatBox(grp, "BrokenRoofPatch", new Vector3(-1.2f, 2.38f, -0.85f), new Vector3(1.85f, 0.12f, 1.6f), new StandardMaterial3D { AlbedoColor = new Color("#6D4A38"), Roughness = 0.94f }, rotX: -22f, rotZ: 8f);

        // Creeping moss patches & scattered stone rubble in front of the ruin
        AddMatBox(grp, "Moss1", new Vector3(-1.25f, 1.88f, 1.52f), new Vector3(0.9f, 0.12f, 0.42f), mossMat);
        AddMatBox(grp, "Moss2", new Vector3(1.3f, 1.64f, -1.52f), new Vector3(0.85f, 0.12f, 0.42f), mossMat);
        AddMatBox(grp, "Rubble1", new Vector3(1.4f, 0.18f, 2.15f), new Vector3(0.55f, 0.34f, 0.44f), rockMat, rotY: 22f);
        AddMatBox(grp, "Rubble2", new Vector3(0.85f, 0.14f, 2.32f), new Vector3(0.38f, 0.24f, 0.36f), rockDarkMat, rotY: -16f);
        AddMatBox(grp, "Rubble3", new Vector3(-1.7f, 0.16f, 2.05f), new Vector3(0.46f, 0.28f, 0.42f), rockMat, rotY: 38f);
        AddMatBox(grp, "Rubble4", new Vector3(2.35f, 0.22f, 0.65f), new Vector3(0.52f, 0.36f, 0.48f), rockDarkMat, rotY: 14f);
        return grp;
    }

    private static Node3D BuildIslandRepairedStoneHouse(Node3D parent, string name, Vector3 origin, Color roofColor, Color roofDarkColor)
    {
        var grp = new Node3D { Name = name, Position = origin };
        parent.AddChild(grp);

        var stoneWallMat = PbrMaterialFactory.Create("stone_wall", new Color("#E2D9C8"), 0.44f, 0.88f, 1.15f);
        var roofMat = PbrMaterialFactory.Create("clay_roof", roofColor, 0.62f, 0.76f, 1.15f);
        var roofDarkMat = PbrMaterialFactory.Create("clay_roof", roofDarkColor, 0.62f, 0.80f, 1.15f);

        // Solid dressed stone foundation & warm restored walls
        AddMatBox(grp, "HousePlinth", new Vector3(0, 0.18f, 0), new Vector3(4.6f, 0.36f, 3.8f), _stonePbr!);
        AddMatBox(grp, "HouseWalls", new Vector3(0, 1.48f, 0), new Vector3(4.2f, 2.28f, 3.4f), stoneWallMat);
        // Timber corner beams
        foreach (var cx in new[] { -2.06f, 2.06f })
            foreach (var cz in new[] { -1.66f, 1.66f })
                AddMatBox(grp, $"CornerBeam_{cx}_{cz}", new Vector3(cx, 1.48f, cz), new Vector3(0.18f, 2.34f, 0.18f), _oakDarkPbr!);

        // Watertight gabled roof using shared helper
        AddGabledRoof(grp, "RestoredRoof", eaveY: 2.62f, wallW: 4.2f, wallD: 3.4f, peakH: 1.55f, overhang: 0.48f, roofMat, roofDarkMat, stoneWallMat, ridgeAlongX: true);

        // Cozy stone chimney
        AddMatBox(grp, "Chimney", new Vector3(1.15f, 3.55f, -0.55f), new Vector3(0.62f, 1.45f, 0.62f), _stonePbr!);
        AddMatBox(grp, "ChimneyCap", new Vector3(1.15f, 4.30f, -0.55f), new Vector3(0.76f, 0.14f, 0.76f), _oakDarkPbr!);

        // Welcoming porch, door & flower box
        AddMatBox(grp, "PorchStep", new Vector3(0, 0.12f, 2.05f), new Vector3(1.75f, 0.24f, 0.78f), _stonePbr!);
        AddMatBox(grp, "DoorFrame", new Vector3(0, 1.12f, 1.72f), new Vector3(1.06f, 1.58f, 0.12f), _oakDarkPbr!);
        AddMatBox(grp, "DoorLeaf", new Vector3(0, 1.08f, 1.75f), new Vector3(0.86f, 1.46f, 0.10f), _oakPbr!);
        AddSphere(grp, "DoorKnob", new Vector3(0.28f, 1.05f, 1.83f), 0.06f, WindowGlow);

        // Warm glowing windows with real timber shutters & stone sills
        foreach (var wx in new[] { -1.22f, 1.22f })
        {
            AddEmissiveBox(grp, $"WinFront_{wx}", new Vector3(wx, 1.48f, 1.74f), new Vector3(0.72f, 0.72f, 0.08f), WindowGlow);
            AddMatBox(grp, $"ShutterL_{wx}", new Vector3(wx - 0.45f, 1.48f, 1.74f), new Vector3(0.18f, 0.74f, 0.09f), _oakDarkPbr!);
            AddMatBox(grp, $"ShutterR_{wx}", new Vector3(wx + 0.45f, 1.48f, 1.74f), new Vector3(0.18f, 0.74f, 0.09f), _oakDarkPbr!);
            AddMatBox(grp, $"WindowBox_{wx}", new Vector3(wx, 1.04f, 1.84f), new Vector3(0.82f, 0.16f, 0.22f), _oakDarkPbr!);
            AddSphere(grp, $"BoxBloom_{wx}", new Vector3(wx - 0.16f, 1.20f, 1.86f), 0.12f, wx < 0 ? new Color("#FF758F") : new Color("#FFD54F"), 8, 6);
            AddSphere(grp, $"BoxBloomB_{wx}", new Vector3(wx + 0.16f, 1.20f, 1.86f), 0.11f, new Color("#FFFFFF"), 8, 6);
        }
        AddEmissiveBox(grp, "WinSideE", new Vector3(2.14f, 1.48f, 0f), new Vector3(0.08f, 0.72f, 0.76f), WindowGlow);
        AddMatBox(grp, "PorchLampArm", new Vector3(0.68f, 1.68f, 1.86f), new Vector3(0.12f, 0.08f, 0.28f), _oakDarkPbr!);
        AddEmissiveBox(grp, "PorchLamp", new Vector3(0.68f, 1.54f, 1.98f), new Vector3(0.16f, 0.20f, 0.16f), WindowGlow);

        return grp;
    }

    private static void BuildPremiumAnimals(Node3D parent, DioramaResult result)
    {
        // Diamond-exclusive farm animals placed in cozy meadows (duck right beside the Fishing Pond!)
        (string Id, Vector3 Pos, string Hex)[] list =
        {
            ("goat", ExpandPos(-13.8f, 0.0f, 11.4f), "#F2EFE9"),
            ("duck", ExpandPos(-2.2f, 0.04f, 17.8f), "#F5B841"),
            ("pony", ExpandPos(-17.8f, 0.0f, 16.0f), "#8E5A38"),
            ("peacock", ExpandPos(-5.8f, 0.0f, 10.6f), "#1E9B8A")
        };

        foreach (var (id, pos, hex) in list)
        {
            var root = new Node3D { Name = $"PremiumAnimal_{id}", Position = pos, Scale = Vector3.One * ModelScale, Visible = false };
            parent.AddChild(root);
            var col = new Color(hex);
            var bodyScale = id == "pony" ? 1.25f : (id == "duck" ? 0.65f : 0.92f);
            AddSphere(root, "Body", new Vector3(0, 0.36f * bodyScale, 0), 0.30f * bodyScale, col);
            AddSphere(root, "Head", new Vector3(0.28f * bodyScale, 0.60f * bodyScale, 0), 0.16f * bodyScale, col);
            if (id == "peacock")
            {
                AddBox(root, "FanTail", new Vector3(-0.34f, 0.62f, 0), new Vector3(0.08f, 0.65f, 0.78f), new Color("#1BA098"));
                AddSphere(root, "Eye", new Vector3(-0.39f, 0.72f, 0), 0.09f, new Color("#FFD54F"));
            }
            if (id == "duck")
            {
                AddBox(root, "Beak", new Vector3(0.32f, 0.38f, 0), new Vector3(0.14f, 0.05f, 0.09f), new Color("#E87A18"));
            }
            else
            {
                foreach (var lx in new[] { -0.14f, 0.14f })
                    foreach (var lz in new[] { -0.12f, 0.12f })
                        AddCylinder(root, $"Leg_{lx}_{lz}", new Vector3(lx * bodyScale, 0.14f * bodyScale, lz * bodyScale), 0.045f, 0.28f * bodyScale, TimberDark);
            }
            result.PremiumAnimalNodes[id] = root;
        }
    }

    private static void RegisterActionSpot(
        Node3D parent,
        DioramaResult result,
        string id,
        string title,
        Vector3 worldPos,
        float radius,
        float pinHeightOffset,
        string pinText,
        Color pinColor)
    {
        var pinPos = worldPos + new Vector3(0, pinHeightOffset, 0);
        var pin = CreateWorldPin(parent, $"Pin_{id}", pinPos, pinText, pinColor);
        result.InteractivePins[id] = pin;
        result.Hotspots.Add(new BuildingHotspot(id, title, worldPos, radius, pinPos));
    }

    private static Label3D CreateWorldPin(Node3D parent, string name, Vector3 pos, string text, Color color)
    {
        var holder = new Node3D { Name = name, Position = pos };
        parent.AddChild(holder);

        var dot = new MeshInstance3D
        {
            Position = new Vector3(0, -0.42f, 0),
            Mesh = new SphereMesh { Radius = 0.14f, Height = 0.28f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = color,
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = 0.45f
            }
        };
        holder.AddChild(dot);

        var lbl = new Label3D
        {
            Text = text,
            Position = Vector3.Zero,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 26,
            OutlineSize = 5,
            Modulate = color,
            OutlineModulate = new Color("#1F1811"),
            PixelSize = 0.016f
        };
        holder.AddChild(lbl);
        return lbl;
    }

    private static void InitSharedMaterials()
    {
        _stonePbr = PbrMaterialFactory.Create("stone_wall", new Color("#F2ECE0"), 0.42f, 0.88f, 1.15f);
        _plasterPbr = PbrMaterialFactory.Create("warm_plaster", new Color("#FFF6E4"), 0.36f, 0.86f, 0.72f);
        _roofPbr = PbrMaterialFactory.Create("clay_roof", new Color("#D45A38"), 0.62f, 0.76f, 1.20f);
        _roofDarkPbr = PbrMaterialFactory.Create("clay_roof", new Color("#A33F24"), 0.62f, 0.78f, 1.20f);
        _oakPbr = PbrMaterialFactory.Create("oak_planks", new Color("#C28A54"), 0.52f, 0.82f, 0.95f);
        _oakDarkPbr = PbrMaterialFactory.Create("oak_planks", new Color("#754B2B"), 0.52f, 0.84f, 0.95f);
        _barkPbr = PbrMaterialFactory.Create("bark_wood", Colors.White, 0.72f, 0.92f, 1.05f);
    }

    private static void BuildTerracesAndCliffs(Node3D parent)
    {
        var grassMat = PbrMaterialFactory.Create("meadow_grass", new Color("#6CA848"), 0.16f, 0.90f, 0.78f);
        var upperGrassMat = PbrMaterialFactory.Create("meadow_grass", new Color("#79B552"), 0.16f, 0.89f, 0.78f);
        var goldenPlainMat = PbrMaterialFactory.Create("meadow_grass", new Color("#C9AB4C"), 0.16f, 0.90f, 0.70f);

        AddMatBox(parent, "ValleyBase", ExpandPos(0, -1.6f, 0), new Vector3(108 * Spread, 2.8f * ElevScale, 92 * Spread), _oakDarkPbr!);
        AddMatBox(parent, "LowerMeadow", ExpandPos(0, -0.15f, 0), new Vector3(104 * Spread, 0.3f * ElevScale, 88 * Spread), grassMat);

        // Upper Terrace (Eski Kaynak Houses & Sis Bahçeleri Ridge; ends at X=3.5 so WaterReservoir sits cleanly on lower ground)
        AddMatBox(parent, "UpperTerrace", ExpandPos(-8.5f, 0.6f, -8.8f), new Vector3(24.0f * Spread, 1.2f * ElevScale, 15.0f * Spread), upperGrassMat);
        BuildStoneRetainingWall(parent, ExpandPos(-20.5f, 0.6f, -1.3f), ExpandPos(3.5f, 0.6f, -1.3f), 24, 1.25f * ElevScale);
        BuildStoneRetainingWall(parent, ExpandPos(3.5f, 0.6f, -16.3f), ExpandPos(3.5f, 0.6f, -1.3f), 15, 1.25f * ElevScale);

        // Region 5: Zeytin Tepesi Ridge
        AddMatBox(parent, "ZeytinTepesiPlatform", ExpandPos(-25.5f, 0.45f, -16.5f), new Vector3(14.0f * Spread, 0.9f * ElevScale, 12.0f * Spread), upperGrassMat);
        BuildStoneRetainingWall(parent, ExpandPos(-32.5f, 0.45f, -10.5f), ExpandPos(-18.5f, 0.45f, -10.5f), 13, 0.92f * ElevScale);

        // Region 9: Vadi Konağı North Grand Terrace
        AddMatBox(parent, "VadiKonagiTerrace", ExpandPos(-9.5f, 0.7f, -24.0f), new Vector3(22.0f * Spread, 1.4f * ElevScale, 12.0f * Spread), upperGrassMat);
        BuildStoneRetainingWall(parent, ExpandPos(-20.5f, 0.7f, -18.0f), ExpandPos(1.5f, 0.7f, -18.0f), 21, 1.45f * ElevScale);

        // Region 2: Güneş Terasları South-East Sunny Terrace
        AddMatBox(parent, "GunesTeraslariPlatform", ExpandPos(17.5f, 0.38f, 12.0f), new Vector3(15.0f * Spread, 0.76f * ElevScale, 12.5f * Spread), upperGrassMat);
        BuildStoneRetainingWall(parent, ExpandPos(10.0f, 0.38f, 5.75f), ExpandPos(25.0f, 0.38f, 5.75f), 15, 0.8f * ElevScale);
        BuildStoneRetainingWall(parent, ExpandPos(10.0f, 0.38f, 5.75f), ExpandPos(10.0f, 0.38f, 18.25f), 13, 0.8f * ElevScale);

        // Region 8: Altın Tahıl Ovası
        AddMatBox(parent, "AltinOvasiPad", ExpandPos(16.5f, 0.02f, 25.0f), new Vector3(18.0f * Spread, 0.08f * ElevScale, 12.0f * Spread), goldenPlainMat);

        // Stone Staircases connecting Lower Courtyard to Upper Terrace
        for (var s = 0; s < 5; s++)
        {
            AddMatBox(parent, $"TerraceStep_{s}",
                ExpandPos(-3.0f, 0.12f + s * 0.22f, 0.0f - s * 0.42f),
                new Vector3(2.4f * ModelScale, 0.24f * ElevScale, 0.55f * Spread), _stonePbr!);
        }

        // Eastern Rocky Ridge (Windmill & Aqueduct East Cliff — cleanly clear of the river channel!)
        AddMatBox(parent, "EastRidge", ExpandPos(17.0f, 0.75f, -10.5f), new Vector3(14.5f * Spread, 1.5f * ElevScale, 14.5f * Spread), upperGrassMat);
        var eastCliffX = RiverCenterX(-10.8f) + 5.2f;
        AddMatBox(parent, "AqueductEastCliff", ExpandPos(eastCliffX, 1.35f, -11.0f), new Vector3(3.6f * Spread, 2.7f * ElevScale, 4.4f * Spread), _stonePbr!);
        AddMatBox(parent, "CliffTopGrass", ExpandPos(eastCliffX, 2.75f, -11.0f), new Vector3(3.7f * Spread, 0.24f * ElevScale, 4.5f * Spread), grassMat);
    }

    private static void BuildStoneRetainingWall(Node3D parent, Vector3 start, Vector3 end, int segments, float height)
    {
        var delta = end - start;
        var yaw = -Mathf.Atan2(delta.Z, delta.X);
        var segLen = delta.Length() / Math.Max(1, segments) + 0.32f;
        for (var i = 0; i <= segments; i++)
        {
            var t = i / (float)segments;
            var pos = start.Lerp(end, t);
            AddMatBox(parent, $"RetainWall_{i}_{pos.X:0}", pos, new Vector3(segLen, height, 0.55f * ModelScale), _stonePbr!, rotY: Mathf.RadToDeg(yaw));
        }
    }

    public static float RiverCenterX(float rawZ) =>
        6.8f + Mathf.Sin(rawZ * 0.14f) * 1.15f + Mathf.Cos(rawZ * 0.07f) * 0.45f;

    private static void BuildRiverAqueductAndBridge(Node3D parent, DioramaResult result)
    {
        var waterShaderMat = PbrMaterialFactory.CreateRiverWaterShader();
        waterShaderMat.SetShaderParameter("flow_speed", 0.78f);
        waterShaderMat.SetShaderParameter("wave_scale", 4.6f);
        waterShaderMat.SetShaderParameter("streak_strength", 0.62f);

        var waterfallShaderMat = PbrMaterialFactory.CreateRiverWaterShader();
        waterfallShaderMat.SetShaderParameter("flow_speed", 0.95f);
        waterfallShaderMat.SetShaderParameter("wave_scale", 3.6f);
        waterfallShaderMat.SetShaderParameter("streak_strength", 0.85f);
        waterfallShaderMat.SetShaderParameter("waterfall_mode", 1.0f);

        var sandBankMat = PbrMaterialFactory.Create("farm_soil", new Color("#B9A584"), 0.35f, 0.94f, 0.8f);

        // 1. Mountain Spring Origin at North end (Z = -24..-36)
        BuildSourceMountainAndCascade(parent, waterfallShaderMat, waterShaderMat);

        // 2. Organic curved riverbed + continuous shallow-to-deep directional stream ribbon
        var bankSt = new SurfaceTool();
        bankSt.Begin(Mesh.PrimitiveType.Triangles);
        var waterSt = new SurfaceTool();
        waterSt.Begin(Mesh.PrimitiveType.Triangles);

        const int segs = 44;
        const float zStart = -24.0f;
        const float zEnd = 33.0f;
        const float bankHalfW = 2.75f * Spread;
        const float waterHalfW = 2.02f * Spread;

        for (var i = 0; i < segs; i++)
        {
            var t0 = i / (float)segs;
            var t1 = (i + 1) / (float)segs;
            var z0 = Mathf.Lerp(zStart, zEnd, t0);
            var z1 = Mathf.Lerp(zStart, zEnd, t1);
            var x0 = RiverCenterX(z0) * Spread;
            var x1 = RiverCenterX(z1) * Spread;

            // Widen gracefully at the mountain plunge pool and southern outflow basin
            var poolScale0 = (z0 < -20.5f ? 1.0f + (-20.5f - z0) * 0.08f : (z0 > 28.5f ? 1.0f + (z0 - 28.5f) * 0.14f : 1.0f));
            var poolScale1 = (z1 < -20.5f ? 1.0f + (-20.5f - z1) * 0.08f : (z1 > 28.5f ? 1.0f + (z1 - 28.5f) * 0.14f : 1.0f));

            var bW0 = bankHalfW * poolScale0;
            var bW1 = bankHalfW * poolScale1;
            var wW0 = waterHalfW * poolScale0;
            var wW1 = waterHalfW * poolScale1;

            var bL0 = new Vector3(x0 - bW0, 0.04f, z0 * Spread);
            var bC0 = new Vector3(x0, -0.09f, z0 * Spread);
            var bR0 = new Vector3(x0 + bW0, 0.04f, z0 * Spread);
            var bL1 = new Vector3(x1 - bW1, 0.04f, z1 * Spread);
            var bC1 = new Vector3(x1, -0.09f, z1 * Spread);
            var bR1 = new Vector3(x1 + bW1, 0.04f, z1 * Spread);

            bankSt.SetUV(new Vector2(0.0f, t0 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bL0);
            bankSt.SetUV(new Vector2(0.5f, t0 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bC0);
            bankSt.SetUV(new Vector2(0.5f, t1 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bC1);
            bankSt.SetUV(new Vector2(0.0f, t0 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bL0);
            bankSt.SetUV(new Vector2(0.5f, t1 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bC1);
            bankSt.SetUV(new Vector2(0.0f, t1 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bL1);

            bankSt.SetUV(new Vector2(0.5f, t0 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bC0);
            bankSt.SetUV(new Vector2(1.0f, t0 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bR0);
            bankSt.SetUV(new Vector2(1.0f, t1 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bR1);
            bankSt.SetUV(new Vector2(0.5f, t0 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bC0);
            bankSt.SetUV(new Vector2(1.0f, t1 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bR1);
            bankSt.SetUV(new Vector2(0.5f, t1 * 7f)); bankSt.SetNormal(Vector3.Up); bankSt.AddVertex(bC1);

            var wL0 = new Vector3(x0 - wW0, 0.09f, z0 * Spread);
            var wR0 = new Vector3(x0 + wW0, 0.09f, z0 * Spread);
            var wL1 = new Vector3(x1 - wW1, 0.09f, z1 * Spread);
            var wR1 = new Vector3(x1 + wW1, 0.09f, z1 * Spread);

            waterSt.SetUV(new Vector2(0, t0 * 5.2f)); waterSt.SetNormal(Vector3.Up); waterSt.AddVertex(wL0);
            waterSt.SetUV(new Vector2(1, t0 * 5.2f)); waterSt.SetNormal(Vector3.Up); waterSt.AddVertex(wR0);
            waterSt.SetUV(new Vector2(1, t1 * 5.2f)); waterSt.SetNormal(Vector3.Up); waterSt.AddVertex(wR1);
            waterSt.SetUV(new Vector2(0, t0 * 5.2f)); waterSt.SetNormal(Vector3.Up); waterSt.AddVertex(wL0);
            waterSt.SetUV(new Vector2(1, t1 * 5.2f)); waterSt.SetNormal(Vector3.Up); waterSt.AddVertex(wR1);
            waterSt.SetUV(new Vector2(0, t1 * 5.2f)); waterSt.SetNormal(Vector3.Up); waterSt.AddVertex(wL1);
        }

        parent.AddChild(new MeshInstance3D { Name = "RiverBankBed", Mesh = bankSt.Commit(), MaterialOverride = sandBankMat });
        parent.AddChild(new MeshInstance3D { Name = "WindingStream", Mesh = waterSt.Commit(), MaterialOverride = waterShaderMat });

        // 3. Continuous realistic shore stones, mossy boulders & reeds along BOTH riverbanks (strictly outside water channel)
        var rng = new Random(42);
        for (var rz = -22.5f; rz <= 31.5f; rz += 1.95f)
        {
            var rx = RiverCenterX(rz);
            var poolW = (rz < -20.5f ? 1.0f + (-20.5f - rz) * 0.08f : (rz > 28.5f ? 1.0f + (rz - 28.5f) * 0.14f : 1.0f));
            var bankOffset = 3.35f * poolW;

            foreach (var sideSign in new[] { -1f, 1f })
            {
                // Keep bridge approaches, pier deck, mill wheel, waterfall splash, reservoir, and canal junction cleanly unobstructed
                if (Math.Abs(rz - 3.2f) < 2.4f || Math.Abs(rz - 11.2f) < 2.2f || Math.Abs(rz - 18.8f) < 2.2f || Math.Abs(rz + 9.6f) < 2.2f)
                    continue;
                if (sideSign < 0 && (Math.Abs(rz - 7.2f) < 2.2f || Math.Abs(rz + 3.2f) < 2.1f || Math.Abs(rz + 7.2f) < 2.2f))
                    continue;

                var jitterX = (float)(rng.NextDouble() - 0.5) * 0.22f;
                var stonePos = ExpandPos(rx + sideSign * bankOffset + jitterX, 0.03f, rz + (float)(rng.NextDouble() - 0.5) * 0.35f);
                var pick = rng.Next(0, 3);
                if (pick == 0)
                    GlbHelper.Spawn(parent, "res://assets/models/realistic/rock_moss_set_01/rock_moss_set_01.gltf", stonePos, Vector3.One * (0.32f + (float)rng.NextDouble() * 0.18f) * ModelScale, rotYDeg: (float)rng.Next(0, 360));
                else if (pick == 1)
                    GlbHelper.Spawn(parent, "res://assets/models/realistic/namaqualand_stones_01/namaqualand_stones_01.gltf", stonePos, Vector3.One * (0.58f + (float)rng.NextDouble() * 0.26f) * ModelScale, rotYDeg: (float)rng.Next(0, 360));
                else
                    GlbHelper.Spawn(parent, "res://assets/models/realistic/boulder_01/boulder_01.gltf", stonePos, Vector3.One * (0.28f + (float)rng.NextDouble() * 0.16f) * ModelScale, rotYDeg: (float)rng.Next(0, 360));

                if (rng.Next(0, 2) == 0)
                {
                    var reedPos = ExpandPos(rx + sideSign * (bankOffset - 0.55f), 0.04f, rz + 0.55f);
                    var reed = GlbHelper.Spawn(parent, "res://assets/models/realistic/fern_02/fern_02.gltf", reedPos, Vector3.One * (0.68f * ModelScale), rotYDeg: (float)rng.Next(0, 360));
                    if (reed is not null) GlbHelper.ApplyWindSway(reed, 0.05f, leavesOnly: false);
                }
            }
        }

        // Southern rocky outflow rim framing where the stream leaves the valley
        var outX = RiverCenterX(33.0f);
        for (var k = -2; k <= 2; k++)
        {
            if (Math.Abs(k) <= 1) continue;
            GlbHelper.Spawn(parent, "res://assets/models/realistic/rock_moss_set_01/rock_moss_set_01.gltf",
                ExpandPos(outX + k * 2.1f, 0.05f, 33.2f), Vector3.One * (1.1f * ModelScale), rotYDeg: k * 48f);
        }

        // Wooden River Pier / Dock + moored boat aligned to river curve + bait & bucket
        var pierZ = 7.2f;
        var pierX = RiverCenterX(pierZ) - 1.95f;
        var pierWorld = ExpandPos(pierX + 0.45f, 0.2f, pierZ);
        var pier = new Node3D { Name = "RiverPier", Position = ExpandPos(pierX, 0.02f, pierZ), Scale = Vector3.One * ModelScale };
        parent.AddChild(pier);
        AddMatBox(pier, "PierDeck", new Vector3(0.45f, 0.24f, 0), new Vector3(1.55f, 0.1f, 1.25f), _oakPbr!);
        foreach (var px in new[] { -0.15f, 1.05f })
            foreach (var pz in new[] { -0.48f, 0.48f })
                AddMatBox(pier, $"PierPost_{px}_{pz}", new Vector3(px, 0.16f, pz), new Vector3(0.12f, 0.48f, 0.12f), _oakDarkPbr!);
        // Bucket & bait box beside angler on river pier
        GlbHelper.Spawn(pier, "res://assets/models/realistic/wooden_bucket_01/wooden_bucket_01.gltf", new Vector3(0.82f, 0.29f, -0.34f), Vector3.One * 0.72f);
        pier.AddChild(new MeshInstance3D { Name = "PierBucketWater", Position = new Vector3(0.82f, 0.50f, -0.34f), Mesh = new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.10f, Height = 0.03f, RadialSegments = 12 }, MaterialOverride = PbrMaterialFactory.CreateWater(RiverBlue, 0.92f) });
        GlbHelper.Spawn(pier, "res://assets/models/realistic/wooden_crate_01/wooden_crate_01.gltf", new Vector3(0.82f, 0.29f, 0.34f), Vector3.One * 0.42f);
        RegisterActionSpot(parent, result, "pier", "Ahşap İskele", pierWorld, 3.8f, 3.2f, "🎣 Balık", new Color("#7EE8FA"));

        result.PierDockEyePos = pierWorld + new Vector3(0.8f, 2.35f, 0.0f);
        result.PierLookTarget = ExpandPos(RiverCenterX(pierZ) + 1.8f, 0.35f, pierZ + 1.2f);
        result.PierWaterSurfaceCenter = ExpandPos(RiverCenterX(pierZ) + 0.5f, 0.12f, pierZ + 0.6f);
        result.PierWaterSurfaceY = 0.12f;

        var boatPos = ExpandPos(RiverCenterX(7.2f) - 0.15f, 0.14f, 7.8f);
        var boat = new Node3D { Name = "RiverBoat", Position = boatPos, RotationDegrees = new Vector3(0, 14, 0), Scale = Vector3.One * ModelScale };
        parent.AddChild(boat);
        AddMatBox(boat, "Hull", Vector3.Zero, new Vector3(0.88f, 0.25f, 1.85f), _oakPbr!);
        AddMatBox(boat, "Seat", new Vector3(0, 0.12f, 0), new Vector3(0.75f, 0.08f, 0.35f), _oakDarkPbr!);
        result.RiverBoatNode = boat;
        result.RiverBoatBasePos = boatPos;

        BuildArchedTimberBridge(parent, "SouthBridgeA", 11.2f, 4.9f, 2.15f);
        BuildArchedTimberBridge(parent, "SouthBridgeB", 18.8f, 4.9f, 2.15f);

        // Arched Stone Aqueduct crossing cleanly from EastCliff to West basin (water flows East -> West along X)
        var aq = new Node3D { Name = "Aqueduct", Position = ExpandPos(RiverCenterX(-10.6f) + 0.4f, 0, -10.6f), Scale = new Vector3(Spread, ElevScale, ModelScale) };
        parent.AddChild(aq);
        AddMatBox(aq, "AqueductDeck", new Vector3(0, 2.4f, 0), new Vector3(9.4f, 0.35f, 1.0f), _stonePbr!);
        var aqWaterSt = new SurfaceTool();
        aqWaterSt.Begin(Mesh.PrimitiveType.Triangles);
        aqWaterSt.SetUV(new Vector2(0, 0)); aqWaterSt.SetNormal(Vector3.Up); aqWaterSt.AddVertex(new Vector3(4.7f, 2.66f, -0.275f));
        aqWaterSt.SetUV(new Vector2(1, 0)); aqWaterSt.SetNormal(Vector3.Up); aqWaterSt.AddVertex(new Vector3(4.7f, 2.66f, 0.275f));
        aqWaterSt.SetUV(new Vector2(1, 2.4f)); aqWaterSt.SetNormal(Vector3.Up); aqWaterSt.AddVertex(new Vector3(-4.7f, 2.66f, 0.275f));
        aqWaterSt.SetUV(new Vector2(0, 0)); aqWaterSt.SetNormal(Vector3.Up); aqWaterSt.AddVertex(new Vector3(4.7f, 2.66f, -0.275f));
        aqWaterSt.SetUV(new Vector2(1, 2.4f)); aqWaterSt.SetNormal(Vector3.Up); aqWaterSt.AddVertex(new Vector3(-4.7f, 2.66f, 0.275f));
        aqWaterSt.SetUV(new Vector2(0, 2.4f)); aqWaterSt.SetNormal(Vector3.Up); aqWaterSt.AddVertex(new Vector3(-4.7f, 2.66f, -0.275f));
        aq.AddChild(new MeshInstance3D { Name = "AqueductChannel", Mesh = aqWaterSt.Commit(), MaterialOverride = waterShaderMat });
        foreach (var px in new[] { -3.8f, 3.8f })
            AddMatBox(aq, $"AqueductPier_{px}", new Vector3(px, 1.2f, 0), new Vector3(0.88f, 2.4f, 0.95f), _stonePbr!);

        // Side waterfall spillway pouring cleanly from Aqueduct midpoint down into the river (along east bank edge)
        var spillX = RiverCenterX(-10.2f);
        var spillSt = new SurfaceTool();
        spillSt.Begin(Mesh.PrimitiveType.Triangles);
        spillSt.SetUV(new Vector2(0, 0)); spillSt.SetNormal(Vector3.Back); spillSt.AddVertex(new Vector3(-0.6f, 2.55f, 0.0f));
        spillSt.SetUV(new Vector2(1, 0)); spillSt.SetNormal(Vector3.Back); spillSt.AddVertex(new Vector3(0.6f, 2.55f, 0.0f));
        spillSt.SetUV(new Vector2(1, 1.2f)); spillSt.SetNormal(Vector3.Back); spillSt.AddVertex(new Vector3(0.75f, 0.08f, 0.85f));
        spillSt.SetUV(new Vector2(0, 0)); spillSt.SetNormal(Vector3.Back); spillSt.AddVertex(new Vector3(-0.6f, 2.55f, 0.0f));
        spillSt.SetUV(new Vector2(1, 1.2f)); spillSt.SetNormal(Vector3.Back); spillSt.AddVertex(new Vector3(0.75f, 0.08f, 0.85f));
        spillSt.SetUV(new Vector2(0, 1.2f)); spillSt.SetNormal(Vector3.Back); spillSt.AddVertex(new Vector3(-0.75f, 0.08f, 0.85f));
        parent.AddChild(new MeshInstance3D
        {
            Name = "WaterfallCascade",
            Position = ExpandPos(spillX + 0.55f, 0.0f, -10.1f),
            Scale = new Vector3(Spread, ElevScale, ModelScale),
            Mesh = spillSt.Commit(),
            MaterialOverride = waterfallShaderMat
        });
        result.WaterfallFoam = AddBox(parent, "WaterfallFoam", ExpandPos(spillX + 0.55f, 0.12f, -9.2f), new Vector3(2.2f * Spread, 0.12f, 1.15f * ModelScale), RiverFoam, roughness: 0.4f);

        // Waterfall mist & foam GPUParticles3D
        parent.AddChild(new GpuParticles3D
        {
            Name = "WaterfallMist",
            Position = ExpandPos(spillX + 0.55f, 0.35f, -9.1f),
            Amount = 26,
            Lifetime = 1.4f,
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = new Vector3(1.8f, 0.2f, 0.5f),
                Direction = new Vector3(0, 1, 0.35f),
                Spread = 38f,
                InitialVelocityMin = 0.8f,
                InitialVelocityMax = 1.8f,
                Gravity = new Vector3(0, -1.2f, 0),
                ScaleMin = 0.25f,
                ScaleMax = 0.55f,
                Color = new Color(0.92f, 0.98f, 1.0f, 0.55f)
            },
            DrawPass1 = new SphereMesh { Radius = 0.22f, Height = 0.44f, RadialSegments = 8, Rings = 4, Material = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.99f, 1.0f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha } }
        });

        // Central Arched Oak & Stone Bridge
        BuildArchedTimberBridge(parent, "CentralBridge", 3.2f, 5.2f, 2.45f);
    }

    private static void BuildSourceMountainAndCascade(Node3D parent, ShaderMaterial waterfallShaderMat, ShaderMaterial waterShaderMat)
    {
        // Make sure double-sided waterfall ribbons render cleanly from every angle
        waterfallShaderMat.Shader = GD.Load<Shader>("res://shaders/river_water.gdshader");
        var mtnX = RiverCenterX(-24.0f);
        var mtnPos = ExpandPos(mtnX, 0.0f, -30.0f);
        var mtn = new Node3D { Name = "SourceMountain", Position = mtnPos, Scale = Vector3.One * ModelScale };
        parent.AddChild(mtn);

        var rockDarkMat = PbrMaterialFactory.Create("stone_wall", new Color("#6A6864"), 0.22f, 0.95f, 1.15f);
        var rockMidMat = PbrMaterialFactory.Create("stone_wall", new Color("#817E75"), 0.24f, 0.93f, 1.05f);
        var rockLightMat = PbrMaterialFactory.Create("stone_wall", new Color("#979388"), 0.25f, 0.92f, 0.95f);
        var alpineGrassMat = PbrMaterialFactory.Create("meadow_grass", new Color("#4F7E3D"), 0.14f, 0.92f, 0.6f);

        // Sculpted rocky mountain ridges BEHIND the cascade so the waterfall flows cleanly down the FRONT face!
        mtn.AddChild(new MeshInstance3D { Name = "PeakBackCenter", Position = new Vector3(0.0f, 5.4f, -6.2f), Mesh = new CylinderMesh { TopRadius = 2.6f, BottomRadius = 9.0f, Height = 11.2f, RadialSegments = 9 }, MaterialOverride = rockDarkMat });
        mtn.AddChild(new MeshInstance3D { Name = "SnowCapPeak", Position = new Vector3(0.0f, 9.8f, -6.2f), Mesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 3.2f, Height = 2.2f, RadialSegments = 9 }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#EDF3F8"), Roughness = 0.85f } });

        // Flanking rugged cliffs forming a dramatic canyon gorge framing the waterfall
        mtn.AddChild(new MeshInstance3D { Name = "LeftCliffWall", Position = new Vector3(-6.6f, 3.6f, 0.2f), Mesh = new CylinderMesh { TopRadius = 2.2f, BottomRadius = 5.2f, Height = 7.4f, RadialSegments = 8 }, MaterialOverride = rockMidMat });
        mtn.AddChild(new MeshInstance3D { Name = "RightCliffWall", Position = new Vector3(6.8f, 3.8f, 0.0f), Mesh = new CylinderMesh { TopRadius = 2.4f, BottomRadius = 5.4f, Height = 7.8f, RadialSegments = 8 }, MaterialOverride = rockDarkMat });

        // Stepped waterfall rock ledges pulled cleanly BACK behind each drop
        mtn.AddChild(new MeshInstance3D { Name = "UpperSpringLedge", Position = new Vector3(0.0f, 2.75f, -0.6f), Mesh = new BoxMesh { Size = new Vector3(7.2f, 5.5f, 3.2f) }, MaterialOverride = rockLightMat });
        mtn.AddChild(new MeshInstance3D { Name = "MidCascadeLedge", Position = new Vector3(0.0f, 1.45f, 2.0f), Mesh = new BoxMesh { Size = new Vector3(6.8f, 2.9f, 2.8f) }, MaterialOverride = rockMidMat });

        // Mossy alpine shoulders & pine trees standing visibly on top of the flanking ledges
        mtn.AddChild(new MeshInstance3D { Name = "ShoulderGrassL", Position = new Vector3(-6.6f, 7.2f, 0.2f), Scale = new Vector3(1.1f, 0.25f, 1.0f), Mesh = new CylinderMesh { TopRadius = 2.1f, BottomRadius = 2.4f, Height = 1.4f, RadialSegments = 10 }, MaterialOverride = alpineGrassMat });
        mtn.AddChild(new MeshInstance3D { Name = "ShoulderGrassR", Position = new Vector3(6.8f, 7.6f, 0.0f), Scale = new Vector3(1.1f, 0.25f, 1.0f), Mesh = new CylinderMesh { TopRadius = 2.2f, BottomRadius = 2.5f, Height = 1.4f, RadialSegments = 10 }, MaterialOverride = alpineGrassMat });
        BuildOrganicTree(mtn, "MtnPine1", new Vector3(-6.2f, 7.3f, 0.4f), "pine", 0.62f, 20f);
        BuildOrganicTree(mtn, "MtnPine2", new Vector3(-7.6f, 7.1f, -0.6f), "pine", 0.52f, 110f);
        BuildOrganicTree(mtn, "MtnPine3", new Vector3(6.4f, 7.7f, 0.2f), "pine", 0.64f, 200f);
        BuildOrganicTree(mtn, "MtnPine4", new Vector3(7.9f, 7.4f, -0.5f), "pine", 0.52f, 75f);

        // Realistic rock clusters flanking the canyon mouth & waterfall ledges
        GlbHelper.Spawn(mtn, "res://assets/models/realistic/rock_moss_set_01/rock_moss_set_01.gltf", new Vector3(-3.8f, 0.15f, 4.9f), Vector3.One * 0.72f, rotYDeg: 25f);
        GlbHelper.Spawn(mtn, "res://assets/models/realistic/rock_moss_set_01/rock_moss_set_01.gltf", new Vector3(3.9f, 0.15f, 4.8f), Vector3.One * 0.74f, rotYDeg: 155f);
        GlbHelper.Spawn(mtn, "res://assets/models/realistic/boulder_01/boulder_01.gltf", new Vector3(-3.0f, 2.95f, 2.5f), Vector3.One * 0.52f, rotYDeg: 40f);
        GlbHelper.Spawn(mtn, "res://assets/models/realistic/boulder_01/boulder_01.gltf", new Vector3(3.0f, 2.95f, 2.4f), Vector3.One * 0.54f, rotYDeg: 130f);

        // Elevated alpine spring pool (Y=5.55) + mid pool (Y=2.95) cleanly visible above rock shelves
        mtn.AddChild(new MeshInstance3D { Name = "MountainSpringPool", Position = new Vector3(0.0f, 5.56f, 0.25f), Mesh = new BoxMesh { Size = new Vector3(3.4f, 0.14f, 2.8f) }, MaterialOverride = waterShaderMat });
        mtn.AddChild(new MeshInstance3D { Name = "MidSpringPool", Position = new Vector3(0.0f, 2.96f, 2.15f), Mesh = new BoxMesh { Size = new Vector3(4.2f, 0.14f, 2.7f) }, MaterialOverride = waterShaderMat });

        // Upper cascade (5.56 -> 2.96, pulled cleanly forward in front of UpperSpringLedge & flanking cliffs)
        AddWaterfallRibbon(mtn, "MountainCascadeUpper", new Vector3(-1.25f, 5.58f, 1.55f), new Vector3(1.25f, 5.58f, 1.55f), new Vector3(-1.45f, 2.98f, 2.38f), new Vector3(1.45f, 2.98f, 2.38f), waterfallShaderMat);
        // Lower cascade (2.96 -> 0.08, strictly in FRONT of MidCascadeLedge Z=3.42 -> 6.85 directly into WindingStream head!)
        AddWaterfallRibbon(mtn, "MountainCascadeLower", new Vector3(-1.75f, 2.98f, 3.42f), new Vector3(1.75f, 2.98f, 3.42f), new Vector3(-2.45f, 0.09f, 6.85f), new Vector3(2.45f, 0.09f, 6.85f), waterfallShaderMat);

        // Foamy plunge pool & mist particles right where the cascade hits WindingStream
        AddBox(mtn, "MidSplashFoam", new Vector3(0.0f, 3.04f, 1.98f), new Vector3(3.5f, 0.10f, 0.72f), RiverFoam, roughness: 0.42f);
        AddBox(mtn, "SpringPlungeFoam", new Vector3(0.0f, 0.12f, 6.95f), new Vector3(4.8f, 0.10f, 1.35f), RiverFoam, roughness: 0.42f);
        mtn.AddChild(new GpuParticles3D
        {
            Name = "SpringMist",
            Position = new Vector3(0.0f, 0.48f, 6.85f),
            Amount = 36,
            Lifetime = 1.6f,
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = new Vector3(2.2f, 0.25f, 0.6f),
                Direction = new Vector3(0, 1, 0.4f),
                Spread = 42f,
                InitialVelocityMin = 0.7f,
                InitialVelocityMax = 1.7f,
                Gravity = new Vector3(0, -1.0f, 0),
                ScaleMin = 0.22f,
                ScaleMax = 0.50f,
                Color = new Color(0.92f, 0.98f, 1.0f, 0.52f)
            },
            DrawPass1 = new SphereMesh { Radius = 0.20f, Height = 0.40f, RadialSegments = 8, Rings = 4, Material = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.99f, 1.0f, 0.46f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha } }
        });
    }

    private static void AddWaterfallRibbon(Node3D parent, string name, Vector3 topL, Vector3 topR, Vector3 botL, Vector3 botR, Material mat)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var normal = (topR - topL).Cross(botL - topL).Normalized();
        if (normal.Y < 0) normal = -normal;
        st.SetUV(new Vector2(0, 0)); st.SetNormal(normal); st.AddVertex(topL);
        st.SetUV(new Vector2(1, 0)); st.SetNormal(normal); st.AddVertex(topR);
        st.SetUV(new Vector2(1, 1.6f)); st.SetNormal(normal); st.AddVertex(botR);
        st.SetUV(new Vector2(0, 0)); st.SetNormal(normal); st.AddVertex(topL);
        st.SetUV(new Vector2(1, 1.6f)); st.SetNormal(normal); st.AddVertex(botR);
        st.SetUV(new Vector2(0, 1.6f)); st.SetNormal(normal); st.AddVertex(botL);
        parent.AddChild(new MeshInstance3D { Name = name, Mesh = st.Commit(), MaterialOverride = mat });
    }

    private static void BuildArchedTimberBridge(Node3D parent, string name, float rawZ, float spanWidth, float deckWidth)
    {
        var cx = RiverCenterX(rawZ);
        var dx = RiverCenterX(rawZ + 0.5f) - RiverCenterX(rawZ - 0.5f);
        var yawDeg = -Mathf.RadToDeg(Mathf.Atan2(dx, 1.0f));
        var bridge = new Node3D
        {
            Name = name,
            Position = ExpandPos(cx, 0, rawZ),
            RotationDegrees = new Vector3(0, yawDeg, 0),
            Scale = new Vector3(Spread, ElevScale, ModelScale)
        };
        parent.AddChild(bridge);

        var halfSpan = spanWidth * 0.5f;
        // Stone bank abutments & smooth approach ramps
        foreach (var sideSign in new[] { -1f, 1f })
        {
            AddMatBox(bridge, $"Abutment_{sideSign:0}", new Vector3(sideSign * (halfSpan + 0.15f), 0.16f, 0), new Vector3(0.75f, 0.34f, deckWidth + 0.35f), _stonePbr!);
            AddMatBox(bridge, $"ApproachRamp_{sideSign:0}", new Vector3(sideSign * (halfSpan + 0.62f), 0.08f, 0), new Vector3(0.68f, 0.18f, deckWidth + 0.15f), _stonePbr!, rotZ: sideSign * 14f);
            AddMatBox(bridge, $"BollardL_{sideSign:0}", new Vector3(sideSign * (halfSpan + 0.3f), 0.42f, -deckWidth * 0.52f), new Vector3(0.28f, 0.52f, 0.28f), _stonePbr!);
            AddMatBox(bridge, $"BollardR_{sideSign:0}", new Vector3(sideSign * (halfSpan + 0.3f), 0.42f, deckWidth * 0.52f), new Vector3(0.28f, 0.52f, 0.28f), _stonePbr!);
        }

        // Tightly fitted 11-plank arched timber deck with no gaps
        const int plankCount = 11;
        var plankStep = spanWidth / plankCount;
        float ArchY(float normX) => 0.26f + (1.0f - normX * normX) * 0.36f;

        for (var i = 0; i < plankCount; i++)
        {
            var t = (i + 0.5f) / plankCount;
            var px = Mathf.Lerp(-halfSpan, halfSpan, t);
            var normX = px / halfSpan;
            var py = ArchY(normX);
            var slopeDeg = Mathf.RadToDeg(Mathf.Atan((-2.0f * normX * 0.36f) / halfSpan));
            AddMatBox(bridge, $"DeckPlank_{i}", new Vector3(px, py, 0), new Vector3(plankStep + 0.05f, 0.14f, deckWidth), _oakPbr!, rotZ: slopeDeg);
        }

        // Curved arch side-beams, posts, and segmented handrails
        var railZ = deckWidth * 0.46f;
        float[] postNorms = { -0.92f, -0.46f, 0.0f, 0.46f, 0.92f };
        foreach (var sz in new[] { -railZ, railZ })
        {
            for (var p = 0; p < postNorms.Length; p++)
            {
                var px = postNorms[p] * halfSpan;
                var py = ArchY(postNorms[p]);
                AddMatBox(bridge, $"Post_{p}_{sz:0.0}", new Vector3(px, py + 0.34f, sz), new Vector3(0.14f, 0.68f, 0.14f), _oakDarkPbr!);
                if (p < postNorms.Length - 1)
                {
                    var nx = postNorms[p + 1] * halfSpan;
                    var ny = ArchY(postNorms[p + 1]);
                    var midX = (px + nx) * 0.5f;
                    var midY = (py + ny) * 0.5f + 0.64f;
                    var segLen = Mathf.Sqrt((nx - px) * (nx - px) + (ny - py) * (ny - py)) + 0.06f;
                    var segRot = Mathf.RadToDeg(Mathf.Atan2(ny - py, nx - px));
                    AddMatBox(bridge, $"Rail_{p}_{sz:0.0}", new Vector3(midX, midY, sz), new Vector3(segLen, 0.09f, 0.11f), _oakDarkPbr!, rotZ: segRot);
                    AddMatBox(bridge, $"MidRail_{p}_{sz:0.0}", new Vector3(midX, midY - 0.28f, sz), new Vector3(segLen, 0.06f, 0.08f), _oakPbr!, rotZ: segRot);
                }
            }
        }
    }

    private static void BuildCobblestonePaths(Node3D parent)
    {
        var pathPoints = new[]
        {
            new Vector3(-3.0f, 0.02f, 1.2f), new Vector3(-2.6f, 0.02f, 2.4f),
            new Vector3(-1.2f, 0.02f, 2.6f), new Vector3(0.4f, 0.02f, 2.6f),
            new Vector3(2.0f, 0.02f, 2.8f),  new Vector3(4.5f, 0.02f, 3.0f),
            new Vector3(9.4f, 0.02f, 3.2f),  new Vector3(11.0f, 0.02f, 3.5f),
            new Vector3(-5.0f, 0.02f, 2.6f), new Vector3(-6.8f, 0.02f, 2.6f),
            new Vector3(-11.8f, 0.02f, 4.0f), new Vector3(-17.4f, 0.02f, 4.2f),
            new Vector3(-11.2f, 0.02f, 6.8f), new Vector3(-11.0f, 0.02f, 11.4f),
            new Vector3(-9.8f, 0.02f, 15.8f), new Vector3(12.2f, 0.02f, 5.2f),
            new Vector3(12.8f, 0.76f, 6.8f), new Vector3(4.6f, 0.02f, -1.2f),
            new Vector3(4.6f, 0.02f, -4.8f)
        };
        for (var i = 0; i < pathPoints.Length; i++)
        {
            parent.AddChild(new MeshInstance3D
            {
                Name = $"CobbleStone_{i}",
                Position = ExpandPos(pathPoints[i]),
                Mesh = new CylinderMesh { TopRadius = 0.52f * ModelScale, BottomRadius = 0.56f * ModelScale, Height = 0.12f, RadialSegments = 18 },
                MaterialOverride = _stonePbr
            });
        }
    }

    private static void BuildDetailedFarmhouse(Node3D parent, Vector3 origin, DioramaResult result)
    {
        var house = new Node3D { Name = "Farmhouse", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(house);

        AddMatBox(house, "Foundation", new Vector3(0, 0.22f, 0), new Vector3(5.2f, 0.44f, 4.3f), _stonePbr!);
        AddMatBox(house, "Walls", new Vector3(0, 1.4f, 0), new Vector3(4.7f, 2.0f, 3.85f), _plasterPbr!);

        foreach (var sx in new[] { -2.32f, 0f, 2.32f })
            foreach (var sz in new[] { -1.9f, 1.9f })
                AddMatBox(house, $"Post_{sx}_{sz}", new Vector3(sx, 1.4f, sz), new Vector3(0.18f, 2.02f, 0.18f), _oakPbr!);
        AddMatBox(house, "MidBeamF", new Vector3(0, 1.48f, 1.95f), new Vector3(4.8f, 0.16f, 0.1f), _oakPbr!);
        AddMatBox(house, "MidBeamB", new Vector3(0, 1.48f, -1.95f), new Vector3(4.8f, 0.16f, 0.1f), _oakPbr!);

        AddMatBox(house, "BalconyDeck", new Vector3(0, 1.42f, 2.42f), new Vector3(4.3f, 0.14f, 0.92f), _oakPbr!);
        AddMatBox(house, "BalconyRail", new Vector3(0, 1.82f, 2.82f), new Vector3(4.3f, 0.1f, 0.1f), _oakDarkPbr!);
        foreach (var bx in new[] { -1.9f, -0.95f, 0f, 0.95f, 1.9f })
            AddMatBox(house, $"BalconyPost_{bx}", new Vector3(bx, 1.62f, 2.82f), new Vector3(0.1f, 0.45f, 0.1f), _oakDarkPbr!);

        result.FarmhouseRoofMatA = PbrMaterialFactory.Create("clay_roof", Terracotta, 0.48f, 0.78f, 1.1f);
        result.FarmhouseRoofMatB = PbrMaterialFactory.Create("clay_roof", TerracottaDark, 0.48f, 0.80f, 1.1f);
        AddGabledRoof(house, "FarmRoof", 2.38f, 4.7f, 3.85f, 1.18f, 0.38f, result.FarmhouseRoofMatA, result.FarmhouseRoofMatB, _plasterPbr!, ridgeAlongX: false);

        AddMatBox(house, "Chimney", new Vector3(1.45f, 3.35f, -1.0f), new Vector3(0.68f, 1.8f, 0.68f), _stonePbr!);
        var smoke = new Node3D { Name = "ChimneySmoke", Position = new Vector3(1.45f, 4.45f, -1.0f) };
        house.AddChild(smoke);
        result.ChimneySmokeGroup = smoke;
        AddSphere(smoke, "Puff1", new Vector3(0, 0, 0), 0.24f, new Color(0.95f, 0.94f, 0.92f));
        AddSphere(smoke, "Puff2", new Vector3(0.18f, 0.35f, -0.1f), 0.30f, new Color(0.95f, 0.94f, 0.92f));

        AddMatBox(house, "Door", new Vector3(0, 0.9f, 1.94f), new Vector3(0.88f, 1.45f, 0.12f), _oakDarkPbr!);
        AddEmissiveBox(house, "WinFrontL", new Vector3(-1.35f, 1.65f, 1.94f), new Vector3(0.65f, 0.65f, 0.1f), WindowGlow);
        AddEmissiveBox(house, "WinFrontR", new Vector3(1.35f, 1.65f, 1.94f), new Vector3(0.65f, 0.65f, 0.1f), WindowGlow);
        AddMatBox(house, "FrontStep", new Vector3(0, 0.12f, 2.38f), new Vector3(2.4f, 0.24f, 0.85f), _stonePbr!);

        GlbHelper.Spawn(house, "res://assets/models/realistic/planter_box_01/planter_box_01.gltf", new Vector3(-1.45f, 0.44f, 2.45f), Vector3.One * 0.65f);
        GlbHelper.Spawn(house, "res://assets/models/realistic/painted_wooden_bench/painted_wooden_bench.gltf", new Vector3(1.45f, 0.44f, 2.45f), Vector3.One * 0.72f);

        var lv2 = new Node3D { Name = "FarmhouseLv2", Visible = false };
        house.AddChild(lv2);
        AddMatBox(lv2, "SunroomWing", new Vector3(2.85f, 0.95f, 0.4f), new Vector3(1.6f, 1.55f, 2.5f), _plasterPbr!);
        AddMatBox(lv2, "SunroomRoof", new Vector3(2.85f, 1.85f, 0.4f), new Vector3(1.85f, 0.22f, 2.75f), _roofPbr!, rotZ: -18f);
        result.FarmhouseLv2Details = lv2;

        var lv3 = new Node3D { Name = "FarmhouseLv3", Visible = false };
        house.AddChild(lv3);
        AddMatBox(lv3, "ClockGable", new Vector3(0, 3.65f, 1.55f), new Vector3(1.25f, 0.95f, 0.95f), _plasterPbr!);
        AddEmissiveBox(lv3, "ManorLantern", new Vector3(0, 3.9f, 2.08f), new Vector3(0.32f, 0.32f, 0.08f), WindowGlow);
        result.FarmhouseLv3Details = lv3;
    }

    private static void BuildRusticCottage(Node3D parent, string name, Vector3 origin, Color roofTint, float rotYDeg = 0f, float scale = 1.0f, bool hasSideWing = false)
    {
        var cot = new Node3D { Name = name, Position = origin, RotationDegrees = new Vector3(0, rotYDeg, 0), Scale = Vector3.One * (ModelScale * scale) };
        parent.AddChild(cot);

        AddMatBox(cot, "StonePlinth", new Vector3(0, 0.18f, 0), new Vector3(3.5f, 0.36f, 2.9f), _stonePbr!);
        AddMatBox(cot, "Body", new Vector3(0, 1.08f, 0), new Vector3(3.15f, 1.44f, 2.55f), _plasterPbr!);

        // Timber corner posts & horizontal beam for crisp rustic framing
        foreach (var cx in new[] { -1.55f, 1.55f })
            foreach (var cz in new[] { -1.24f, 1.24f })
                AddMatBox(cot, $"Beam_{cx}_{cz}", new Vector3(cx, 1.08f, cz), new Vector3(0.14f, 1.46f, 0.14f), _oakDarkPbr!);

        // Closed Gable Ends (eliminates hollow triangular gaps under pitched roof!)
        foreach (var gx in new[] { -1.48f, 1.48f })
        {
            AddMatBox(cot, $"GableLow_{gx}", new Vector3(gx, 1.98f, 0), new Vector3(0.16f, 0.38f, 1.95f), _plasterPbr!);
            AddMatBox(cot, $"GableTop_{gx}", new Vector3(gx, 2.28f, 0), new Vector3(0.16f, 0.28f, 0.98f), _plasterPbr!);
        }

        // Front Stone Step + Covered Entrance Porch Canopy
        AddMatBox(cot, "PorchStep", new Vector3(0, 0.12f, 1.56f), new Vector3(1.35f, 0.22f, 0.58f), _stonePbr!);
        AddMatBox(cot, "PorchPostL", new Vector3(-0.56f, 0.85f, 1.65f), new Vector3(0.1f, 1.35f, 0.1f), _oakDarkPbr!);
        AddMatBox(cot, "PorchPostR", new Vector3(0.56f, 0.85f, 1.65f), new Vector3(0.1f, 1.35f, 0.1f), _oakDarkPbr!);

        var rMat = PbrMaterialFactory.Create("clay_roof", roofTint, 0.5f, 0.78f, 1.05f);
        AddMatBox(cot, "PorchAwning", new Vector3(0, 1.56f, 1.56f), new Vector3(1.42f, 0.11f, 0.72f), rMat, rotX: -20f);
        AddMatBox(cot, "RoofL", new Vector3(0, 2.08f, -0.74f), new Vector3(3.75f, 0.16f, 1.85f), rMat, rotX: 28f);
        AddMatBox(cot, "RoofR", new Vector3(0, 2.08f, 0.74f), new Vector3(3.75f, 0.16f, 1.85f), rMat, rotX: -28f);
        AddMatBox(cot, "Ridge", new Vector3(0, 2.52f, 0), new Vector3(3.8f, 0.16f, 0.22f), _oakDarkPbr!);

        // 2.4m scale door (1.20f local * 2.0 ModelScale = 2.40m)
        AddMatBox(cot, "Door", new Vector3(0, 0.88f, 1.29f), new Vector3(0.68f, 1.20f, 0.1f), _oakDarkPbr!);
        foreach (var wx in new[] { -0.96f, 0.96f })
        {
            AddEmissiveBox(cot, $"Win_{wx}", new Vector3(wx, 1.18f, 1.29f), new Vector3(0.46f, 0.46f, 0.08f), WindowGlow);
            AddMatBox(cot, $"ShutterL_{wx}", new Vector3(wx - 0.30f, 1.18f, 1.29f), new Vector3(0.12f, 0.48f, 0.08f), _oakPbr!);
            AddMatBox(cot, $"ShutterR_{wx}", new Vector3(wx + 0.30f, 1.18f, 1.29f), new Vector3(0.12f, 0.48f, 0.08f), _oakPbr!);
            AddMatBox(cot, $"Sill_{wx}", new Vector3(wx, 0.88f, 1.34f), new Vector3(0.64f, 0.09f, 0.16f), _oakDarkPbr!);
        }

        if (hasSideWing)
        {
            AddMatBox(cot, "WingBase", new Vector3(2.15f, 0.16f, -0.15f), new Vector3(1.5f, 0.32f, 2.1f), _stonePbr!);
            AddMatBox(cot, "WingWall", new Vector3(2.15f, 0.88f, -0.15f), new Vector3(1.35f, 1.12f, 1.85f), _plasterPbr!);
            AddMatBox(cot, "WingRoof", new Vector3(2.2f, 1.62f, -0.15f), new Vector3(1.65f, 0.14f, 2.15f), rMat, rotZ: -18f);
            AddEmissiveBox(cot, "WingWin", new Vector3(2.15f, 0.96f, 0.79f), new Vector3(0.42f, 0.42f, 0.08f), WindowGlow);
        }

        AddMatBox(cot, "Chimney", new Vector3(-1.02f, 2.45f, -0.55f), new Vector3(0.48f, 1.25f, 0.48f), _stonePbr!);
        GlbHelper.Spawn(cot, "res://assets/models/realistic/wooden_crate_01/wooden_crate_01.gltf", new Vector3(-1.85f, 0.0f, 0.9f), Vector3.One * 0.7f);
    }

    private static void BuildGrandValleyManor(Node3D parent, Vector3 origin)
    {
        var m = new Node3D { Name = "ValleyManor", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(m);
        AddMatBox(m, "Base", new Vector3(0, 0.3f, 0), new Vector3(7.4f, 0.6f, 4.8f), _stonePbr!);
        AddMatBox(m, "MainHall", new Vector3(0, 1.85f, 0), new Vector3(6.8f, 2.5f, 4.2f), _plasterPbr!);
        AddMatBox(m, "VerandaRoof", new Vector3(0, 1.75f, 2.55f), new Vector3(6.4f, 0.16f, 1.1f), _oakDarkPbr!);
        AddGabledRoof(m, "ManorRoof", 3.08f, 6.8f, 4.2f, 1.25f, 0.40f, _roofPbr!, _roofDarkPbr!, _plasterPbr!, ridgeAlongX: true);
        AddMatBox(m, "ManorTower", new Vector3(-2.6f, 2.8f, 0), new Vector3(2.2f, 3.6f, 2.2f), _stonePbr!);
        AddMatBox(m, "TowerCap", new Vector3(-2.6f, 4.85f, 0), new Vector3(2.5f, 0.55f, 2.5f), _roofPbr!);
        AddEmissiveBox(m, "HallGlow1", new Vector3(0.4f, 1.7f, 2.15f), new Vector3(0.9f, 1.1f, 0.08f), WindowGlow);
        AddEmissiveBox(m, "HallGlow2", new Vector3(2.0f, 1.7f, 2.15f), new Vector3(0.8f, 0.9f, 0.08f), WindowGlow);
    }

    private static void BuildScenicGazebo(Node3D parent, Vector3 origin)
    {
        var g = new Node3D { Name = "ScenicGazebo", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(g);
        g.AddChild(new MeshInstance3D { Position = new Vector3(0, 0.15f, 0), Mesh = new CylinderMesh { TopRadius = 1.9f, BottomRadius = 2.0f, Height = 0.3f, RadialSegments = 16 }, MaterialOverride = _stonePbr });
        for (var i = 0; i < 6; i++)
        {
            var a = i * Mathf.Pi / 3f;
            AddMatBox(g, $"Post_{i}", new Vector3(Mathf.Cos(a) * 1.45f, 1.15f, Mathf.Sin(a) * 1.45f), new Vector3(0.14f, 1.8f, 0.14f), _oakDarkPbr!);
        }
        g.AddChild(new MeshInstance3D { Position = new Vector3(0, 2.45f, 0), Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 2.1f, Height = 0.95f, RadialSegments = 16 }, MaterialOverride = _roofPbr });
        GlbHelper.Spawn(g, "res://assets/models/realistic/painted_wooden_bench/painted_wooden_bench.gltf", new Vector3(0, 0.3f, 0), Vector3.One * 0.8f);
    }

    private static void BuildGrainSilo(Node3D parent, Vector3 origin)
    {
        var silo = new Node3D { Name = "GrainSilo", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(silo);
        silo.AddChild(new MeshInstance3D { Position = new Vector3(0, 2.2f, 0), Mesh = new CylinderMesh { TopRadius = 1.35f, BottomRadius = 1.42f, Height = 4.4f, RadialSegments = 24 }, MaterialOverride = _stonePbr });
        silo.AddChild(new MeshInstance3D { Position = new Vector3(0, 4.95f, 0), Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 1.62f, Height = 1.25f, RadialSegments = 24 }, MaterialOverride = _roofPbr });
        AddMatBox(silo, "SiloDoor", new Vector3(0, 0.8f, 1.4f), new Vector3(0.75f, 1.35f, 0.15f), _oakDarkPbr!);
    }

    private static void BuildStoneBakery(Node3D parent, Vector3 origin)
    {
        var bakery = new Node3D { Name = "StoneBakery", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(bakery);

        AddMatBox(bakery, "Foundation", new Vector3(0, 0.2f, 0), new Vector3(3.6f, 0.4f, 3.1f), _stonePbr!);
        AddMatBox(bakery, "Walls", new Vector3(0, 1.25f, 0), new Vector3(3.2f, 1.7f, 2.7f), _plasterPbr!);

        foreach (var sx in new[] { -1.52f, 0f, 1.52f })
            AddMatBox(bakery, $"Post_{sx}", new Vector3(sx, 1.25f, 1.37f), new Vector3(0.16f, 1.75f, 0.12f), _oakPbr!);
        AddMatBox(bakery, "CrossBeam", new Vector3(0, 1.35f, 1.38f), new Vector3(3.2f, 0.14f, 0.1f), _oakPbr!);

        var tealRoofA = PbrMaterialFactory.Create("clay_roof", TealRoof, 0.5f, 0.78f, 1.05f);
        var tealRoofB = PbrMaterialFactory.Create("clay_roof", TealRoofDark, 0.5f, 0.80f, 1.05f);
        AddGabledRoof(bakery, "BakeryRoof", 2.08f, 3.2f, 2.7f, 0.98f, 0.34f, tealRoofA, tealRoofB, _plasterPbr!, ridgeAlongX: false);

        AddMatBox(bakery, "OvenChimney", new Vector3(1.65f, 2.1f, -0.35f), new Vector3(0.75f, 2.8f, 0.75f), _stonePbr!);
        AddMatBox(bakery, "OvenDome", new Vector3(1.95f, 0.85f, 0.1f), new Vector3(1.1f, 1.1f, 1.2f), _stonePbr!);
        AddEmissiveBox(bakery, "OvenFire", new Vector3(2.52f, 0.75f, 0.1f), new Vector3(0.1f, 0.45f, 0.55f), OvenEmber);

        AddMatBox(bakery, "BreadShelf", new Vector3(0.65f, 0.55f, 1.65f), new Vector3(0.95f, 0.8f, 0.45f), _oakPbr!);
        AddSphere(bakery, "BreadLoaf1", new Vector3(0.45f, 0.98f, 1.65f), 0.16f, new Color("#E09F3E"));
        AddSphere(bakery, "BreadLoaf2", new Vector3(0.85f, 0.98f, 1.65f), 0.16f, new Color("#E09F3E"));
        AddMatBox(bakery, "Door", new Vector3(-0.65f, 0.85f, 1.38f), new Vector3(0.75f, 1.25f, 0.1f), _oakDarkPbr!);
    }

    private static void BuildGlassGreenhouse(Node3D parent, Vector3 origin, string name = "Greenhouse")
    {
        var gh = new Node3D { Name = name, Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(gh);

        AddMatBox(gh, "StoneCurb", new Vector3(0, 0.22f, 0), new Vector3(3.8f, 0.44f, 2.7f), _stonePbr!);
        AddMatBox(gh, "InnerSoil", new Vector3(0, 0.48f, 0), new Vector3(3.2f, 0.16f, 2.1f), PbrMaterialFactory.Create("farm_soil", Colors.White, 0.8f));
        for (var gx = -1.1f; gx <= 1.15f; gx += 0.72f)
        {
            AddSphere(gh, $"GhBushA_{gx:0.0}", new Vector3(gx, 0.75f, -0.45f), 0.26f, ForestGreen);
            AddSphere(gh, $"GhBushB_{gx:0.0}", new Vector3(gx, 0.75f, 0.45f), 0.26f, MeadowGreen);
            AddSphere(gh, $"GhTomato_{gx:0.0}", new Vector3(gx + 0.12f, 0.82f, 0.52f), 0.08f, new Color("#F23224"));
        }

        var glassMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.74f, 0.91f, 0.95f, 0.30f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.05f,
            Metallic = 0.08f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        AddMatBox(gh, "GlassBody", new Vector3(0, 0.95f, 0), new Vector3(3.48f, 1.02f, 2.38f), glassMat);
        AddMatBox(gh, "GlassRoofL", new Vector3(0, 1.72f, -0.62f), new Vector3(3.52f, 0.05f, 1.38f), glassMat, rotX: 26f);
        AddMatBox(gh, "GlassRoofR", new Vector3(0, 1.72f, 0.62f), new Vector3(3.52f, 0.05f, 1.38f), glassMat, rotX: -26f);

        var frameColor = new Color("#3A4741");
        foreach (var rx in new[] { -1.75f, -0.58f, 0.58f, 1.75f })
        {
            AddBox(gh, $"PostF_{rx}", new Vector3(rx, 0.95f, 1.21f), new Vector3(0.07f, 1.02f, 0.07f), frameColor);
            AddBox(gh, $"PostB_{rx}", new Vector3(rx, 0.95f, -1.21f), new Vector3(0.07f, 1.02f, 0.07f), frameColor);
            var rL = AddBox(gh, $"RafterL_{rx}", new Vector3(rx, 1.74f, -0.62f), new Vector3(0.07f, 0.08f, 1.40f), frameColor);
            rL.RotationDegrees = new Vector3(26, 0, 0);
            var rR = AddBox(gh, $"RafterR_{rx}", new Vector3(rx, 1.74f, 0.62f), new Vector3(0.07f, 0.08f, 1.40f), frameColor);
            rR.RotationDegrees = new Vector3(-26, 0, 0);
        }
        AddBox(gh, "RidgeBeam", new Vector3(0, 2.04f, 0), new Vector3(3.58f, 0.09f, 0.09f), CopperMatte);
        AddMatBox(gh, "GableDoor", new Vector3(1.76f, 0.95f, 0), new Vector3(0.08f, 1.05f, 0.78f), _oakDarkPbr!);
        AddEmissiveBox(gh, "GreenhouseLamp", new Vector3(0, 1.75f, 0), new Vector3(0.24f, 0.16f, 0.24f), WindowGlow);
    }

    private static void BuildWarehouseBarn(Node3D parent, Vector3 origin)
    {
        var barn = new Node3D { Name = "WarehouseBarn", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(barn);

        var barnRedMat = PbrMaterialFactory.Create("oak_planks", new Color("#A63A2A"), 0.68f, 0.82f, 1.25f);
        var creamTrimMat = PbrMaterialFactory.Create("warm_plaster", new Color("#FAF1DF"), 0.5f, 0.82f, 0.5f);
        AddMatBox(barn, "Base", new Vector3(0, 0.18f, 0), new Vector3(4.2f, 0.36f, 3.4f), _stonePbr!);
        AddMatBox(barn, "Body", new Vector3(0, 1.28f, 0), new Vector3(3.8f, 1.9f, 3.0f), barnRedMat);
        // Classic white/cream barn corner trim & cross-braced double doors + hayloft window
        foreach (var bx in new[] { -1.91f, 1.91f })
            foreach (var bz in new[] { -1.51f, 1.51f })
                AddMatBox(barn, $"CornerTrim_{bx}_{bz}", new Vector3(bx, 1.28f, bz), new Vector3(0.14f, 1.92f, 0.14f), creamTrimMat);
        AddMatBox(barn, "DoubleDoor", new Vector3(1.92f, 0.98f, 0), new Vector3(0.1f, 1.45f, 1.38f), _oakDarkPbr!);
        AddMatBox(barn, "DoorFrameTop", new Vector3(1.96f, 1.72f, 0), new Vector3(0.12f, 0.12f, 1.52f), creamTrimMat);
        AddMatBox(barn, "DoorFrameL", new Vector3(1.96f, 0.98f, -0.70f), new Vector3(0.12f, 1.52f, 0.12f), creamTrimMat);
        AddMatBox(barn, "DoorFrameR", new Vector3(1.96f, 0.98f, 0.70f), new Vector3(0.12f, 1.52f, 0.12f), creamTrimMat);
        AddMatBox(barn, "DoorCrossL", new Vector3(1.98f, 0.98f, -0.34f), new Vector3(0.06f, 1.22f, 0.08f), creamTrimMat, rotX: 32f);
        AddMatBox(barn, "DoorCrossR", new Vector3(1.98f, 0.98f, 0.34f), new Vector3(0.06f, 1.22f, 0.08f), creamTrimMat, rotX: -32f);
        AddEmissiveBox(barn, "HayloftWin", new Vector3(1.94f, 2.38f, 0), new Vector3(0.08f, 0.42f, 0.56f), WindowGlow);
        AddMatBox(barn, "HayloftFrame", new Vector3(1.96f, 2.15f, 0), new Vector3(0.14f, 0.08f, 0.68f), creamTrimMat);
        var barnRoofMat = PbrMaterialFactory.Create("clay_roof", new Color("#6D442B"), 0.68f, 0.78f, 1.25f);
        AddGabledRoof(barn, "BarnRoof", 2.22f, 3.8f, 3.0f, 0.98f, 0.38f, barnRoofMat, _oakDarkPbr!, barnRedMat, ridgeAlongX: true);

        GlbHelper.Spawn(barn, "res://assets/models/realistic/wooden_barrels_01/wooden_barrels_01.gltf", new Vector3(2.4f, 0.0f, 1.15f), Vector3.One * 0.95f);
        GlbHelper.Spawn(barn, "res://assets/models/realistic/wooden_crate_01/wooden_crate_01.gltf", new Vector3(2.4f, 0.0f, -1.05f), Vector3.One * 0.85f);
        GlbHelper.Spawn(barn, "res://assets/models/realistic/shrub_02/shrub_02.gltf", new Vector3(-2.3f, 0.0f, 1.45f), Vector3.One * 0.65f, rotYDeg: 35f);
        GlbHelper.Spawn(barn, "res://assets/models/realistic/fern_02/fern_02.gltf", new Vector3(-1.2f, 0.0f, 1.85f), Vector3.One * 0.78f, rotYDeg: 110f);
    }

    private static void BuildMarketStall(Node3D parent, Vector3 origin, DioramaResult result)
    {
        var market = new Node3D { Name = "MarketStall", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(market);

        AddMatBox(market, "Platform", new Vector3(0, 0.08f, 0), new Vector3(4.4f, 0.16f, 3.4f), _stonePbr!);
        AddMatBox(market, "Counter", new Vector3(0, 0.62f, -0.7f), new Vector3(3.0f, 0.9f, 0.8f), _oakPbr!);
        AddMatBox(market, "PostL", new Vector3(-1.4f, 1.3f, -0.9f), new Vector3(0.14f, 2.2f, 0.14f), _oakDarkPbr!);
        AddMatBox(market, "PostR", new Vector3(1.4f, 1.3f, -0.9f), new Vector3(0.14f, 2.2f, 0.14f), _oakDarkPbr!);

        for (var i = 0; i < 6; i++)
        {
            var aw = AddBox(market, $"Stripe_{i}", new Vector3(-1.3f + i * 0.52f, 2.25f, -0.3f), new Vector3(0.52f, 0.14f, 1.85f), i % 2 == 0 ? Terracotta : WarmCream);
            aw.RotationDegrees = new Vector3(16, 0, 0);
        }

        var plazaExp = new Node3D { Name = "MarketPlazaExpansion", Visible = false };
        market.AddChild(plazaExp);
        plazaExp.AddChild(new MeshInstance3D { Position = new Vector3(0, 0.48f, 2.8f), Mesh = new CylinderMesh { TopRadius = 1.0f, BottomRadius = 1.1f, Height = 0.7f, RadialSegments = 18 }, MaterialOverride = _stonePbr });
        plazaExp.AddChild(new MeshInstance3D { Position = new Vector3(0, 0.88f, 2.8f), Mesh = new CylinderMesh { TopRadius = 0.8f, BottomRadius = 0.8f, Height = 0.12f, RadialSegments = 18 }, MaterialOverride = PbrMaterialFactory.CreateWater(RiverBlue, 0.92f) });
        result.MarketPlazaExpansion = plazaExp;

        GlbHelper.Spawn(market, "res://assets/models/realistic/wooden_crate_01/wooden_crate_01.gltf", new Vector3(1.1f, 0.16f, 0.7f), Vector3.One * 0.75f, rotYDeg: 30f);
        GlbHelper.Spawn(market, "res://assets/models/realistic/food_apple_01/food_apple_01.gltf", new Vector3(-0.6f, 1.08f, -0.7f), Vector3.One * 2.4f);
        GlbHelper.Spawn(market, "res://assets/models/crops/bread.glb", new Vector3(0.0f, 1.08f, -0.7f), new Vector3(0.9f, 0.9f, 0.9f));
        GlbHelper.Spawn(market, "res://assets/models/crops/cheese.glb", new Vector3(0.75f, 1.08f, -0.7f), new Vector3(0.9f, 0.9f, 0.9f));
    }

    private static Node3D BuildStoneWell(Node3D parent, Vector3 origin)
    {
        var well = new Node3D { Name = "StoneWell", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(well);

        // Stepped stone foundation + recessed inner stone well wall + blue-shingled gabled roof
        well.AddChild(new MeshInstance3D { Name = "StoneBase", Position = new Vector3(0, 0.08f, 0), Mesh = new CylinderMesh { TopRadius = 1.06f, BottomRadius = 1.12f, Height = 0.16f, RadialSegments = 20 }, MaterialOverride = _stonePbr });
        well.AddChild(new MeshInstance3D { Name = "StoneRing", Position = new Vector3(0, 0.45f, 0), Mesh = new CylinderMesh { TopRadius = 0.85f, BottomRadius = 0.88f, Height = 0.78f, RadialSegments = 24 }, MaterialOverride = _stonePbr });
        well.AddChild(new MeshInstance3D { Name = "StoneCoping", Position = new Vector3(0, 0.84f, 0), Mesh = new CylinderMesh { TopRadius = 0.92f, BottomRadius = 0.90f, Height = 0.10f, RadialSegments = 24 }, MaterialOverride = _stonePbr });
        well.AddChild(new MeshInstance3D { Name = "WaterInside", Position = new Vector3(0, 0.86f, 0), Mesh = new CylinderMesh { TopRadius = 0.66f, BottomRadius = 0.66f, Height = 0.08f, RadialSegments = 24 }, MaterialOverride = PbrMaterialFactory.CreateWater(RiverBlue, 0.92f) });

        // Timber posts, diagonal braces, windlass drum with rope & crank
        AddMatBox(well, "PostL", new Vector3(-0.76f, 1.32f, 0), new Vector3(0.14f, 1.55f, 0.14f), _oakDarkPbr!);
        AddMatBox(well, "PostR", new Vector3(0.76f, 1.32f, 0), new Vector3(0.14f, 1.55f, 0.14f), _oakDarkPbr!);
        AddMatBox(well, "WindlassAxle", new Vector3(0, 1.48f, 0), new Vector3(1.78f, 0.07f, 0.07f), _oakDarkPbr!);
        well.AddChild(new MeshInstance3D { Name = "WindlassDrum", Position = new Vector3(0, 1.48f, 0), RotationDegrees = new Vector3(0, 0, 90), Mesh = new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.14f, Height = 0.62f, RadialSegments = 14 }, MaterialOverride = _oakPbr });
        AddBox(well, "RopeCoil", new Vector3(0, 1.48f, 0), new Vector3(0.32f, 0.30f, 0.30f), new Color("#D4BE8D"), roughness: 0.95f);
        AddBox(well, "RopeDrop", new Vector3(0, 1.15f, 0), new Vector3(0.03f, 0.56f, 0.03f), new Color("#CBB279"));
        AddMatBox(well, "CrankHandle", new Vector3(0.92f, 1.38f, 0), new Vector3(0.06f, 0.24f, 0.06f), _oakDarkPbr!);

        // Blue-shingled gabled roof with timber rafters
        var blueRoofMatA = PbrMaterialFactory.Create("plaster_wall", new Color("#4378CA"), 0.45f, 0.68f, 0.7f);
        var blueRoofMatB = PbrMaterialFactory.Create("plaster_wall", new Color("#315B9F"), 0.45f, 0.72f, 0.7f);
        AddGabledRoof(well, "WellRoof", 1.98f, 1.72f, 1.42f, 0.54f, 0.24f, blueRoofMatA, blueRoofMatB, _oakPbr!, ridgeAlongX: false);
        AddMatBox(well, "WellRidgeBeam", new Vector3(0, 2.52f, 0), new Vector3(0.11f, 0.11f, 1.78f), _oakPbr!);

        // Grass tufts, mushrooms & small stones around base
        GlbHelper.Spawn(well, "res://assets/models/realistic/grass_medium_01/grass_medium_01.gltf", new Vector3(-0.98f, 0.0f, 0.55f), Vector3.One * 0.75f);
        GlbHelper.Spawn(well, "res://assets/models/realistic/grass_medium_01/grass_medium_01.gltf", new Vector3(0.92f, 0.0f, -0.62f), Vector3.One * 0.70f, rotYDeg: 75f);
        AddCylinder(well, "WellMushStem1", new Vector3(-1.05f, 0.07f, 0.35f), 0.03f, 0.14f, WarmCream);
        AddSphere(well, "WellMushCap1", new Vector3(-1.05f, 0.15f, 0.35f), 0.07f, new Color("#A6542B"));
        AddCylinder(well, "WellMushStem2", new Vector3(-0.95f, 0.05f, 0.28f), 0.022f, 0.10f, WarmCream);
        AddSphere(well, "WellMushCap2", new Vector3(-0.95f, 0.11f, 0.28f), 0.05f, new Color("#B86234"));

        var bucket = GlbHelper.Spawn(well, "res://assets/models/realistic/wooden_bucket_01/wooden_bucket_01.gltf", new Vector3(1.12f, 0.0f, 0.35f), Vector3.One * 0.9f);
        var bWater = new MeshInstance3D
        {
            Name = "BucketWaterFill",
            Position = new Vector3(1.12f, 0.26f, 0.35f),
            Mesh = new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.13f, Height = 0.04f, RadialSegments = 14 },
            MaterialOverride = PbrMaterialFactory.CreateWater(RiverBlue, 0.95f)
        };
        well.AddChild(bWater);
        return bWater;
    }

    private static Node3D BuildWindmill(Node3D parent, Vector3 origin)
    {
        var mill = new Node3D { Name = "Windmill", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(mill);

        mill.AddChild(new MeshInstance3D { Position = new Vector3(0, 0.8f, 0), Mesh = new CylinderMesh { TopRadius = 1.35f, BottomRadius = 1.5f, Height = 1.6f, RadialSegments = 24 }, MaterialOverride = _stonePbr });
        mill.AddChild(new MeshInstance3D { Position = new Vector3(0, 2.6f, 0), Mesh = new CylinderMesh { TopRadius = 1.05f, BottomRadius = 1.3f, Height = 2.4f, RadialSegments = 24 }, MaterialOverride = _plasterPbr });
        mill.AddChild(new MeshInstance3D { Position = new Vector3(0, 4.35f, 0), Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 1.35f, Height = 1.3f, RadialSegments = 24 }, MaterialOverride = _roofPbr });

        var hub = new Node3D { Name = "WindmillBlades", Position = new Vector3(-1.18f, 3.2f, 0) };
        mill.AddChild(hub);
        AddBox(hub, "Axle", Vector3.Zero, new Vector3(0.5f, 0.25f, 0.25f), CopperMatte, metallic: 0.4f);
        for (var i = 0; i < 4; i++)
        {
            var armPivot = new Node3D { RotationDegrees = new Vector3(i * 90, 0, 0) };
            hub.AddChild(armPivot);
            AddMatBox(armPivot, $"Arm_{i}", new Vector3(-0.08f, 1.25f, 0), new Vector3(0.08f, 2.4f, 0.12f), _oakDarkPbr!);
            var sail = AddBox(armPivot, $"Sail_{i}", new Vector3(-0.14f, 1.45f, 0.28f), new Vector3(0.04f, 1.7f, 0.55f), WarmCream);
            sail.RotationDegrees = new Vector3(0, 14f, 0);
        }
        return hub;
    }

    private static Node3D BuildWaterMillAndWheel(Node3D parent, Vector3 origin)
    {
        var mill = new Node3D { Name = "StreamMill", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(mill);

        AddMatBox(mill, "StoneLower", new Vector3(-1.1f, 0.45f, 0), new Vector3(2.6f, 0.9f, 2.8f), _stonePbr!);
        AddMatBox(mill, "MillFlume", new Vector3(0.55f, 1.72f, -0.85f), new Vector3(0.46f, 0.14f, 1.85f), _oakDarkPbr!, rotX: -12f);
        AddBox(mill, "MillFlumeWater", new Vector3(0.55f, 1.78f, -0.85f), new Vector3(0.28f, 0.06f, 1.80f), RiverBlue, roughness: 0.1f);
        AddBox(mill, "MillWheelFoam", new Vector3(0.55f, 0.08f, 0.15f), new Vector3(0.75f, 0.08f, 0.95f), RiverFoam, roughness: 0.4f);
        var millHut = new Node3D { Name = "MillHutRoot", Position = new Vector3(-1.1f, 0, 0) };
        mill.AddChild(millHut);
        AddMatBox(millHut, "MillHut", new Vector3(0, 1.55f, 0), new Vector3(2.4f, 1.4f, 2.6f), _plasterPbr!);
        AddGabledRoof(millHut, "MillRoof", 2.24f, 2.4f, 2.6f, 0.85f, 0.28f, _roofPbr!, _roofDarkPbr!, _plasterPbr!, ridgeAlongX: true);

        var wheel = new Node3D { Name = "WaterWheel", Position = new Vector3(0.55f, 0.88f, 0) };
        mill.AddChild(wheel);
        wheel.AddChild(new MeshInstance3D { Position = Vector3.Zero, RotationDegrees = new Vector3(0, 0, 90), Mesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.22f, Height = 0.9f, RadialSegments = 16 }, MaterialOverride = _oakDarkPbr });
        for (var i = 0; i < 8; i++)
        {
            var spoke = new Node3D { RotationDegrees = new Vector3(i * 45, 0, 0) };
            wheel.AddChild(spoke);
            AddMatBox(spoke, $"Spoke_{i}", new Vector3(0, 0.52f, 0), new Vector3(0.12f, 0.95f, 0.12f), _oakDarkPbr!);
            AddMatBox(spoke, $"Paddle_{i}", new Vector3(0, 0.98f, 0), new Vector3(0.58f, 0.10f, 0.34f), _oakPbr!);
        }
        return wheel;
    }

    private static void BuildPaddockFence(Node3D root, float halfW, float halfD, bool openEastGate = false)
    {
        // 1.1m real-world fence height (0.55f local * 2.0 ModelScale = 1.1m)
        for (var x = -halfW; x <= halfW + 0.05f; x += Math.Max(1.0f, halfW * 0.5f))
        {
            AddMatBox(root, $"PostN_{x:0.0}", new Vector3(x, 0.28f, -halfD), new Vector3(0.10f, 0.56f, 0.10f), _oakPbr!);
            AddMatBox(root, $"PostS_{x:0.0}", new Vector3(x, 0.28f, halfD), new Vector3(0.10f, 0.56f, 0.10f), _oakPbr!);
        }
        for (var z = -halfD; z <= halfD + 0.05f; z += Math.Max(1.0f, halfD * 0.5f))
        {
            AddMatBox(root, $"PostW_{z:0.0}", new Vector3(-halfW, 0.28f, z), new Vector3(0.10f, 0.56f, 0.10f), _oakPbr!);
            if (!openEastGate || Math.Abs(z) > 0.4f)
                AddMatBox(root, $"PostE_{z:0.0}", new Vector3(halfW, 0.28f, z), new Vector3(0.10f, 0.56f, 0.10f), _oakPbr!);
        }
        AddMatBox(root, "RailN", new Vector3(0, 0.42f, -halfD), new Vector3(halfW * 2f, 0.07f, 0.06f), _oakPbr!);
        AddMatBox(root, "RailS", new Vector3(0, 0.42f, halfD), new Vector3(halfW * 2f, 0.07f, 0.06f), _oakPbr!);
        AddMatBox(root, "RailW", new Vector3(-halfW, 0.42f, 0), new Vector3(0.06f, 0.07f, halfD * 2f), _oakPbr!);
        if (!openEastGate)
            AddMatBox(root, "RailE", new Vector3(halfW, 0.42f, 0), new Vector3(0.06f, 0.07f, halfD * 2f), _oakPbr!);
    }

    private static Node3D BuildDetailedSheep(Node3D parent, Vector3 pos, float rotYDeg, float scale = 1.0f)
    {
        var sh = new Node3D { Position = pos, RotationDegrees = new Vector3(0, rotYDeg, 0), Scale = Vector3.One * scale };
        parent.AddChild(sh);
        AddSphere(sh, "WoolA", new Vector3(0, 0.42f, 0), 0.34f, WarmCream);
        AddSphere(sh, "WoolB", new Vector3(-0.20f, 0.43f, 0.01f), 0.30f, WarmCream);
        AddSphere(sh, "WoolCrown", new Vector3(0.22f, 0.58f, 0), 0.14f, WarmCream);
        AddSphere(sh, "Head", new Vector3(0.29f, 0.49f, 0), 0.15f, TimberDark);
        AddBox(sh, "EarL", new Vector3(0.26f, 0.52f, -0.14f), new Vector3(0.08f, 0.05f, 0.12f), TimberDark);
        AddBox(sh, "EarR", new Vector3(0.26f, 0.52f, 0.14f), new Vector3(0.08f, 0.05f, 0.12f), TimberDark);
        foreach (var lx in new[] { -0.18f, 0.14f })
            foreach (var lz in new[] { -0.12f, 0.12f })
                AddCylinder(sh, $"Leg_{lx}_{lz}", new Vector3(lx, 0.16f, lz), 0.045f, 0.28f, TimberDark);
        return sh;
    }

    private static void BuildAnimalHabitats(Node3D parent, DioramaResult result)
    {
        // 1. Chicken Coop — Clean courtyard south-west of Warehouse (4 base + 2 extra)
        var coopPos = ExpandPos(-13.8f, 0.0f, 8.2f);
        var coopRoot = new Node3D { Name = "ChickenHabitat", Position = coopPos, Scale = Vector3.One * ModelScale };
        parent.AddChild(coopRoot);
        BuildPaddockFence(coopRoot, 1.75f, 1.35f, openEastGate: true);
        AddBox(coopRoot, "CoopStraw", new Vector3(-0.2f, 0.03f, 0.15f), new Vector3(2.1f, 0.04f, 1.45f), new Color("#DFB858"));
        AddMatBox(coopRoot, "CoopStilts", new Vector3(-0.92f, 0.22f, -0.54f), new Vector3(1.1f, 0.42f, 0.9f), _oakDarkPbr!);
        AddMatBox(coopRoot, "CoopHouse", new Vector3(-0.92f, 0.72f, -0.54f), new Vector3(1.22f, 0.72f, 0.98f), _oakPbr!);
        AddMatBox(coopRoot, "CoopRoofL", new Vector3(-0.92f, 1.2f, -0.84f), new Vector3(1.38f, 0.11f, 0.68f), _roofPbr!, rotX: 28f);
        AddMatBox(coopRoot, "CoopRoofR", new Vector3(-0.92f, 1.2f, -0.24f), new Vector3(1.38f, 0.11f, 0.68f), _roofDarkPbr!, rotX: -28f);
        AddMatBox(coopRoot, "CoopRamp", new Vector3(-0.26f, 0.2f, -0.54f), new Vector3(0.65f, 0.05f, 0.34f), _oakPbr!, rotZ: -24f);
        var chicks = new Node3D { Name = "ChickenAnimals" };
        coopRoot.AddChild(chicks);
        var ch1 = GlbHelper.Spawn(chicks, "res://assets/models/animals/animal-chick.glb", new Vector3(0.32f, 0.0f, -0.20f), new Vector3(0.35f, 0.35f, 0.35f), rotYDeg: 35);
        var ch2 = GlbHelper.Spawn(chicks, "res://assets/models/animals/animal-chick.glb", new Vector3(0.95f, 0.0f, 0.45f), new Vector3(0.32f, 0.32f, 0.32f), rotYDeg: -45);
        var ch3 = GlbHelper.Spawn(chicks, "res://assets/models/animals/animal-chick.glb", new Vector3(-0.38f, 0.0f, 0.62f), new Vector3(0.33f, 0.33f, 0.33f), rotYDeg: 110);
        var ch4 = GlbHelper.Spawn(chicks, "res://assets/models/animals/animal-chick.glb", new Vector3(0.22f, 0.0f, 0.68f), new Vector3(0.30f, 0.30f, 0.30f), rotYDeg: -15);
        var chEx1 = GlbHelper.Spawn(chicks, "res://assets/models/animals/animal-chick.glb", new Vector3(1.05f, 0.0f, -0.45f), new Vector3(0.34f, 0.34f, 0.34f), rotYDeg: -80);
        var chEx2 = GlbHelper.Spawn(chicks, "res://assets/models/animals/animal-chick.glb", new Vector3(-0.95f, 0.0f, 0.52f), new Vector3(0.34f, 0.34f, 0.34f), rotYDeg: 40);
        var chickList = new List<Node3D>();
        if (chEx1 is not null) { chEx1.Visible = false; chickList.Add(chEx1); }
        if (chEx2 is not null) { chEx2.Visible = false; chickList.Add(chEx2); }
        result.AnimalExtraMembers["chicken"] = chickList;
        result.AnimalVisualGroups["chicken"] = chicks;
        result.AnimalHomePositions["chicken"] = coopPos;
        var chWaste = AddBox(coopRoot, "ChickenWastePile", new Vector3(-0.75f, 0.07f, 0.78f), new Vector3(0.45f, 0.14f, 0.40f), new Color("#755836"));
        chWaste.Visible = false;
        result.AnimalWastePiles["chicken"] = chWaste;
        RegisterActionSpot(parent, result, "coop", "Tavuk Kümesi", coopPos, 4.2f, 4.4f, "🥚 Tavuk", new Color("#FFD27D"));

        // 2. Cow Meadow & Barn — Spacious Çınar Avlusu (2 base + 2 purchasable extra)
        var cowPos = ExpandPos(-20.8f, 0.0f, 12.6f);
        var cowRoot = new Node3D { Name = "CowHabitat", Position = cowPos, Scale = Vector3.One * ModelScale };
        parent.AddChild(cowRoot);
        BuildPaddockFence(cowRoot, 2.45f, 2.15f, openEastGate: true);
        AddBox(cowRoot, "CowStraw", new Vector3(0.35f, 0.03f, 0.35f), new Vector3(2.7f, 0.05f, 2.1f), new Color("#D8B04E"));
        var shelter = new Node3D { Name = "CowShelter", Position = new Vector3(-1.35f, 0.0f, -0.82f) };
        cowRoot.AddChild(shelter);
        AddMatBox(shelter, "BackWall", new Vector3(-0.68f, 0.85f, 0), new Vector3(0.16f, 1.7f, 2.1f), _oakPbr!);
        foreach (var sz in new[] { -0.9f, 0.9f })
            AddMatBox(shelter, $"FrontPost_{sz}", new Vector3(0.65f, 0.8f, sz), new Vector3(0.13f, 1.6f, 0.13f), _oakDarkPbr!);
        AddMatBox(shelter, "ShelterRoof", new Vector3(0, 1.72f, 0), new Vector3(1.95f, 0.15f, 2.4f), _roofDarkPbr!, rotZ: -14f);
        AddCylinder(shelter, "HayBale", new Vector3(-0.25f, 0.38f, 0.55f), 0.32f, 0.55f, new Color("#E0B95B"), rotZ: 90);
        AddMatBox(cowRoot, "WaterTroughWood", new Vector3(0.95f, 0.18f, -1.2f), new Vector3(1.1f, 0.32f, 0.48f), _oakDarkPbr!);
        AddMatBox(cowRoot, "WaterTroughFill", new Vector3(0.95f, 0.28f, -1.2f), new Vector3(0.92f, 0.14f, 0.32f), PbrMaterialFactory.CreateWater(RiverBlue, 0.92f));
        var cows = new Node3D { Name = "CowAnimals" };
        cowRoot.AddChild(cows);
        GlbHelper.Spawn(cows, "res://assets/models/animals/animal-cow.glb", new Vector3(0.75f, 0.0f, 0.65f), new Vector3(0.95f, 0.95f, 0.95f), rotYDeg: -38);
        GlbHelper.Spawn(cows, "res://assets/models/animals/animal-cow.glb", new Vector3(-0.48f, 0.0f, 0.88f), new Vector3(0.84f, 0.84f, 0.84f), rotYDeg: 28);
        var cwEx1 = GlbHelper.Spawn(cows, "res://assets/models/animals/animal-cow.glb", new Vector3(1.25f, 0.0f, -0.25f), new Vector3(0.88f, 0.88f, 0.88f), rotYDeg: -105);
        var cwEx2 = GlbHelper.Spawn(cows, "res://assets/models/animals/animal-cow.glb", new Vector3(0.18f, 0.0f, -0.35f), new Vector3(0.70f, 0.70f, 0.70f), rotYDeg: 14);
        var cowList = new List<Node3D>();
        if (cwEx1 is not null) { cwEx1.Visible = false; cowList.Add(cwEx1); }
        if (cwEx2 is not null) { cwEx2.Visible = false; cowList.Add(cwEx2); }
        result.AnimalExtraMembers["cow"] = cowList;
        result.AnimalVisualGroups["cow"] = cows;
        result.AnimalHomePositions["cow"] = cowPos;
        var cwWaste = AddBox(cowRoot, "CowWastePile", new Vector3(-1.15f, 0.10f, 1.15f), new Vector3(0.68f, 0.20f, 0.58f), new Color("#65492B"));
        cwWaste.Visible = false;
        result.AnimalWastePiles["cow"] = cwWaste;
        RegisterActionSpot(parent, result, "cow_barn", "İnek Ahırı", cowPos, 5.2f, 5.2f, "🥛 İnek", new Color("#FFF0B8"));

        // 3. Sheep Meadow Paddock — Detailed Sheep Herd (2 base + 2 extra)
        var sheepPos = ExpandPos(-13.2f, 0.0f, 15.2f);
        var sheepRoot = new Node3D { Name = "SheepHabitat", Position = sheepPos, Scale = Vector3.One * ModelScale };
        parent.AddChild(sheepRoot);
        BuildPaddockFence(sheepRoot, 2.15f, 1.75f, openEastGate: true);
        AddMatBox(sheepRoot, "SheepShedBack", new Vector3(-1.35f, 0.62f, -0.8f), new Vector3(1.1f, 1.2f, 1.3f), _stonePbr!);
        AddMatBox(sheepRoot, "SheepShedRoof", new Vector3(-1.35f, 1.3f, -0.8f), new Vector3(1.35f, 0.14f, 1.5f), _roofPbr!, rotZ: -12f);
        var sheep = new Node3D { Name = "SheepAnimals" };
        sheepRoot.AddChild(sheep);
        BuildDetailedSheep(sheep, new Vector3(0.55f, 0, -0.35f), -25f, 1.0f);
        BuildDetailedSheep(sheep, new Vector3(-0.25f, 0, 0.68f), 32f, 0.92f);
        var shEx1 = BuildDetailedSheep(sheep, new Vector3(1.05f, 0, 0.65f), -70f, 0.88f);
        var shEx2 = BuildDetailedSheep(sheep, new Vector3(-0.75f, 0, -0.15f), 15f, 0.78f);
        shEx1.Visible = false;
        shEx2.Visible = false;
        result.AnimalExtraMembers["sheep"] = new List<Node3D> { shEx1, shEx2 };
        result.AnimalVisualGroups["sheep"] = sheep;
        result.AnimalHomePositions["sheep"] = sheepPos;
        var shWaste = AddBox(sheepRoot, "SheepWastePile", new Vector3(-1.10f, 0.09f, 0.95f), new Vector3(0.55f, 0.16f, 0.48f), new Color("#6F5232"));
        shWaste.Visible = false;
        result.AnimalWastePiles["sheep"] = shWaste;
        RegisterActionSpot(parent, result, "sheep_pen", "Koyun Ağılı", sheepPos, 4.6f, 4.4f, "🐑 Koyun", new Color("#DCD2C0"));

        // 4. Pig Organic Yard (2 base + 2 extra)
        var pigPos = ExpandPos(-20.8f, 0.0f, 19.6f);
        var pigRoot = new Node3D { Name = "PigHabitat", Position = pigPos, Scale = Vector3.One * ModelScale };
        parent.AddChild(pigRoot);
        BuildPaddockFence(pigRoot, 1.95f, 1.65f, openEastGate: true);
        AddBox(pigRoot, "MudWallow", new Vector3(0.2f, 0.03f, 0.25f), new Vector3(1.9f, 0.05f, 1.55f), new Color("#6B4E37"));
        AddMatBox(pigRoot, "PigTrough", new Vector3(-0.95f, 0.16f, -0.85f), new Vector3(0.95f, 0.26f, 0.42f), _oakDarkPbr!);
        var pigs = new Node3D { Name = "PigAnimals" };
        pigRoot.AddChild(pigs);
        GlbHelper.Spawn(pigs, "res://assets/models/animals/animal-pig.glb", new Vector3(0.35f, 0.0f, 0.2f), new Vector3(0.90f, 0.90f, 0.90f), rotYDeg: -25);
        GlbHelper.Spawn(pigs, "res://assets/models/animals/animal-pig.glb", new Vector3(-0.45f, 0.0f, 0.55f), new Vector3(0.76f, 0.76f, 0.76f), rotYDeg: 45);
        var pgEx1 = GlbHelper.Spawn(pigs, "res://assets/models/animals/animal-pig.glb", new Vector3(0.88f, 0.0f, -0.45f), new Vector3(0.82f, 0.82f, 0.82f), rotYDeg: -85);
        var pgEx2 = GlbHelper.Spawn(pigs, "res://assets/models/animals/animal-pig.glb", new Vector3(-0.12f, 0.0f, -0.52f), new Vector3(0.72f, 0.72f, 0.72f), rotYDeg: 15);
        var pigList = new List<Node3D>();
        if (pgEx1 is not null) { pgEx1.Visible = false; pigList.Add(pgEx1); }
        if (pgEx2 is not null) { pgEx2.Visible = false; pigList.Add(pgEx2); }
        result.AnimalExtraMembers["pig"] = pigList;
        result.AnimalVisualGroups["pig"] = pigs;
        result.AnimalHomePositions["pig"] = pigPos;
        var pgWaste = AddBox(pigRoot, "PigWastePile", new Vector3(-1.05f, 0.09f, 0.85f), new Vector3(0.62f, 0.18f, 0.52f), new Color("#5E4327"));
        pgWaste.Visible = false;
        result.AnimalWastePiles["pig"] = pgWaste;
        RegisterActionSpot(parent, result, "pig_pen", "Domuz Padoku", pigPos, 4.2f, 4.0f, "🐷 Domuz", new Color("#DCD2C0"));

        // 5. Apiary & Orchard Hives — Güneş Terasları (4 Hives + 4 bees)
        var beePos = ExpandPos(11.8f, 0.76f, 16.2f);
        var beeRoot = new Node3D { Name = "BeeHabitat", Position = beePos, Scale = Vector3.One * ModelScale };
        parent.AddChild(beeRoot);
        foreach (var bx in new[] { -0.95f, -0.32f, 0.32f, 0.95f })
        {
            AddMatBox(beeRoot, $"HiveBox_{bx:0.0}", new Vector3(bx, 0.34f, -0.35f), new Vector3(0.48f, 0.62f, 0.48f), _oakPbr!);
            AddMatBox(beeRoot, $"HiveRoof_{bx:0.0}", new Vector3(bx, 0.69f, -0.35f), new Vector3(0.56f, 0.11f, 0.56f), bx < 0 ? _roofPbr! : new StandardMaterial3D { AlbedoColor = TealRoof, Roughness = 0.7f });
        }
        GlbHelper.Spawn(beeRoot, "res://assets/models/realistic/flower_gazania/flower_gazania.gltf", new Vector3(0.25f, 0.0f, 0.55f), Vector3.One * 1.15f);
        GlbHelper.Spawn(beeRoot, "res://assets/models/realistic/flower_ursinia/flower_ursinia.gltf", new Vector3(-0.55f, 0.0f, 0.55f), Vector3.One * 1.15f);
        var bees = new Node3D { Name = "BeeAnimals" };
        beeRoot.AddChild(bees);
        GlbHelper.Spawn(bees, "res://assets/models/animals/animal-bee.glb", new Vector3(-0.45f, 1.05f, 0.15f), new Vector3(0.38f, 0.38f, 0.38f), rotYDeg: -20);
        GlbHelper.Spawn(bees, "res://assets/models/animals/animal-bee.glb", new Vector3(0.45f, 1.15f, 0.25f), new Vector3(0.36f, 0.36f, 0.36f), rotYDeg: 35);
        var beEx1 = GlbHelper.Spawn(bees, "res://assets/models/animals/animal-bee.glb", new Vector3(0.85f, 1.10f, 0.05f), new Vector3(0.36f, 0.36f, 0.36f), rotYDeg: -45);
        var beEx2 = GlbHelper.Spawn(bees, "res://assets/models/animals/animal-bee.glb", new Vector3(-0.85f, 1.12f, 0.20f), new Vector3(0.36f, 0.36f, 0.36f), rotYDeg: 20);
        var beeList = new List<Node3D>();
        if (beEx1 is not null) { beEx1.Visible = false; beeList.Add(beEx1); }
        if (beEx2 is not null) { beEx2.Visible = false; beeList.Add(beEx2); }
        result.AnimalExtraMembers["bee"] = beeList;
        result.AnimalVisualGroups["bee"] = bees;
        result.AnimalHomePositions["bee"] = beePos;
        bees.AddChild(new GpuParticles3D
        {
            Name = "BeeSwarmParticles",
            Position = new Vector3(0, 1.05f, 0.1f),
            Amount = 16,
            Lifetime = 1.8f,
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                EmissionSphereRadius = 1.25f,
                Direction = new Vector3(0, 0.3f, 0),
                Spread = 180f,
                InitialVelocityMin = 0.35f,
                InitialVelocityMax = 0.85f,
                Gravity = Vector3.Zero,
                ScaleMin = 0.6f,
                ScaleMax = 1.1f
            },
            DrawPass1 = new SphereMesh { Radius = 0.032f, Height = 0.055f, RadialSegments = 6, Rings = 4, Material = new StandardMaterial3D { AlbedoColor = new Color("#FFD242"), EmissionEnabled = true, Emission = new Color("#FFBA18"), EmissionEnergyMultiplier = 0.8f } }
        });
        RegisterActionSpot(parent, result, "apiary", "Arılık (Kovanlar)", beePos, 4.0f, 4.2f, "🍯 Arı", new Color("#DCD2C0"));
    }

    private static void BuildCompostStation(Node3D parent, Vector3 origin, DioramaResult result)
    {
        var comp = new Node3D { Name = "CompostStation", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(comp);
        AddMatBox(comp, "Pad", new Vector3(0, 0.06f, 0), new Vector3(3.2f, 0.12f, 1.6f), _stonePbr!);
        for (var i = 0; i < 3; i++)
        {
            var bx = -0.95f + i * 0.95f;
            AddMatBox(comp, $"BinBack_{i}", new Vector3(bx, 0.38f, -0.58f), new Vector3(0.84f, 0.65f, 0.1f), _oakDarkPbr!);
            AddMatBox(comp, $"BinSideL_{i}", new Vector3(bx - 0.4f, 0.38f, 0), new Vector3(0.08f, 0.65f, 1.15f), _oakPbr!);
            AddMatBox(comp, $"BinSideR_{i}", new Vector3(bx + 0.4f, 0.38f, 0), new Vector3(0.08f, 0.65f, 1.15f), _oakPbr!);
            var heapColor = i switch { 0 => new Color("#6D8D3B"), 1 => new Color("#503A24"), _ => new Color("#C89634") };
            var heap = AddBox(comp, $"Heap_{i}", new Vector3(bx, 0.32f, 0.04f), new Vector3(0.72f, 0.42f, 0.92f), heapColor);
            result.CompostBinHeaps.Add(heap);
        }
        GlbHelper.Spawn(comp, "res://assets/models/realistic/wooden_barrels_01/wooden_barrels_01.gltf", new Vector3(1.85f, 0.08f, 0.25f), Vector3.One * 0.72f);
    }

    private static void BuildRealisticFoliageAndProps(Node3D parent)
    {
        var treePositions = new[]
        {
            new Vector3(-12.2f, 1.2f, -12.6f),
            new Vector3( -3.0f, 1.2f, -10.5f),
            new Vector3( 12.0f, 1.5f,  -2.2f),
            new Vector3( 11.4f, 0.76f,  7.2f),
            new Vector3(-16.5f, 0.0f,  11.0f),
            new Vector3( -4.0f, 0.0f,  15.6f),
            new Vector3(-28.0f, 0.9f, -18.5f),
            new Vector3(-30.5f, 0.9f, -12.0f),
            new Vector3(-26.0f, 0.0f,   1.8f),
            new Vector3(-25.8f, 0.0f,  19.2f),
            new Vector3( -7.5f, 0.0f,  21.0f),
            new Vector3( 24.5f, 0.0f,  18.5f),
            new Vector3( 23.5f, 0.0f,  -1.5f),
            new Vector3( 23.0f, 1.5f, -15.5f),
            new Vector3(  1.2f, 1.4f, -24.5f),
            new Vector3(-18.5f, 1.4f, -24.5f),
            new Vector3(-12.6f, 1.2f,  -4.2f),
            new Vector3( -6.8f, 0.0f,  13.8f),
            new Vector3(  5.0f, 0.0f,  21.4f)
        };

        string[] speciesList = { "oak", "pine", "olive", "birch" };
        var treeRng = new Random(108);
        for (var i = 0; i < treePositions.Length; i++)
        {
            var species = speciesList[i % speciesList.Length];
            var varScale = 0.85f + (float)treeRng.NextDouble() * 0.30f; // 85% - 115% scale variation
            BuildOrganicTree(parent, $"Tree_{i}", ExpandPos(treePositions[i]), species, varScale * 1.15f, (float)treeRng.Next(0, 360));
        }

        GlbHelper.Spawn(parent, "res://assets/models/realistic/tool_cart/tool_cart.gltf", ExpandPos(-11.8f, 0.0f, 3.6f), Vector3.One * (1.25f * ModelScale), rotYDeg: 35f);

        // Extra courtyard benches, flower beds, and lanterns cleanly clear of plots and barns
        foreach (var bp in new[] { new Vector3(-5.8f, 0, 2.2f), new Vector3(11.4f, 0.76f, 6.4f), new Vector3(10.6f, 0, 5.2f) })
            GlbHelper.Spawn(parent, "res://assets/models/realistic/painted_wooden_bench/painted_wooden_bench.gltf", ExpandPos(bp), Vector3.One * (0.88f * ModelScale), rotYDeg: bp.X * 12f);

        foreach (var rp in new[] { new Vector3(5.6f, 0, -4.5f), new Vector3(9.4f, 0, -2.5f), new Vector3(9.4f, 0, 8.6f), new Vector3(-24.2f, 0, 10.2f), new Vector3(-19.5f, 0.9f, -12.5f) })
        {
            GlbHelper.Spawn(parent, "res://assets/models/realistic/boulder_01/boulder_01.gltf", ExpandPos(rp), Vector3.One * (0.72f * ModelScale), rotYDeg: rp.X * 28f);
        }

        var shrubSpots = new[] { new Vector3(-11.4f, 1.2f, -4.2f), new Vector3(-3.8f, 1.2f, -3.5f), new Vector3(4.8f, 0, 5.2f), new Vector3(9.6f, 0, 1.4f), new Vector3(-6.2f, 0, 12.6f), new Vector3(2.2f, 0, 12.8f), new Vector3(-2.6f, 1.2f, -6.2f), new Vector3(13.6f, 0.76f, 14.2f) };
        for (var i = 0; i < shrubSpots.Length; i++)
        {
            GlbHelper.Spawn(parent, "res://assets/models/realistic/shrub_02/shrub_02.gltf", ExpandPos(shrubSpots[i]), Vector3.One * (0.85f * ModelScale), rotYDeg: i * 55f);
            GlbHelper.Spawn(parent, "res://assets/models/realistic/fern_02/fern_02.gltf", ExpandPos(shrubSpots[i] + new Vector3(0.65f, 0, 0.4f)), Vector3.One * (0.9f * ModelScale), rotYDeg: i * 40f);
        }

        for (var i = 0; i < 10; i++)
        {
            var fpos = i < 6 ? new Vector3(-5.8f + i * 0.95f, 0.0f, 19.8f) : new Vector3(-10.5f + (i - 6) * 2.1f, 1.2f, -2.8f);
            var flowerPath = i % 2 == 0 ? "res://assets/models/realistic/flower_gazania/flower_gazania.gltf" : "res://assets/models/realistic/flower_ursinia/flower_ursinia.gltf";
            GlbHelper.Spawn(parent, flowerPath, ExpandPos(fpos), Vector3.One * (1.15f * ModelScale), rotYDeg: i * 35f);
            GlbHelper.Spawn(parent, "res://assets/models/realistic/grass_medium_01/grass_medium_01.gltf", ExpandPos(fpos + new Vector3(0.35f, 0, 0.25f)), Vector3.One * ModelScale);
        }

        foreach (var lp in new[] { new Vector3(-2.8f, 0, 1.4f), new Vector3(4.4f, 0, 2.2f), new Vector3(-11.2f, 0, 4.4f), new Vector3(10.6f, 0, 2.6f) })
        {
            GlbHelper.Spawn(parent, "res://assets/models/realistic/wooden_lantern_01/wooden_lantern_01.gltf", ExpandPos(lp + new Vector3(0, 0.02f, 0)), Vector3.One * (1.4f * ModelScale));
        }
    }

    private static void BuildMainIrrigationCanalAndValve(Node3D parent, DioramaResult result)
    {
        // Feeder stone canal connecting WaterReservoir (X=4.6, Z=-3.2) -> MainValve (X=3.8, Z=0.8) -> South plots (Z=13.6)
        AddMatBox(parent, "FeederCanalBed", ExpandPos(4.2f, 0.02f, -1.2f), new Vector3(0.75f * ModelScale, 0.14f, 4.4f * Spread), _stonePbr!, rotY: 11.3f);
        AddMatBox(parent, "MainCanalBed", ExpandPos(3.8f, 0.02f, 7.2f), new Vector3(0.75f * ModelScale, 0.14f, 12.8f * Spread), _stonePbr!);
        AddMatBox(parent, "PondBrookBed", ExpandPos(3.32f, 0.02f, 14.6f), new Vector3(0.68f * ModelScale, 0.14f, 2.5f * Spread), _stonePbr!, rotY: -25.4f);

        var canalShaderMat = PbrMaterialFactory.CreateRiverWaterShader();
        canalShaderMat.SetShaderParameter("flow_speed", 0.72f);
        canalShaderMat.SetShaderParameter("wave_scale", 7.8f);
        canalShaderMat.SetShaderParameter("streak_strength", 0.65f);
        result.CanalWaterShaderMat = canalShaderMat;

        var canalWaterSt = new SurfaceTool();
        canalWaterSt.Begin(Mesh.PrimitiveType.Triangles);
        const float halfCanalW = 0.22f * ModelScale;
        var canalPts = new[]
        {
            new Vector2(4.6f * Spread, -3.2f * Spread),
            new Vector2(3.8f * Spread, 0.8f * Spread),
            new Vector2(3.8f * Spread, 13.6f * Spread),
            new Vector2(2.85f * Spread, 15.6f * Spread)
        };
        float uvY = 0f;
        for (var s = 0; s < canalPts.Length - 1; s++)
        {
            var p0 = canalPts[s];
            var p1 = canalPts[s + 1];
            var len = p0.DistanceTo(p1);
            var nextUvY = uvY + len * 0.18f;
            var dir = (p1 - p0).Normalized();
            var perp = new Vector2(dir.Y, -dir.X) * halfCanalW;
            var v0L = new Vector3(p0.X - perp.X, 0.12f, p0.Y - perp.Y);
            var v0R = new Vector3(p0.X + perp.X, 0.12f, p0.Y + perp.Y);
            var v1L = new Vector3(p1.X - perp.X, 0.12f, p1.Y - perp.Y);
            var v1R = new Vector3(p1.X + perp.X, 0.12f, p1.Y + perp.Y);
            canalWaterSt.SetUV(new Vector2(0, uvY)); canalWaterSt.SetNormal(Vector3.Up); canalWaterSt.AddVertex(v0L);
            canalWaterSt.SetUV(new Vector2(1, uvY)); canalWaterSt.SetNormal(Vector3.Up); canalWaterSt.AddVertex(v0R);
            canalWaterSt.SetUV(new Vector2(1, nextUvY)); canalWaterSt.SetNormal(Vector3.Up); canalWaterSt.AddVertex(v1R);
            canalWaterSt.SetUV(new Vector2(0, uvY)); canalWaterSt.SetNormal(Vector3.Up); canalWaterSt.AddVertex(v0L);
            canalWaterSt.SetUV(new Vector2(1, nextUvY)); canalWaterSt.SetNormal(Vector3.Up); canalWaterSt.AddVertex(v1R);
            canalWaterSt.SetUV(new Vector2(0, nextUvY)); canalWaterSt.SetNormal(Vector3.Up); canalWaterSt.AddVertex(v1L);
            uvY = nextUvY;
        }
        parent.AddChild(new MeshInstance3D { Name = "MainCanalWater", Mesh = canalWaterSt.Commit(), MaterialOverride = canalShaderMat });

        var valvePos = ExpandPos(3.8f, 0.0f, 0.8f);
        var valveNode = new Node3D { Name = "MainValve", Position = valvePos, Scale = Vector3.One * ModelScale };
        parent.AddChild(valveNode);
        var valveMat = new StandardMaterial3D { AlbedoColor = CopperMatte, Metallic = 0.55f, Roughness = 0.32f };
        result.ValveHandleMat = valveMat;
        AddMatBox(valveNode, "ValveBox", new Vector3(0, 0.22f, 0), new Vector3(0.6f, 0.45f, 0.6f), _stonePbr!);
        valveNode.AddChild(new MeshInstance3D { Name = "ValveWheel", Position = new Vector3(0, 0.56f, 0), Mesh = new CylinderMesh { TopRadius = 0.28f, BottomRadius = 0.28f, Height = 0.08f, RadialSegments = 16 }, MaterialOverride = valveMat });
        RegisterActionSpot(parent, result, "valve", "Ana Su Vanası", valvePos, 2.6f, 3.2f, "⚙ Vana", new Color("#FFD27D"));

        // WaterPump sits cleanly on flat lower ground east of UpperTerrace (X=4.3 > 3.5)
        var pump = new Node3D { Name = "WaterPump", Position = ExpandPos(4.3f, 0.0f, -6.4f), Scale = Vector3.One * ModelScale, Visible = false };
        parent.AddChild(pump);
        AddMatBox(pump, "PumpBase", new Vector3(0, 0.25f, 0), new Vector3(0.9f, 0.5f, 0.9f), _stonePbr!);
        AddCylinder(pump, "PumpTank", new Vector3(0, 0.85f, 0), 0.34f, 0.8f, CopperMatte, roughness: 0.35f);
        AddBox(pump, "PumpPipeUp", new Vector3(-0.8f, 1.25f, 0), new Vector3(1.6f, 0.16f, 0.16f), CopperMatte);
        result.WaterPumpMesh = pump;
    }

    private static void BuildWaterReservoir(Node3D parent, DioramaResult result)
    {
        // Unburied stone reservoir tank on flat ground east of UpperTerrace
        var resPos = ExpandPos(4.6f, 0.0f, -3.2f);
        var res = new Node3D { Name = "WaterReservoir", Position = resPos, Scale = Vector3.One * ModelScale };
        parent.AddChild(res);
        res.AddChild(new MeshInstance3D { Name = "ReservoirWalls", Position = new Vector3(0, 0.45f, 0), Mesh = new CylinderMesh { TopRadius = 1.45f, BottomRadius = 1.55f, Height = 0.9f, RadialSegments = 24 }, MaterialOverride = _stonePbr });
        var waterFill = new MeshInstance3D { Name = "ReservoirWater", Position = new Vector3(0, 0.72f, 0), Mesh = new CylinderMesh { TopRadius = 1.2f, BottomRadius = 1.2f, Height = 0.45f, RadialSegments = 24 }, MaterialOverride = PbrMaterialFactory.CreateWater(RiverBlue, 0.9f) };
        res.AddChild(waterFill);
        result.ReservoirWaterMesh = waterFill;
        // Copper sluice spout & falling water jet feeding into FeederCanalBed
        AddBox(res, "ReservoirSpout", new Vector3(-0.22f, 0.62f, 1.48f), new Vector3(0.36f, 0.16f, 0.48f), CopperMatte, metallic: 0.5f);
        AddMatBox(res, "ReservoirJet", new Vector3(-0.22f, 0.36f, 1.72f), new Vector3(0.22f, 0.56f, 0.16f), PbrMaterialFactory.CreateWater(RiverBlue, 0.90f));
        RegisterActionSpot(parent, result, "reservoir", "Su Rezervuarı", resPos, 4.0f, 3.6f, "💧 Rezervuar", new Color("#7EE8FA"));
    }

    private static void BuildRegionBarriers(Node3D parent, DioramaResult result)
    {
        (string Id, string Title, int Level, Vector3 Pos)[] barriers =
        {
            ("gunes_teraslari", "Güneş Terasları", 3, ExpandPos(11.0f, 0.35f, 9.5f)),
            ("cinar_avlusu", "Çınar Avlusu", 5, ExpandPos(-11.2f, 0.35f, 10.2f)),
            ("degirmen_deresi", "Değirmen Deresi", 7, ExpandPos(10.8f, 0.35f, -4.8f)),
            ("zeytin_tepesi", "Zeytin Tepesi", 9, ExpandPos(-21.2f, 1.0f, -12.0f)),
            ("sis_bahceleri", "Sis Bahçeleri", 11, ExpandPos(-1.6f, 1.45f, -3.2f)),
            ("pazar_meydani", "Pazar Meydanı", 13, ExpandPos(10.0f, 0.35f, 3.6f)),
            ("altin_ovasi", "Altın Ovası", 15, ExpandPos(14.0f, 0.35f, 19.5f)),
            ("vadi_konagi", "Vadi Konağı", 18, ExpandPos(-10.5f, 1.6f, -17.5f))
        };
        foreach (var b in barriers)
        {
            var barrier = new Node3D { Name = $"Barrier_{b.Id}", Position = b.Pos, Scale = Vector3.One * ModelScale };
            parent.AddChild(barrier);
            AddMatBox(barrier, "PostL", new Vector3(-0.9f, 0, 0), new Vector3(0.14f, 0.8f, 0.14f), _oakDarkPbr!);
            AddMatBox(barrier, "PostR", new Vector3(0.9f, 0, 0), new Vector3(0.14f, 0.8f, 0.14f), _oakDarkPbr!);
            AddMatBox(barrier, "Sign", new Vector3(0, 0.2f, 0), new Vector3(2.0f, 0.3f, 0.1f), _roofPbr!);
            var pinPos = b.Pos + new Vector3(0, 2.4f, 0);
            var pinLbl = CreateWorldPin(barrier, $"PinBarrier_{b.Id}", new Vector3(0, 1.2f, 0), $"🔒 Sv.{b.Level} • {b.Title}", new Color("#FFD27D"));
            pinLbl.PixelSize = 0.008f; // Compensate for barrier's 2.0x ModelScale so size matches all world pins
            if (pinLbl.GetParent() is Node3D pinHolder && pinHolder.GetChild(0) is Node3D dotNode)
                dotNode.Scale = Vector3.One * 0.5f;
            result.InteractivePins[$"barrier_{b.Id}"] = pinLbl;
            result.RegionBarriers[b.Id] = barrier;
            result.Hotspots.Add(new BuildingHotspot($"barrier_{b.Id}", b.Title, b.Pos, 3.2f, pinPos));
        }
    }

    private static void BuildWorkshopUpgradeBadges(Node3D parent, DioramaResult result)
    {
        (string Id, Vector3 Pos)[] workshops =
        {
            ("bakery", ExpandPos(-14.6f, 0.0f, 2.2f) + new Vector3(0, 8.8f, 0)),
            ("mill", ExpandPos(5.0f, 0.0f, -7.2f) + new Vector3(0, 7.8f, 0)),
            ("dairy", ExpandPos(-20.2f, 0.0f, 2.5f) + new Vector3(0, 6.2f, 0)),
            ("loom", ExpandPos(-7.2f, 0.0f, 16.2f) + new Vector3(0, 5.4f, 0)),
            ("jam_kitchen", ExpandPos(16.0f, 0.0f, -0.2f) + new Vector3(0, 6.2f, 0))
        };

        foreach (var w in workshops)
        {
            var starBadge = new MeshInstance3D
            {
                Name = $"UpgradeCrown_{w.Id}",
                Position = w.Pos,
                Mesh = new SphereMesh { Radius = 0.36f, Height = 0.72f },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = WindowGlow, EmissionEnabled = true, Emission = WindowGlow, EmissionEnergyMultiplier = 1.0f },
                Visible = false
            };
            parent.AddChild(starBadge);
            result.WorkshopUpgradeBadges[w.Id] = starBadge;
        }
    }

    public static void SpawnDecoration(Node3D parent, string kind, Vector3 pos)
    {
        switch (kind)
        {
            case "flower":
                GlbHelper.Spawn(parent, "res://assets/models/realistic/flower_gazania/flower_gazania.gltf", pos, Vector3.One * (1.15f * ModelScale));
                break;
            case "lantern":
                GlbHelper.Spawn(parent, "res://assets/models/realistic/wooden_lantern_01/wooden_lantern_01.gltf", pos, Vector3.One * (1.3f * ModelScale));
                break;
            case "bench":
                GlbHelper.Spawn(parent, "res://assets/models/realistic/painted_wooden_bench/painted_wooden_bench.gltf", pos, Vector3.One * (0.85f * ModelScale));
                break;
            case "tree":
                BuildOrganicTree(parent, $"DecoTree_{(int)pos.X}_{(int)pos.Z}", pos, "oak", 1.05f, (pos.X * 47f) % 360f);
                break;
        }
    }

    private static void BuildDairyAndLoom(Node3D parent, DioramaResult result)
    {
        var dairyPos = ExpandPos(-20.2f, 0.0f, 2.5f);
        var dairy = new Node3D { Name = "DairyBuilding", Position = dairyPos, Scale = Vector3.One * ModelScale };
        parent.AddChild(dairy);
        AddMatBox(dairy, "Base", new Vector3(0, 0.15f, 0), new Vector3(3.0f, 0.3f, 2.6f), _stonePbr!);
        AddMatBox(dairy, "Body", new Vector3(0, 1.05f, 0), new Vector3(2.7f, 1.5f, 2.3f), _plasterPbr!);
        var dairyRoof = PbrMaterialFactory.Create("clay_roof", CopperMatte, 0.5f);
        AddGabledRoof(dairy, "DairyRoof", 1.80f, 2.7f, 2.3f, 0.75f, 0.28f, dairyRoof, dairyRoof, _plasterPbr!, ridgeAlongX: true);
        AddCylinder(dairy, "MilkChurn1", new Vector3(1.65f, 0.35f, 0.5f), 0.2f, 0.65f, StoneLight);
        AddCylinder(dairy, "MilkChurn2", new Vector3(1.65f, 0.35f, -0.2f), 0.2f, 0.65f, CopperMatte);
        RegisterActionSpot(parent, result, "dairy", "Mandıra", dairyPos, 4.4f, 5.6f, "🧀 Mandıra", new Color("#FFD27D"));

        // Loom placed near Sheep Pen (wool -> fabric) with warm timber/terracotta roof
        var loomPos = ExpandPos(-7.2f, 0.0f, 16.2f);
        var loom = new Node3D { Name = "LoomWorkshop", Position = loomPos, Scale = Vector3.One * ModelScale };
        parent.AddChild(loom);
        AddMatBox(loom, "Deck", new Vector3(0, 0.1f, 0), new Vector3(3.0f, 0.2f, 2.4f), _oakPbr!);
        AddGabledRoof(loom, "LoomRoof", 1.62f, 2.85f, 2.2f, 0.62f, 0.26f, _roofPbr!, _roofDarkPbr!, _oakPbr!, ridgeAlongX: true);
        foreach (var px in new[] { -1.35f, 1.35f })
        {
            AddMatBox(loom, $"PostL_{px}", new Vector3(px, 0.9f, -1.0f), new Vector3(0.14f, 1.5f, 0.14f), _oakDarkPbr!);
            AddMatBox(loom, $"PostR_{px}", new Vector3(px, 0.9f, 1.0f), new Vector3(0.14f, 1.5f, 0.14f), _oakDarkPbr!);
        }
        GlbHelper.Spawn(loom, "res://assets/models/realistic/spinning_wheel_01/spinning_wheel_01.gltf", new Vector3(-0.35f, 0.2f, 0.15f), Vector3.One * 0.95f);
        AddCylinder(loom, "FabricRed", new Vector3(0.65f, 0.45f, 0.4f), 0.22f, 0.85f, Terracotta, rotZ: 90);
        RegisterActionSpot(parent, result, "loom", "Dokuma Tezgâhı", loomPos, 4.4f, 4.8f, "🧵 Dokuma", new Color("#FFE07A"));

        var jamPos = ExpandPos(16.0f, 0.0f, -0.2f);
        var jam = new Node3D { Name = "JamKitchen", Position = jamPos, Scale = Vector3.One * ModelScale };
        parent.AddChild(jam);
        AddMatBox(jam, "Base", new Vector3(0, 0.15f, 0), new Vector3(3.0f, 0.3f, 2.6f), _stonePbr!);
        AddMatBox(jam, "Body", new Vector3(0, 1.05f, 0), new Vector3(2.7f, 1.5f, 2.3f), _plasterPbr!);
        var jamRoofA = PbrMaterialFactory.Create("clay_roof", new Color("#C43E59"), 0.5f);
        var jamRoofB = PbrMaterialFactory.Create("clay_roof", new Color("#9C2F46"), 0.5f);
        AddGabledRoof(jam, "JamRoof", 1.80f, 2.7f, 2.3f, 0.78f, 0.28f, jamRoofA, jamRoofB, _plasterPbr!, ridgeAlongX: true);
        AddCylinder(jam, "CopperPot", new Vector3(-1.65f, 0.42f, 0.4f), 0.34f, 0.6f, CopperMatte);
        GlbHelper.Spawn(jam, "res://assets/models/realistic/food_apple_01/food_apple_01.gltf", new Vector3(-1.65f, 0.35f, -0.5f), Vector3.One * 2.2f);
        RegisterActionSpot(parent, result, "jam_kitchen", "Reçel ve Sos Atölyesi", jamPos, 4.4f, 5.6f, "🍓 Reçel", new Color("#FFB0C4"));
    }

    private static void BuildOrchardAndPond(Node3D parent, DioramaResult result)
    {
        foreach (var pos in new[] { new Vector3(13.0f, 0.76f, 15.2f), new Vector3(16.5f, 0.76f, 15.6f), new Vector3(20.0f, 0.76f, 15.8f) })
        {
            var ot = BuildOrganicTree(parent, $"OrchardTree_{pos.X:0}", ExpandPos(pos), "apple", 1.05f, pos.X * 19f);
            AddSphere(ot, $"FruitA_{pos.X}_{pos.Z}", new Vector3(0.42f, 2.05f, 0.42f), 0.11f, Terracotta);
            AddSphere(ot, $"FruitB_{pos.X}_{pos.Z}", new Vector3(-0.38f, 2.25f, 0.44f), 0.11f, new Color("#F2B830"));
            AddSphere(ot, $"FruitC_{pos.X}_{pos.Z}", new Vector3(0.15f, 2.45f, -0.38f), 0.10f, Terracotta);
        }
        RegisterActionSpot(parent, result, "orchard", "Elma Bahçesi", ExpandPos(16.5f, 0.76f, 15.6f), 4.6f, 6.2f, "🍎 Elma", new Color("#FFB0C4"));

        // Enlarged Scenic Balık Göleti (Interactive First-Person Fishing Pond fed by the irrigation canal)
        var pondPos = ExpandPos(1.6f, 0.03f, 17.4f);
        var pond = new Node3D { Name = "StonePond", Position = pondPos, Scale = Vector3.One * ModelScale };
        parent.AddChild(pond);
        pond.AddChild(new MeshInstance3D { Name = "PondBed", Position = new Vector3(0, -0.04f, 0), Mesh = new CylinderMesh { TopRadius = 3.28f, BottomRadius = 3.45f, Height = 0.12f, RadialSegments = 36 }, MaterialOverride = _stonePbr });
        var pondWaterShader = PbrMaterialFactory.CreateRiverWaterShader();
        pondWaterShader.SetShaderParameter("flow_speed", 0.18f);
        pondWaterShader.SetShaderParameter("wave_scale", 5.2f);
        pondWaterShader.SetShaderParameter("streak_strength", 0.24f);
        pondWaterShader.SetShaderParameter("shallow_color", new Color(0.20f, 0.72f, 0.80f, 0.86f));
        pondWaterShader.SetShaderParameter("deep_color", new Color(0.05f, 0.28f, 0.44f, 0.95f));
        pond.AddChild(new MeshInstance3D { Name = "PondWater", Position = new Vector3(0, 0.06f, 0), Mesh = new CylinderMesh { TopRadius = 2.95f, BottomRadius = 2.95f, Height = 0.08f, RadialSegments = 36 }, MaterialOverride = pondWaterShader });

        // Dense natural stone & mossy boulder rim strictly OUTSIDE the water edge (keeps pond interior clear!)
        var pondRng = new Random(77);
        for (var i = 0; i < 24; i++)
        {
            var ang = i * Mathf.Tau / 24f;
            if (ang > 2.68f && ang < 3.60f) continue; // Opening for wooden fishing dock on west bank
            if (ang > 5.05f && ang < 5.55f) continue; // Opening for incoming canal brook on north-east bank
            var rx = Mathf.Cos(ang) * (3.22f + (i % 2) * 0.14f);
            var rz = Mathf.Sin(ang) * (3.22f + ((i + 1) % 2) * 0.14f);
            AddMatBox(pond, $"PondStone_{i}", new Vector3(rx, 0.10f, rz), new Vector3(0.58f + (i % 3) * 0.12f, 0.24f + (i % 2) * 0.10f, 0.48f), _stonePbr!, rotY: Mathf.RadToDeg(ang));
            if (i % 4 == 0)
            {
                GlbHelper.Spawn(pond, "res://assets/models/realistic/rock_moss_set_01/rock_moss_set_01.gltf", new Vector3(rx * 1.16f, 0.05f, rz * 1.16f), Vector3.One * (0.24f + (float)pondRng.NextDouble() * 0.09f), rotYDeg: (float)pondRng.Next(0, 360));
            }
            if (i % 3 == 1)
            {
                GlbHelper.Spawn(pond, "res://assets/models/realistic/fern_02/fern_02.gltf", new Vector3(rx * 1.14f, 0.05f, rz * 1.14f), Vector3.One * 0.62f, rotYDeg: (float)pondRng.Next(0, 360));
            }
        }
        GlbHelper.Spawn(pond, "res://assets/models/realistic/boulder_01/boulder_01.gltf", new Vector3(3.45f, 0.06f, -1.85f), Vector3.One * 0.28f, rotYDeg: 35f);
        GlbHelper.Spawn(pond, "res://assets/models/realistic/boulder_01/boulder_01.gltf", new Vector3(3.35f, 0.06f, 1.95f), Vector3.One * 0.28f, rotYDeg: 140f);

        // Spacious Wooden Fishing Dock + back-corner lantern + stool + bucket (kova) + bait box & jar (yem) + resting fishing rod
        AddMatBox(pond, "PondDock", new Vector3(-2.65f, 0.20f, 0), new Vector3(2.05f, 0.09f, 1.65f), _oakPbr!);
        foreach (var dx in new[] { -3.48f, -1.80f })
            foreach (var dz in new[] { -0.68f, 0.68f })
                AddMatBox(pond, $"PondDockPost_{dx:0.0}_{dz:0.0}", new Vector3(dx, 0.12f, dz), new Vector3(0.11f, 0.42f, 0.11f), _oakDarkPbr!);

        // Warm wooden dock lantern post placed cleanly at far back-left corner (clear of first-person camera!)
        AddMatBox(pond, "DockLanternPost", new Vector3(-3.45f, 0.65f, -0.72f), new Vector3(0.08f, 0.90f, 0.08f), _oakDarkPbr!);
        GlbHelper.Spawn(pond, "res://assets/models/realistic/wooden_lantern_01/wooden_lantern_01.gltf", new Vector3(-3.45f, 1.08f, -0.72f), Vector3.One * 0.78f);

        AddCylinder(pond, "FishingStool", new Vector3(-3.32f, 0.34f, 0.42f), 0.18f, 0.22f, new Color("#8E5D38"));
        AddCylinder(pond, "FishBasket", new Vector3(-3.18f, 0.36f, -0.58f), 0.16f, 0.22f, new Color("#B8884A"));

        // Wooden Bucket (kova) with visible water fill right in front-left of the angler!
        GlbHelper.Spawn(pond, "res://assets/models/realistic/wooden_bucket_01/wooden_bucket_01.gltf", new Vector3(-2.00f, 0.25f, -0.44f), Vector3.One * 1.15f);
        pond.AddChild(new MeshInstance3D { Name = "DockBucketWater", Position = new Vector3(-2.00f, 0.56f, -0.44f), Mesh = new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.16f, Height = 0.03f, RadialSegments = 14 }, MaterialOverride = PbrMaterialFactory.CreateWater(RiverBlue, 0.94f) });

        // Bait Box & Earthworm Jar (yem) right next to the bucket, clearly visible in first-person view!
        GlbHelper.Spawn(pond, "res://assets/models/realistic/wooden_crate_01/wooden_crate_01.gltf", new Vector3(-2.02f, 0.25f, -0.02f), Vector3.One * 0.52f, rotYDeg: 18f);
        AddCylinder(pond, "BaitJar", new Vector3(-2.14f, 0.34f, -0.26f), 0.11f, 0.19f, new Color("#C86E48"));
        AddSphere(pond, "BaitSoil", new Vector3(-2.14f, 0.44f, -0.26f), 0.09f, new Color("#5E3D22"));
        AddMatBox(pond, "BaitWorm1", new Vector3(-2.12f, 0.50f, -0.24f), new Vector3(0.095f, 0.022f, 0.022f), new StandardMaterial3D { AlbedoColor = new Color("#E68B82") }, rotY: 28f);
        AddMatBox(pond, "BaitWorm2", new Vector3(-2.17f, 0.50f, -0.28f), new Vector3(0.085f, 0.020f, 0.020f), new StandardMaterial3D { AlbedoColor = new Color("#D97A70") }, rotY: -35f);

        result.PondRestingRod = AddMatBox(pond, "FishingRod", new Vector3(-1.42f, 0.52f, -0.34f), new Vector3(1.35f, 0.036f, 0.036f), _oakDarkPbr!, rotZ: 28f);

        // Lily pads with lotus blossoms across the enlarged pond
        AddCylinder(pond, "LilyPad1", new Vector3(-0.35f, 0.11f, 0.85f), 0.28f, 0.03f, ForestGreen);
        AddSphere(pond, "Lotus1", new Vector3(-0.35f, 0.15f, 0.85f), 0.09f, new Color("#F7A8C4"));
        AddCylinder(pond, "LilyPad2", new Vector3(0.95f, 0.11f, -0.75f), 0.26f, 0.03f, MeadowGreen);
        AddSphere(pond, "Lotus2", new Vector3(0.95f, 0.15f, -0.75f), 0.085f, new Color("#FFF5EE"));
        AddCylinder(pond, "LilyPad3", new Vector3(0.45f, 0.11f, 1.35f), 0.24f, 0.03f, ForestGreen);
        AddCylinder(pond, "LilyPad4", new Vector3(-0.85f, 0.11f, -1.25f), 0.25f, 0.03f, OliveGreen);
        AddSphere(pond, "Lotus4", new Vector3(-0.85f, 0.15f, -1.25f), 0.08f, new Color("#FFE699"));

        // 5 swimming fish (koi, carp, trout) circling smoothly at varied depths & radii
        for (var f = 0; f < 5; f++)
        {
            var fishPivot = new Node3D { Name = $"PondFishPivot_{f}", Position = new Vector3(0, 0.09f, 0), RotationDegrees = new Vector3(0, f * 72f, 0) };
            pond.AddChild(fishPivot);
            var fish = new Node3D { Name = $"PondFish_{f}", Position = new Vector3(0.85f + f * 0.34f, 0, 0) };
            fishPivot.AddChild(fish);
            var fishColor = f switch
            {
                0 => new Color("#E87A3E"),
                1 => new Color("#F2A83B"),
                2 => new Color("#D95B43"),
                3 => new Color("#F4F1EA"),
                _ => new Color("#5E8C9E")
            };
            AddSphere(fish, "Body", Vector3.Zero, 0.095f + (f % 2) * 0.02f, fishColor);
            AddMatBox(fish, "Tail", new Vector3(0, 0, -0.12f), new Vector3(0.035f, 0.09f, 0.11f), new StandardMaterial3D { AlbedoColor = fishColor });
            result.PondFishNodes.Add(fishPivot);
        }
        var ripple = new MeshInstance3D
        {
            Name = "PondRippleRing",
            Position = new Vector3(0.25f, 0.105f, -0.12f),
            Mesh = new TorusMesh { InnerRadius = 0.26f, OuterRadius = 0.30f, Rings = 18, RingSegments = 8 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.92f, 0.98f, 1.0f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f }
        };
        pond.AddChild(ripple);
        result.PondRippleRing = ripple;

        var ripple2 = new MeshInstance3D
        {
            Name = "PondRippleRing2",
            Position = new Vector3(1.15f, 0.105f, 0.72f),
            Mesh = new TorusMesh { InnerRadius = 0.22f, OuterRadius = 0.26f, Rings = 16, RingSegments = 8 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.92f, 0.98f, 1.0f, 0.45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f }
        };
        pond.AddChild(ripple2);
        result.PondRippleRing2 = ripple2;

        // First-person eye-view anchor coordinates positioned so player clearly sees bucket, bait, open pond & rod!
        result.PondDockEyePos = pondPos + new Vector3(-3.35f * ModelScale, 2.20f, 0.18f * ModelScale);
        result.PondLookTarget = pondPos + new Vector3(-0.35f * ModelScale, -0.15f, -0.10f * ModelScale);
        result.PondWaterSurfaceCenter = pondPos + new Vector3(0.15f * ModelScale, 0.11f * ModelScale, -0.08f * ModelScale);
        result.PondWaterSurfaceY = pondPos.Y + 0.11f * ModelScale;

        RegisterActionSpot(parent, result, "fishing_pond", "Balık Göleti", pondPos, 6.2f, 4.4f, "🎣 Balık Göleti", new Color("#7EE8FA"));

        BuildOrganicTree(parent, "GiantCinarTree", ExpandPos(-18.5f, 0, 7.2f), "oak", 1.48f, 25f);
    }

    private static Node3D BuildOrganicTree(Node3D parent, string name, Vector3 pos, string species, float scaleFactor, float rotYDeg, Color? foliageTint = null)
    {
        var tree = new Node3D
        {
            Name = name,
            Position = pos,
            RotationDegrees = new Vector3(0, rotYDeg, 0),
            Scale = Vector3.One * (ModelScale * scaleFactor)
        };
        parent.AddChild(tree);

        var (glbPath, baseScale, tint) = species switch
        {
            "pine"  => ("res://assets/models/nature/tree_pineTallA_detailed.glb", new Vector3(2.25f, 2.48f, 2.25f), foliageTint ?? new Color("#2D6B36")),
            "olive" => ("res://assets/models/nature/tree_oak.glb", new Vector3(2.22f, 2.08f, 2.22f), foliageTint ?? new Color("#5B7844")),
            "birch" => ("res://assets/models/nature/tree_detailed.glb", new Vector3(2.05f, 2.35f, 2.05f), foliageTint ?? new Color("#5BA13E")),
            "apple" => ("res://assets/models/nature/tree_oak.glb", new Vector3(2.15f, 2.08f, 2.15f), foliageTint ?? new Color("#428E36")),
            _       => ("res://assets/models/nature/tree_detailed.glb", new Vector3(2.35f, 2.32f, 2.35f), foliageTint ?? new Color("#347A31"))
        };

        var model = GlbHelper.Spawn(tree, glbPath, Vector3.Zero, baseScale, name: "TreeMesh");
        if (model is not null)
        {
            GlbHelper.TintFoliage(model, tint, swayStrength: species == "pine" ? 0.025f : 0.042f);
            return tree;
        }

        // Safe fallback if GLB ever missing
        tree.AddChild(new MeshInstance3D { Name = "Trunk", Position = new Vector3(0, 0.85f, 0), Mesh = new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.22f, Height = 1.7f, RadialSegments = 10 }, MaterialOverride = _barkPbr });
        tree.AddChild(new MeshInstance3D { Name = "Canopy_0", Position = new Vector3(0, 2.1f, 0), Mesh = new SphereMesh { Radius = 1.05f, Height = 1.8f, RadialSegments = 12, Rings = 8 }, MaterialOverride = PbrMaterialFactory.Create("meadow_grass", tint, 0.85f, 0.88f, 0.45f) });
        return tree;
    }

    private static void BuildLivingButterflies(Node3D parent, DioramaResult result)
    {
        var orbit = new Node3D { Name = "ButterfliesOrbit", Position = ExpandPos(0, 2.8f, 3.0f), Scale = Vector3.One * ModelScale };
        parent.AddChild(orbit);
        result.ButterfliesOrbit = orbit;

        var colors = new[] { WindowGlow, new Color("#E66C7D"), new Color("#A9DCE3"), new Color("#F2C14E") };
        for (var i = 0; i < 4; i++)
        {
            var angle = i * Mathf.Pi * 0.5f;
            AddBox(orbit, $"Butterfly_{i}", new Vector3(Mathf.Cos(angle) * 4.5f, (i % 2) * 0.6f, Mathf.Sin(angle) * 4.5f), new Vector3(0.18f, 0.04f, 0.14f), colors[i]);
        }

        // Soaring valley birds circling gracefully high above the valley
        var birdsOrbit = new Node3D { Name = "ValleyBirdsOrbit", Position = ExpandPos(0, 14.5f, 0), Scale = Vector3.One * ModelScale };
        parent.AddChild(birdsOrbit);
        result.ValleyBirdsOrbit = birdsOrbit;
        for (var b = 0; b < 3; b++)
        {
            var bAngle = b * Mathf.Tau / 3f;
            var bird = new Node3D
            {
                Name = $"ValleyBird_{b}",
                Position = new Vector3(Mathf.Cos(bAngle) * 12.0f, (b % 2) * 1.4f, Mathf.Sin(bAngle) * 12.0f),
                RotationDegrees = new Vector3(0, -Mathf.RadToDeg(bAngle), 0)
            };
            birdsOrbit.AddChild(bird);
            AddBox(bird, "Body", Vector3.Zero, new Vector3(0.16f, 0.12f, 0.42f), WarmCream);
            AddBox(bird, "WingL", new Vector3(-0.32f, 0.06f, 0), new Vector3(0.56f, 0.04f, 0.18f), WarmCream).RotationDegrees = new Vector3(0, 0, 14f);
            AddBox(bird, "WingR", new Vector3(0.32f, 0.06f, 0), new Vector3(0.56f, 0.04f, 0.18f), WarmCream).RotationDegrees = new Vector3(0, 0, -14f);
        }

        // Golden Hour sunbeam dust / pollen motes drifting across the valley
        parent.AddChild(new GpuParticles3D
        {
            Name = "ValleyPollenMotes",
            Position = ExpandPos(0, 2.2f, 2.0f),
            Amount = 48,
            Lifetime = 4.5f,
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = new Vector3(38f, 3.5f, 32f),
                Direction = new Vector3(0.3f, 0.1f, 0.2f),
                Spread = 45f,
                InitialVelocityMin = 0.25f,
                InitialVelocityMax = 0.65f,
                Gravity = Vector3.Zero,
                ScaleMin = 0.6f,
                ScaleMax = 1.2f
            },
            DrawPass1 = new SphereMesh { Radius = 0.045f, Height = 0.09f, RadialSegments = 6, Rings = 4, Material = new StandardMaterial3D { AlbedoColor = new Color(1.0f, 0.92f, 0.65f, 0.7f), EmissionEnabled = true, Emission = new Color("#FFE48F"), EmissionEnergyMultiplier = 0.9f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha } }
        });

        // Dynamic Rain particles (toggled by weather system)
        var rain = new GpuParticles3D
        {
            Name = "RainParticles",
            Position = ExpandPos(0, 18.0f, 2.0f),
            Amount = 220,
            Lifetime = 1.15f,
            Emitting = false,
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = new Vector3(44f, 0.5f, 38f),
                Direction = new Vector3(-0.08f, -1.0f, 0.04f),
                Spread = 3f,
                InitialVelocityMin = 15.0f,
                InitialVelocityMax = 20.0f,
                Gravity = Vector3.Zero
            },
            DrawPass1 = new BoxMesh
            {
                Size = new Vector3(0.03f, 0.68f, 0.03f),
                Material = new StandardMaterial3D { AlbedoColor = new Color(0.74f, 0.88f, 1.0f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha }
            }
        };
        parent.AddChild(rain);
        result.RainParticles = rain;
    }

    private static void BuildFarmBell(Node3D parent, Vector3 origin, DioramaResult result)
    {
        var bell = new Node3D { Name = "FarmBell", Position = origin, Scale = Vector3.One * ModelScale };
        parent.AddChild(bell);
        AddMatBox(bell, "BellPlinth", new Vector3(0, 0.08f, 0), new Vector3(1.1f, 0.16f, 0.7f), _stonePbr!);
        AddMatBox(bell, "PostL", new Vector3(-0.38f, 0.78f, 0), new Vector3(0.11f, 1.32f, 0.11f), _oakDarkPbr!);
        AddMatBox(bell, "PostR", new Vector3(0.38f, 0.78f, 0), new Vector3(0.11f, 1.32f, 0.11f), _oakDarkPbr!);
        AddMatBox(bell, "Crossbeam", new Vector3(0, 1.44f, 0), new Vector3(1.05f, 0.12f, 0.16f), _oakPbr!);
        bell.AddChild(new MeshInstance3D
        {
            Name = "BrassBell",
            Position = new Vector3(0, 1.12f, 0),
            Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.22f, Height = 0.34f, RadialSegments = 16 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = WindowGlow, Metallic = 0.65f, Roughness = 0.28f }
        });
        RegisterActionSpot(parent, result, "farm_bell", "Bereket Çanı", origin, 2.8f, 3.6f, "🔔 Çan", WindowGlow);
    }

    private static void AddGabledRoof(
        Node3D parent,
        string name,
        float eaveY,
        float wallW,
        float wallD,
        float peakH,
        float overhang,
        Material roofMat,
        Material roofDarkMat,
        Material gableWallMat,
        bool ridgeAlongX = true)
    {
        var grp = new Node3D { Name = name };
        parent.AddChild(grp);

        var halfSpan = (ridgeAlongX ? wallD : wallW) * 0.5f;
        var halfLen = (ridgeAlongX ? wallW : wallD) * 0.5f;
        var slopeAngleRad = Mathf.Atan2(peakH, halfSpan);
        var slopeAngleDeg = Mathf.RadToDeg(slopeAngleRad);
        var slopeHalfRun = halfSpan + overhang;
        var slopeLen = slopeHalfRun / Mathf.Cos(slopeAngleRad);
        var midY = eaveY + peakH * 0.5f - (overhang * 0.5f * Mathf.Tan(slopeAngleRad));
        var midOffset = slopeHalfRun * 0.5f;
        var fullLen = (halfLen + overhang) * 2.0f;

        if (ridgeAlongX)
        {
            AddMatBox(grp, "SlopeN", new Vector3(0, midY, -midOffset), new Vector3(fullLen, 0.14f, slopeLen), roofMat, rotX: -slopeAngleDeg);
            AddMatBox(grp, "SlopeS", new Vector3(0, midY, midOffset), new Vector3(fullLen, 0.14f, slopeLen), roofDarkMat, rotX: slopeAngleDeg);
            AddMatBox(grp, "RidgeBeam", new Vector3(0, eaveY + peakH + 0.04f, 0), new Vector3(fullLen + 0.08f, 0.16f, 0.20f), _oakDarkPbr!);
        }
        else
        {
            AddMatBox(grp, "SlopeW", new Vector3(-midOffset, midY, 0), new Vector3(slopeLen, 0.14f, fullLen), roofMat, rotZ: slopeAngleDeg);
            AddMatBox(grp, "SlopeE", new Vector3(midOffset, midY, 0), new Vector3(slopeLen, 0.14f, fullLen), roofDarkMat, rotZ: -slopeAngleDeg);
            AddMatBox(grp, "RidgeBeam", new Vector3(0, eaveY + peakH + 0.04f, 0), new Vector3(0.20f, 0.16f, fullLen + 0.08f), _oakDarkPbr!);
        }

        // Exact watertight triangular gable walls
        var dblGable = (Material)gableWallMat.Duplicate();
        if (dblGable is StandardMaterial3D stdGable)
            stdGable.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var endSign in new[] { -1f, 1f })
        {
            var endCoord = endSign * (halfLen - 0.03f);
            var v0 = ridgeAlongX ? new Vector3(endCoord, eaveY, -halfSpan) : new Vector3(-halfSpan, eaveY, endCoord);
            var v1 = ridgeAlongX ? new Vector3(endCoord, eaveY, halfSpan) : new Vector3(halfSpan, eaveY, endCoord);
            var v2 = ridgeAlongX ? new Vector3(endCoord, eaveY + peakH, 0) : new Vector3(0, eaveY + peakH, endCoord);
            var n = ridgeAlongX ? new Vector3(endSign, 0, 0) : new Vector3(0, 0, endSign);
            st.SetUV(new Vector2(0, 0)); st.SetNormal(n); st.AddVertex(v0);
            st.SetUV(new Vector2(1, 0)); st.SetNormal(n); st.AddVertex(v1);
            st.SetUV(new Vector2(0.5f, 1)); st.SetNormal(n); st.AddVertex(v2);
        }
        grp.AddChild(new MeshInstance3D { Name = "Gables", Mesh = st.Commit(), MaterialOverride = dblGable });
    }

    private static MeshInstance3D AddMatBox(Node3D parent, string name, Vector3 pos, Vector3 size, Material mat, float rotX = 0, float rotY = 0, float rotZ = 0)
    {
        var mesh = new MeshInstance3D
        {
            Name = name,
            Position = pos,
            RotationDegrees = new Vector3(rotX, rotY, rotZ),
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = mat
        };
        parent.AddChild(mesh);
        return mesh;
    }

    private static MeshInstance3D AddBox(Node3D parent, string name, Vector3 pos, Vector3 size, Color color, float roughness = 0.88f, float metallic = 0.0f)
    {
        return AddMatBox(parent, name, pos, size, new StandardMaterial3D { AlbedoColor = color, Roughness = roughness, Metallic = metallic });
    }

    private static void AddCylinder(Node3D parent, string name, Vector3 pos, float radius, float height, Color color, float roughness = 0.88f, float rotZ = 0)
    {
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Position = pos,
            RotationDegrees = new Vector3(0, 0, rotZ),
            Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = 18 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = roughness }
        });
    }

    private static void AddSphere(Node3D parent, string name, Vector3 pos, float radius, Color color, int radSeg = 16, int rings = 10)
    {
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Position = pos,
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = radSeg, Rings = rings },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.86f }
        });
    }

    private static void AddEmissiveBox(Node3D parent, string name, Vector3 pos, Vector3 size, Color glowColor)
    {
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Position = pos,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = glowColor, EmissionEnabled = true, Emission = glowColor, EmissionEnergyMultiplier = 1.25f }
        });
    }
}
