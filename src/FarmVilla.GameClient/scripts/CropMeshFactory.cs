using System.Collections.Generic;
using FarmVilla.Core.Crops;
using Godot;

namespace FarmVilla.GameClient;

/// <summary>
/// Builds distinct, recognizable 3D plant/crop visuals for every crop in Farm Villa
/// (Carrot, Wheat, Corn, Tomato, Strawberry, Eggplant, Pumpkin) across growth stages.
/// </summary>
public static class CropMeshFactory
{
    private static readonly Color LeafGreen = new("#44B834");
    private static readonly Color DarkLeaf = new("#288624");
    private static readonly Color WheatGold = new("#F7C631");
    private static readonly Color CarrotOrange = new("#FF7A18");
    private static readonly Color TomatoRed = new("#F53224");
    private static readonly Color StrawberryRed = new("#F22448");
    private static readonly Color EggplantPurple = new("#822FD4");
    private static readonly Color PumpkinOrange = new("#FF8014");
    private static readonly Color CornYellow = new("#FFE436");
    private static readonly Color SeedBrown = new("#996B3D");

    // 4 plant slots per raised bed (2x2 or 3-row)
    private static readonly Vector3[] RowOffsets =
    {
        new(-0.42f, 0, -0.42f), new(0.0f, 0, -0.42f), new(0.42f, 0, -0.42f),
        new(-0.42f, 0,  0.00f), new(0.0f, 0,  0.00f), new(0.42f, 0,  0.00f),
        new(-0.42f, 0,  0.42f), new(0.0f, 0,  0.42f), new(0.42f, 0,  0.42f)
    };

    public static void RebuildPlantGroup(Node3D group, string cropId, CropStage stage, bool isDry)
    {
        foreach (var child in group.GetChildren())
        {
            child.QueueFree();
        }

        if (stage == CropStage.Empty)
        {
            group.Visible = false;
            return;
        }

        group.Visible = true;
        var leafColor = isDry ? new Color("#9E8E3E") : LeafGreen;

        if (stage == CropStage.Planted)
        {
            foreach (var offset in RowOffsets)
            {
                AddSphere(group, offset + new Vector3(0, 0.04f, 0), 0.07f, SeedBrown);
            }
            return;
        }

        if (stage == CropStage.Sprout)
        {
            foreach (var offset in RowOffsets)
            {
                AddBox(group, offset + new Vector3(-0.05f, 0.12f, 0), new Vector3(0.12f, 0.04f, 0.06f), leafColor, rotZ: 25);
                AddBox(group, offset + new Vector3(0.05f, 0.12f, 0), new Vector3(0.12f, 0.04f, 0.06f), leafColor, rotZ: -25);
            }
            return;
        }

        var mature = stage == CropStage.ReadyToHarvest;

        // Layer stylized growing foliage/stakes/vines AND textured Kenney .glb hero crops together
        switch (cropId)
        {
            case "carrot":
                BuildCarrots(group, leafColor, mature);
                break;
            case "wheat":
                if (!TrySpawnKenneyCrop(group, cropId, mature))
                    BuildWheat(group, leafColor, mature);
                else if (mature)
                    BuildWheatAccent(group);
                break;
            case "corn":
                if (!TrySpawnKenneyCrop(group, cropId, mature))
                    BuildCorn(group, leafColor, mature);
                break;
            case "tomato":
                BuildTomatoes(group, leafColor, mature);
                break;
            case "strawberry":
                BuildStrawberries(group, leafColor, mature);
                break;
            case "eggplant":
                BuildEggplants(group, leafColor, mature);
                break;
            case "pumpkin":
                BuildPumpkins(group, leafColor, mature);
                break;
            default:
                BuildWheat(group, leafColor, mature);
                break;
        }

        if (stage is CropStage.Growing or CropStage.ReadyToHarvest)
            GlbHelper.ApplyWindSway(group, 0.042f, leavesOnly: false);
    }

