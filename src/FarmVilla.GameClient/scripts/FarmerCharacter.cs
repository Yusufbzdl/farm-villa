using System;
using Godot;

namespace FarmVilla.GameClient;

public enum FarmerWorkTool
{
    Hoe,
    WateringCan,
    Seed,
    Harvest
}

/// <summary>
/// 3D stylized Farmer avatar (1.75m human scale) with NavigationAgent3D pathfinding,
/// edge-stop alignment, and tool action animations.
/// </summary>
public partial class FarmerCharacter : Node3D
{
    private Node3D _visualRoot = null!;
    private NavigationAgent3D _navAgent = null!;
    private Node3D? _toolProp;
    private Node3D? _wateringCanProp;
    private Node3D? _heldAccessoryRoot;
    private Node3D? _flowerCrownNode;
    private StandardMaterial3D _outfitFabricMat = null!;
    private StandardMaterial3D _outfitAccentMat = null!;
    private StandardMaterial3D _hatStrawMat = null!;
    private StandardMaterial3D _hatRibbonMat = null!;
    private StandardMaterial3D _shoeMat = null!;
    private readonly System.Collections.Generic.List<MeshInstance3D> _stilettoMeshes = new();
    private FarmerWorkTool _activeWorkTool = FarmerWorkTool.Hoe;
    private Vector3 _targetPos;
    private Vector3 _faceTargetPos;
    private Action? _onArrive;
    private bool _hasTarget;
    private double _actionTimer;
    private double _idleTime;
    private double _patrolCooldown = 5.0;
    private int _patrolIndex;

    private static readonly Vector3[] CozyWaypoints =
    {
        new(-0.2f * 2.4f, 0.0f, 2.2f * 2.4f),
        new(1.5f * 2.4f, 0.0f, 2.8f * 2.4f),
        new(1.1f * 2.4f, 0.0f, 0.4f * 2.4f),
        new(-1.2f * 2.4f, 0.0f, 1.5f * 2.4f)
    };

    public static FarmerCharacter Create(Node3D parent)
    {
        var farmer = new FarmerCharacter
        {
            Name = "FarmerCharacter",
            Position = new Vector3(0.35f * 2.4f, 0.02f, 1.95f * 2.4f),
            RotationDegrees = new Vector3(0, 40f, 0),
            Scale = Vector3.One * 1.32f // 1.75m real-world human scale
        };
        farmer._targetPos = farmer.Position;
        farmer._faceTargetPos = farmer.Position + Vector3.Forward;

        farmer._navAgent = new NavigationAgent3D
        {
            Name = "FarmerNavAgent",
            PathDesiredDistance = 0.35f,
            TargetDesiredDistance = 0.25f,
            Radius = 0.45f
        };
        farmer.AddChild(farmer._navAgent);
        farmer.BuildVisuals();
        parent.AddChild(farmer);
        return farmer;
    }

    private void BuildVisuals()
    {
        _visualRoot = new Node3D { Name = "VisualRoot" };
        AddChild(_visualRoot);

        // Soft ground shadow disc
        var shadow = new MeshInstance3D
        {
            Position = new Vector3(0, 0.03f, 0),
            Mesh = new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.36f, Height = 0.02f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.08f, 0.06f, 0.04f, 0.38f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 1f
            }
        };
        _visualRoot.AddChild(shadow);

        // Spawn Kenney Mini-Character female base elevated slightly onto high heels
        var glb = GlbHelper.Spawn(_visualRoot, "res://assets/models/characters/character-female-a.glb", new Vector3(0, 0.09f, 0), Vector3.One * 1.45f, 0f, "CharacterModel");
        if (glb is not null)
            GlbHelper.TryPlayAnimation(glb, "idle");
        _outfitFabricMat = new StandardMaterial3D { AlbedoColor = new Color("#F06292"), Roughness = 0.72f };
        _outfitAccentMat = new StandardMaterial3D { AlbedoColor = new Color("#D81B60"), Roughness = 0.35f, Metallic = 0.15f };
        _shoeMat = new StandardMaterial3D { AlbedoColor = new Color("#D81B60"), Roughness = 0.30f, Metallic = 0.18f };