    private static void BuildWheatAccent(Node3D group)
    {
        // Add golden wheat ear spheres subtly on central row for extra silhouette fullness
        foreach (var offset in new[] { RowOffsets[1], RowOffsets[4], RowOffsets[7] })
        {
            AddCylinder(group, offset + new Vector3(0, 0.28f, 0), 0.03f, 0.56f, WheatGold);
            AddSphere(group, offset + new Vector3(0, 0.58f, 0), 0.06f, WheatGold);
        }
    }

    private static bool TrySpawnKenneyCrop(Node3D group, string cropId, bool mature)
    {
        // Use real imported Kenney 3D crop/food .glb models
        if (cropId == "wheat")
        {
            var path = mature ? "res://assets/models/nature/crops_wheatStageB.glb" : "res://assets/models/nature/crops_wheatStageA.glb";
            var spawned = false;
            foreach (var pos in RowOffsets)
            {
                if (GlbHelper.Spawn(group, path, pos, new Vector3(1.32f, 1.38f, 1.32f), rotYDeg: pos.X * 45f) is not null)
                    spawned = true;
            }
            return spawned;
        }

        if (cropId == "corn")
        {
            var path = mature ? "res://assets/models/nature/crops_cornStageD.glb" : "res://assets/models/nature/crops_cornStageB.glb";
            var spawned = false;
            foreach (var pos in new[] { RowOffsets[0], RowOffsets[2], RowOffsets[3], RowOffsets[5], RowOffsets[6], RowOffsets[8] })
            {
                if (GlbHelper.Spawn(group, path, pos, new Vector3(1.22f, 1.28f, 1.22f), rotYDeg: pos.Z * 50f) is not null)
                    spawned = true;
            }
            return spawned;
        }

        if (!mature)
        {
            var leafPath = "res://assets/models/nature/crops_leafsStageB.glb";
            var spawned = false;
            foreach (var pos in new[] { new Vector3(-0.4f, 0, -0.4f), new Vector3(0.4f, 0, -0.4f), new Vector3(-0.4f, 0, 0.4f), new Vector3(0.4f, 0, 0.4f) })
            {
                if (GlbHelper.Spawn(group, leafPath, pos, new Vector3(1.1f, 1.1f, 1.1f)) is not null)
                    spawned = true;
            }
            return spawned;
        }

        var maturePath = cropId switch
        {
            "carrot" => "res://assets/models/crops/carrot.glb",
            "tomato" => "res://assets/models/crops/tomato.glb",
            "strawberry" => "res://assets/models/crops/strawberry.glb",
            "eggplant" => "res://assets/models/crops/eggplant.glb",
            "pumpkin" => "res://assets/models/crops/pumpkin.glb",
            _ => null
        };
        if (maturePath is null) return false;

        var ok = false;
        var scale = cropId == "pumpkin" ? new Vector3(0.9f, 0.9f, 0.9f) : new Vector3(0.85f, 0.85f, 0.85f);
        var positions = cropId == "pumpkin"
            ? new[] { new Vector3(-0.38f, 0.14f, -0.25f), new Vector3(0.38f, 0.14f, 0.28f) }
            : new[] { new Vector3(-0.45f, 0.12f, -0.45f), new Vector3(0.45f, 0.12f, -0.45f), new Vector3(-0.45f, 0.12f, 0.45f), new Vector3(0.45f, 0.12f, 0.45f) };

        foreach (var pos in positions)
        {
            if (GlbHelper.Spawn(group, maturePath, pos, scale, rotYDeg: (pos.X * 60f)) is not null)
                ok = true;
        }
        return ok;
    }

    private static void BuildCarrots(Node3D group, Color leafColor, bool mature)
    {
        foreach (var offset in RowOffsets)
        {
            if (mature)
            {
                // Vibrant orange carrot crown peeking visibly above dark tilled soil
                AddCylinder(group, offset + new Vector3(0, 0.08f, 0), 0.11f, 0.14f, CarrotOrange);
                AddSphere(group, offset + new Vector3(0, 0.14f, 0), 0.105f, CarrotOrange);
            }
            // Lush feathery green tops arranged in radiating sprigs
            AddBox(group, offset + new Vector3(-0.06f, 0.28f, 0), new Vector3(0.06f, 0.28f, 0.18f), leafColor, rotZ: 22);
            AddBox(group, offset + new Vector3(0.06f, 0.28f, 0), new Vector3(0.06f, 0.28f, 0.18f), DarkLeaf, rotZ: -22);
            AddBox(group, offset + new Vector3(0, 0.30f, 0.05f), new Vector3(0.16f, 0.26f, 0.06f), leafColor, rotX: 18);
            AddSphere(group, offset + new Vector3(0, 0.34f, 0), 0.09f, leafColor);
        }
    }

    private static void BuildWheat(Node3D group, Color leafColor, bool mature)
    {
        var stalkColor = mature ? WheatGold : leafColor;
        var height = mature ? 0.64f : 0.40f;
        foreach (var offset in RowOffsets)
        {
            AddCylinder(group, offset + new Vector3(-0.08f, height * 0.5f, -0.04f), 0.026f, height, stalkColor);
            AddCylinder(group, offset + new Vector3(0.00f, height * 0.52f, 0.06f), 0.026f, height * 1.02f, stalkColor);
            AddCylinder(group, offset + new Vector3(0.08f, height * 0.48f, -0.02f), 0.026f, height * 0.95f, stalkColor);
            if (mature)
            {
                AddSphere(group, offset + new Vector3(-0.08f, height + 0.04f, -0.04f), 0.055f, WheatGold);
                AddSphere(group, offset + new Vector3(0.00f, height * 1.02f + 0.05f, 0.06f), 0.060f, WheatGold);
                AddSphere(group, offset + new Vector3(0.08f, height * 0.95f + 0.04f, -0.02f), 0.055f, WheatGold);
            }
        }
    }

    private static void BuildCorn(Node3D group, Color leafColor, bool mature)
    {
        var height = mature ? 0.85f : 0.55f;
        foreach (var offset in new[] { RowOffsets[0], RowOffsets[2], RowOffsets[4], RowOffsets[6], RowOffsets[8] })
        {
            AddCylinder(group, offset + new Vector3(0, height * 0.5f, 0), 0.045f, height, leafColor);
            AddBox(group, offset + new Vector3(0.14f, height * 0.45f, 0), new Vector3(0.24f, 0.04f, 0.08f), DarkLeaf, rotZ: -25);
            AddBox(group, offset + new Vector3(-0.14f, height * 0.55f, 0), new Vector3(0.24f, 0.04f, 0.08f), DarkLeaf, rotZ: 25);
            if (mature)
            {
                AddCylinder(group, offset + new Vector3(0.08f, height * 0.52f, 0.06f), 0.055f, 0.22f, CornYellow, rotZ: -15);
                AddSphere(group, offset + new Vector3(0, height + 0.06f, 0), 0.06f, WheatGold);
            }
        }
    }

    private static void BuildTomatoes(Node3D group, Color leafColor, bool mature)
    {
        foreach (var offset in new[] { RowOffsets[0], RowOffsets[2], RowOffsets[6], RowOffsets[8] })
        {
            // Wooden stake
            AddCylinder(group, offset + new Vector3(0, 0.34f, 0), 0.03f, 0.68f, SeedBrown);
            // Bushy leaves
            AddSphere(group, offset + new Vector3(0, 0.32f, 0), 0.24f, leafColor);
            AddSphere(group, offset + new Vector3(0.08f, 0.44f, 0.06f), 0.18f, DarkLeaf);
            if (mature)
            {
                AddSphere(group, offset + new Vector3(0.18f, 0.34f, 0.14f), 0.075f, TomatoRed);
                AddSphere(group, offset + new Vector3(-0.16f, 0.28f, 0.15f), 0.075f, TomatoRed);
                AddSphere(group, offset + new Vector3(0.04f, 0.46f, -0.16f), 0.07f, TomatoRed);
            }
        }
    }