        // Flared farm dress & bodice over character base
        _visualRoot.AddChild(new MeshInstance3D
        {
            Name = "PinkBodice",
            Position = new Vector3(0, 0.74f, 0),
            Mesh = new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.20f, Height = 0.34f, RadialSegments = 16 },
            MaterialOverride = _outfitFabricMat
        });
        _visualRoot.AddChild(new MeshInstance3D
        {
            Name = "PinkSkirt",
            Position = new Vector3(0, 0.48f, 0),
            Mesh = new CylinderMesh { TopRadius = 0.19f, BottomRadius = 0.31f, Height = 0.28f, RadialSegments = 18 },
            MaterialOverride = _outfitFabricMat
        });
        _visualRoot.AddChild(new MeshInstance3D
        {
            Name = "PinkBelt",
            Position = new Vector3(0, 0.60f, 0),
            Mesh = new CylinderMesh { TopRadius = 0.205f, BottomRadius = 0.205f, Height = 0.05f, RadialSegments = 16 },
            MaterialOverride = _outfitAccentMat
        });

        // Shoes (high heels by default; stilettos hide smoothly when wearing boots)
        _stilettoMeshes.Clear();
        foreach (var sideX in new[] { -0.105f, 0.105f })
        {
            var shoe = new Node3D { Name = sideX < 0 ? "HighHeelL" : "HighHeelR", Position = new Vector3(sideX, 0f, 0.01f) };
            _visualRoot.AddChild(shoe);
            var heel = new MeshInstance3D
            {
                Name = "StilettoHeel",
                Position = new Vector3(0, 0.055f, -0.055f),
                Mesh = new CylinderMesh { TopRadius = 0.024f, BottomRadius = 0.014f, Height = 0.11f, RadialSegments = 10 },
                MaterialOverride = _shoeMat
            };
            _stilettoMeshes.Add(heel);
            shoe.AddChild(heel);
            shoe.AddChild(new MeshInstance3D
            {
                Name = "ShoeUpper",
                Position = new Vector3(0, 0.055f, 0.03f),
                RotationDegrees = new Vector3(22f, 0, 0),
                Mesh = new BoxMesh { Size = new Vector3(0.10f, 0.055f, 0.20f) },
                MaterialOverride = _shoeMat
            });
            shoe.AddChild(new MeshInstance3D
            {
                Name = "ToeTip",
                Position = new Vector3(0, 0.025f, 0.12f),
                Mesh = new SphereMesh { Radius = 0.045f, Height = 0.06f, RadialSegments = 10, Rings = 6 },
                MaterialOverride = _shoeMat
            });
        }

        if (glb is null)
        {
            var head = new MeshInstance3D
            {
                Position = new Vector3(0, 1.24f, 0),
                Mesh = new SphereMesh { Radius = 0.22f },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#F2C49B"), Roughness = 0.72f }
            };
            _visualRoot.AddChild(head);
        }

        // Woven Straw Farmer Hat seated snugly on head with customizable ribbon & flower crown
        var hatRoot = new Node3D { Name = "StrawHat", Position = new Vector3(0, 1.13f, 0) };
        _hatStrawMat = new StandardMaterial3D { AlbedoColor = new Color("#E4BF64"), Roughness = 0.85f };
        _hatRibbonMat = new StandardMaterial3D { AlbedoColor = new Color("#EC407A"), Roughness = 0.72f };
        var brim = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.44f, BottomRadius = 0.48f, Height = 0.05f },
            MaterialOverride = _hatStrawMat
        };
        var crown = new MeshInstance3D
        {
            Position = new Vector3(0, 0.12f, 0),
            Mesh = new CylinderMesh { TopRadius = 0.21f, BottomRadius = 0.26f, Height = 0.22f },
            MaterialOverride = _hatStrawMat
        };
        var ribbon = new MeshInstance3D
        {
            Position = new Vector3(0, 0.05f, 0),
            Mesh = new CylinderMesh { TopRadius = 0.265f, BottomRadius = 0.27f, Height = 0.05f },
            MaterialOverride = _hatRibbonMat
        };
        _flowerCrownNode = new Node3D { Name = "FlowerCrown", Position = new Vector3(0, 0.07f, 0), Visible = false };
        for (var i = 0; i < 6; i++)
        {
            var ang = i * Mathf.Tau / 6f;
            _flowerCrownNode.AddChild(new MeshInstance3D
            {
                Position = new Vector3(Mathf.Cos(ang) * 0.28f, 0.0f, Mathf.Sin(ang) * 0.28f),
                Mesh = new SphereMesh { Radius = 0.055f, Height = 0.08f, RadialSegments = 8, Rings = 6 },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = i % 2 == 0 ? new Color("#F8BBD0") : new Color("#FFD54F"), Roughness = 0.65f }
            });
        }
        hatRoot.AddChild(brim);
        hatRoot.AddChild(crown);
        hatRoot.AddChild(ribbon);
        hatRoot.AddChild(_flowerCrownNode);
        _visualRoot.AddChild(hatRoot);

        // Customizable handheld accessory slot (right hand)
        _heldAccessoryRoot = new Node3D { Name = "HeldAccessory", Position = new Vector3(-0.34f, 0.62f, 0.20f) };
        _visualRoot.AddChild(_heldAccessoryRoot);

        // Woven Harvest Backpack (PDF p.3 "Kişisel Sırt Çantası")
        var packRoot = new Node3D { Name = "HarvestBackpack", Position = new Vector3(0, 0.78f, -0.26f) };
        var wickerMat = new StandardMaterial3D { AlbedoColor = new Color("#A6713E"), Roughness = 0.88f };
        var strapMat = new StandardMaterial3D { AlbedoColor = new Color("#5B3A22"), Roughness = 0.82f };
        var basket = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.36f, 0.42f, 0.24f) },
            MaterialOverride = wickerMat
        };
        var flap = new MeshInstance3D
        {
            Position = new Vector3(0, 0.2f, 0),
            Mesh = new BoxMesh { Size = new Vector3(0.39f, 0.07f, 0.27f) },
            MaterialOverride = strapMat
        };
        // Little carrot top & wheat stalk peeking out of backpack
        var peekOrange = new MeshInstance3D
        {
            Position = new Vector3(-0.08f, 0.25f, 0),
            RotationDegrees = new Vector3(12, 0, -18),
            Mesh = new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.02f, Height = 0.14f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#EB7A24") }
        };
        var peekLeaf = new MeshInstance3D
        {
            Position = new Vector3(-0.09f, 0.33f, 0),
            Mesh = new SphereMesh { Radius = 0.055f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#4F943A") }
        };
        packRoot.AddChild(basket);
        packRoot.AddChild(flap);
        packRoot.AddChild(peekOrange);
        packRoot.AddChild(peekLeaf);
        _visualRoot.AddChild(packRoot);

        // Small handheld hoe / watering prop shown during work actions
        _toolProp = new Node3D { Name = "ToolProp", Position = new Vector3(0.28f, 0.65f, 0.22f), Visible = false };
        var handle = new MeshInstance3D
        {
            RotationDegrees = new Vector3(45, 0, 0),
            Mesh = new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.025f, Height = 0.72f },
            MaterialOverride = strapMat
        };
        var headMetal = new MeshInstance3D
        {
            Position = new Vector3(0, -0.22f, 0.24f),
            Mesh = new BoxMesh { Size = new Vector3(0.16f, 0.05f, 0.14f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#8FA4B2"), Metallic = 0.4f, Roughness = 0.45f }
        };
        _toolProp.AddChild(handle);
        _toolProp.AddChild(headMetal);
        _visualRoot.AddChild(_toolProp);

        // Handheld galvanized/sky-blue watering can shown when watering plots
        _wateringCanProp = new Node3D { Name = "WateringCanProp", Position = new Vector3(0.32f, 0.56f, 0.28f), Visible = false };
        var canMat = new StandardMaterial3D { AlbedoColor = new Color("#4E8EA8"), Metallic = 0.25f, Roughness = 0.42f };
        var canBody = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.16f, Height = 0.26f, RadialSegments = 14 },
            MaterialOverride = canMat
        };
        var spout = new MeshInstance3D
        {
            Position = new Vector3(0, 0.04f, 0.18f),
            RotationDegrees = new Vector3(58, 0, 0),
            Mesh = new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.04f, Height = 0.24f, RadialSegments = 10 },
            MaterialOverride = canMat
        };
        var rose = new MeshInstance3D
        {
            Position = new Vector3(0, 0.10f, 0.28f),
            RotationDegrees = new Vector3(58, 0, 0),
            Mesh = new CylinderMesh { TopRadius = 0.055f, BottomRadius = 0.025f, Height = 0.04f, RadialSegments = 10 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#C88A32"), Metallic = 0.5f, Roughness = 0.35f }
        };
        _wateringCanProp.AddChild(canBody);
        _wateringCanProp.AddChild(spout);
        _wateringCanProp.AddChild(rose);
        _visualRoot.AddChild(_wateringCanProp);
    }

    public void ApplyWardrobe(string outfitId, string hatId, string shoesId, string accessoryId)
    {
        var outfit = FarmVilla.Core.Social.FarmerWardrobeCatalog.Find(outfitId);
        if (outfit is not null)
        {
            _outfitFabricMat.AlbedoColor = new Color(outfit.PrimaryHex);
            _outfitAccentMat.AlbedoColor = new Color(outfit.AccentHex);
        }

        var hat = FarmVilla.Core.Social.FarmerWardrobeCatalog.Find(hatId);
        if (hat is not null)
        {
            _hatStrawMat.AlbedoColor = new Color(hat.PrimaryHex);
            _hatRibbonMat.AlbedoColor = new Color(hat.AccentHex);
            if (_flowerCrownNode is not null)
                _flowerCrownNode.Visible = hat.Id == "flower_crown";
        }

        var shoes = FarmVilla.Core.Social.FarmerWardrobeCatalog.Find(shoesId);
        if (shoes is not null)
        {
            _shoeMat.AlbedoColor = new Color(shoes.PrimaryHex);
            var isBoots = shoes.Id == "brown_boots";
            foreach (var heel in _stilettoMeshes)
                heel.Visible = !isBoots;
        }

        if (_heldAccessoryRoot is not null)
        {
            foreach (var child in _heldAccessoryRoot.GetChildren())
                child.QueueFree();

            switch (accessoryId)
            {
                case "mini_hoe":
                    _heldAccessoryRoot.AddChild(new MeshInstance3D
                    {
                        RotationDegrees = new Vector3(24, 0, 0),
                        Mesh = new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.022f, Height = 0.62f },
                        MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#8E5D38") }
                    });
                    _heldAccessoryRoot.AddChild(new MeshInstance3D
                    {
                        Position = new Vector3(0, 0.28f, 0.14f),
                        Mesh = new BoxMesh { Size = new Vector3(0.20f, 0.05f, 0.14f) },
                        MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#9CA3AF"), Metallic = 0.65f, Roughness = 0.35f }
                    });
                    break;
                case "basket":
                    _heldAccessoryRoot.AddChild(new MeshInstance3D
                    {
                        Position = new Vector3(0, -0.05f, 0.08f),
                        Mesh = new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.12f, Height = 0.22f },
                        MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#C7964E"), Roughness = 0.85f }
                    });
                    break;
                case "bouquet":
                    _heldAccessoryRoot.AddChild(new MeshInstance3D
                    {
                        RotationDegrees = new Vector3(18, 0, 0),
                        Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.025f, Height = 0.28f },
                        MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#4CAF50") }
                    });
                    foreach (var bo in new[] { new Vector3(0, 0.16f, 0.05f), new Vector3(0.06f, 0.14f, 0.04f), new Vector3(-0.06f, 0.14f, 0.04f) })
                    {
                        _heldAccessoryRoot.AddChild(new MeshInstance3D
                        {
                            Position = bo,
                            Mesh = new SphereMesh { Radius = 0.055f },
                            MaterialOverride = new StandardMaterial3D { AlbedoColor = bo.X == 0 ? new Color("#F48FB1") : new Color("#FFD54F") }
                        });
                    }
                    break;
            }
        }
    }

    public void WalkTo(Vector3 worldPos, bool performWorkAction = true, FarmerWorkTool workTool = FarmerWorkTool.Hoe, Action? onArrive = null)
    {
        // Stand cleanly at nearest edge of target tile so farmer doesn't stand inside crop/building center
        var offset = (Position - worldPos);
        offset.Y = 0;
        var standSpot = offset.Length() > 0.4f
            ? worldPos + offset.Normalized() * 1.95f
            : worldPos + new Vector3(1.5f, 0, 1.5f);
        standSpot.Y = worldPos.Y;

        _targetPos = standSpot;
        _faceTargetPos = worldPos;
        _onArrive = onArrive;
        _hasTarget = true;
        _activeWorkTool = workTool;
        _actionTimer = performWorkAction ? 0.95 : 0.0;
        _patrolCooldown = 9.0;
        if (IsInsideTree())
            _navAgent.TargetPosition = standSpot;
    }

    public void UpdateAnimation(float dt)
    {
        _idleTime += dt;

        if (!_hasTarget && _actionTimer <= 0)
        {
            _patrolCooldown -= dt;
            if (_patrolCooldown <= 0)
            {
                _patrolIndex = (_patrolIndex + 1) % CozyWaypoints.Length;
                _targetPos = CozyWaypoints[_patrolIndex];
                _faceTargetPos = _targetPos + Vector3.Forward;
                _onArrive = null;
                _hasTarget = true;
                _actionTimer = 0.0;
                _patrolCooldown = 7.5;
                if (IsInsideTree())
                    _navAgent.TargetPosition = _targetPos;
            }
        }

        if (_hasTarget)
        {
            var steerTarget = _targetPos;
            if (IsInsideTree() && NavigationServer3D.MapGetIterationId(_navAgent.GetNavigationMap()) > 0 && !_navAgent.IsNavigationFinished())
            {
                var nextNav = _navAgent.GetNextPathPosition();
                if ((nextNav - Position).Length() > 0.05f)
                    steerTarget = nextNav;
            }

            var delta = _targetPos - Position;
            var horiz = new Vector3(delta.X, 0, delta.Z);
            var dist = horiz.Length();
            if (dist <= 0.16f)
            {
                Position = new Vector3(_targetPos.X, _targetPos.Y, _targetPos.Z);
                _hasTarget = false;
                _visualRoot.Position = Vector3.Zero;
                _visualRoot.RotationDegrees = Vector3.Zero;

                // Turn smoothly toward target center before performing action
                var lookDir = _faceTargetPos - Position;
                lookDir.Y = 0;
                if (lookDir.Length() > 0.05f)
                    Rotation = new Vector3(0, Mathf.Atan2(lookDir.X, lookDir.Z), 0);

                var cb = _onArrive;
                _onArrive = null;
                cb?.Invoke();
            }
            else
            {
                var stepDir = steerTarget - Position;
                stepDir.Y = 0;
                var dir = stepDir.Length() > 0.05f ? stepDir.Normalized() : horiz / dist;
                var step = Math.Min(dist, 9.8f * dt);
                var nextPos = Position + dir * step;
                nextPos.Y = Mathf.Lerp(Position.Y, _targetPos.Y, Math.Clamp(dt * 8f, 0f, 1f));
                Position = nextPos;

                var desiredYaw = Mathf.Atan2(dir.X, dir.Z);
                Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, desiredYaw, Math.Clamp(dt * 11f, 0f, 1f)), 0);

                // Crisp jaunty stride bob & slight roll
                var stride = (float)Math.Sin(_idleTime * 13.0);
                _visualRoot.Position = new Vector3(0, Math.Abs(stride) * 0.11f, 0);
                _visualRoot.RotationDegrees = new Vector3(5f, 0, stride * 5.5f);
            }
        }
        else if (_actionTimer > 0)
        {
            _actionTimer -= dt;
            if (_toolProp is not null) _toolProp.Visible = _activeWorkTool == FarmerWorkTool.Hoe;
            if (_wateringCanProp is not null) _wateringCanProp.Visible = _activeWorkTool == FarmerWorkTool.WateringCan;
            var lookDir = _faceTargetPos - Position;
            lookDir.Y = 0;
            if (lookDir.Length() > 0.05f)
                Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(lookDir.X, lookDir.Z), Math.Clamp(dt * 12f, 0f, 1f)), 0);

            var bend = (float)Math.Sin(_idleTime * 14.0);
            _visualRoot.RotationDegrees = _activeWorkTool switch
            {
                FarmerWorkTool.WateringCan => new Vector3(18f + bend * 6f, 0, 0),
                FarmerWorkTool.Seed => new Vector3(10f + bend * 8f, bend * 10f, 0),
                FarmerWorkTool.Harvest => new Vector3(16f + bend * 9f, 0, 0),
                _ => new Vector3(14f + bend * 10f, 0, 0)
            };
            _visualRoot.Position = new Vector3(0, Math.Abs(bend) * 0.06f, 0);
        }
        else
        {
            if (_toolProp is not null) _toolProp.Visible = false;
            if (_wateringCanProp is not null) _wateringCanProp.Visible = false;
            var breath = (float)Math.Sin(_idleTime * 2.4);
            _visualRoot.Position = new Vector3(0, breath * 0.025f, 0);
            _visualRoot.RotationDegrees = new Vector3(0, breath * 3.0f, 0);
        }
    }
}