    private static void BuildStrawberries(Node3D group, Color leafColor, bool mature)
    {
        foreach (var offset in RowOffsets)
        {
            AddSphere(group, offset + new Vector3(0, 0.11f, 0), 0.17f, leafColor);
            if (mature)
            {
                AddSphere(group, offset + new Vector3(0.11f, 0.10f, 0.09f), 0.055f, StrawberryRed);
                AddSphere(group, offset + new Vector3(-0.11f, 0.10f, 0.08f), 0.055f, StrawberryRed);
                AddSphere(group, offset + new Vector3(0.0f, 0.13f, -0.11f), 0.055f, StrawberryRed);
            }
            else
            {
                AddSphere(group, offset + new Vector3(0.09f, 0.16f, 0.07f), 0.042f, Colors.White);
                AddSphere(group, offset + new Vector3(-0.08f, 0.15f, -0.06f), 0.038f, Colors.White);
            }
        }
    }

    private static void BuildEggplants(Node3D group, Color leafColor, bool mature)
    {
        foreach (var offset in new[] { RowOffsets[0], RowOffsets[2], RowOffsets[4], RowOffsets[6], RowOffsets[8] })
        {
            AddSphere(group, offset + new Vector3(0, 0.22f, 0), 0.21f, DarkLeaf);
            if (mature)
            {
                AddCylinder(group, offset + new Vector3(0.14f, 0.17f, 0.12f), 0.06f, 0.18f, EggplantPurple);
                AddCylinder(group, offset + new Vector3(-0.13f, 0.17f, 0.10f), 0.06f, 0.18f, EggplantPurple);
            }
            else
            {
                AddSphere(group, offset + new Vector3(0.10f, 0.30f, 0.10f), 0.045f, new Color("#B56BFF"));
                AddSphere(group, offset + new Vector3(-0.09f, 0.28f, -0.09f), 0.04f, new Color("#B56BFF"));
            }
        }
    }

    private static void BuildPumpkins(Node3D group, Color leafColor, bool mature)
    {
        // Sprawling vines + 3 large pumpkins per bed (or golden blossoms while growing)
        AddBox(group, new Vector3(0, 0.05f, 0), new Vector3(1.32f, 0.04f, 0.08f), leafColor);
        AddBox(group, new Vector3(0, 0.05f, 0), new Vector3(0.08f, 0.04f, 1.32f), leafColor);

        foreach (var pos in new[] { new Vector3(-0.40f, 0, -0.34f), new Vector3(0.04f, 0, 0.02f), new Vector3(0.40f, 0, 0.34f) })
        {
            AddSphere(group, pos + new Vector3(0.20f, 0.11f, 0), 0.15f, DarkLeaf);
            if (mature)
            {
                AddSphere(group, pos + new Vector3(0, 0.19f, 0), 0.22f, PumpkinOrange);
                AddCylinder(group, pos + new Vector3(0, 0.41f, 0), 0.032f, 0.11f, DarkLeaf);
            }
            else
            {
                AddSphere(group, pos + new Vector3(0, 0.14f, 0), 0.075f, new Color("#F6D04D"));
            }
        }
    }

    private static void AddBox(Node3D parent, Vector3 pos, Vector3 size, Color color, float rotX = 0, float rotZ = 0)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = pos,
            RotationDegrees = new Vector3(rotX, 0, rotZ),
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.8f }
        });
    }

    private static void AddCylinder(Node3D parent, Vector3 pos, float radius, float height, Color color, float rotZ = 0)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = pos,
            RotationDegrees = new Vector3(0, 0, rotZ),
            Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = 16 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.8f }
        });
    }

    private static void AddCone(Node3D parent, Vector3 pos, float radius, float height, Color color, bool flip = false)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = pos,
            RotationDegrees = flip ? new Vector3(180, 0, 0) : Vector3.Zero,
            Mesh = new CylinderMesh { TopRadius = 0.01f, BottomRadius = radius, Height = height, RadialSegments = 16 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.8f }
        });
    }

    private static void AddSphere(Node3D parent, Vector3 pos, float radius, Color color)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = pos,
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = 16, Rings = 12 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.82f }
        });
    }
}
