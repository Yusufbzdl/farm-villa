using System;
using Godot;

namespace FarmVilla.GameClient;

public enum FishingState
{
    Inactive = 0,
    Ready = 1,
    Casting = 2,
    Waiting = 3,
    Bite = 4,
    Caught = 5,
    Missed = 6
}

/// <summary>
/// Immersive first-person (farmer's-eye-view) fishing controller for both Pond and River Pier.
/// Transitions cleanly from the isometric diorama camera to a perspective camera on the dock,
/// showing the farmer's held rod, line, bobber, water, bucket, and bait right beside them.
/// </summary>
public partial class FishingViewController : Node3D
{
    public event Action<string, string, Color, bool>? UiUpdated;
    public event Action<Vector3>? SplashRequested;
    public event Action? ChimeRequested;
    public event Action<string>? FishCaught;
    public event Action? Exited;

    public bool IsActive => _state != FishingState.Inactive;
    public FishingState State => _state;

    private Camera3D _fpCamera = null!;
    private Node3D _rodPivot = null!;
    private Node3D _rodTip = null!;
    private Node3D _bobber = null!;
    private MeshInstance3D _lineMesh = null!;
    private Node3D _caughtFish = null!;

    private FishingState _state = FishingState.Inactive;
    private string _spotId = "fishing_pond";
    private string _spotName = "Balık Göleti";
    private Vector3 _baseEyePos;
    private Vector3 _baseLookTarget;
    private Vector3 _waterCenter;
    private float _waterY;
    private float _baseYaw;
    private float _basePitch;
    private float _lookYawOffset;
    private float _lookPitchOffset;
    private bool _isLooking;
    private Vector2 _lastTouchPos;

    private double _stateTimer;
    private double _ambientTime;
    private double _biteWindowTimer;
    private Vector3 _bobberTargetPos;
    private readonly Random _rng = new();

    private static readonly Color BtnBlue = new("#2694B8");
    private static readonly Color BtnAmber = new("#C88A24");
    private static readonly Color BtnCatch = new("#28A745");
    private static readonly Color BtnMuted = new("#5C6B73");

    public override void _Ready()
    {
        _fpCamera = new Camera3D
        {
            Name = "FirstPersonFishingCamera",
            Projection = Camera3D.ProjectionType.Perspective,
            Fov = 64.0f,
            Near = 0.08f,
            Far = 280.0f,
            Current = false
        };
        AddChild(_fpCamera);

        BuildHeldRod();
        BuildBobberLineAndFish();
        SetPropsVisible(false);
    }

    private void BuildHeldRod()
    {
        _rodPivot = new Node3D
        {
            Name = "HeldFishingRod",
            Position = new Vector3(0.38f, -0.30f, -0.45f),
            RotationDegrees = new Vector3(-22f, -12f, 4f)
        };
        _fpCamera.AddChild(_rodPivot);

        var corkMat = new StandardMaterial3D { AlbedoColor = new Color("#B8895A"), Roughness = 0.90f };
        var woodMat = new StandardMaterial3D { AlbedoColor = new Color("#6B4226"), Roughness = 0.65f };
        var tipMat = new StandardMaterial3D { AlbedoColor = new Color("#D4A76A"), Roughness = 0.55f };
        var metalMat = new StandardMaterial3D { AlbedoColor = new Color("#C8A858"), Metallic = 0.65f, Roughness = 0.30f };

        // Cork grip
        _rodPivot.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0, -0.14f),
            RotationDegrees = new Vector3(90, 0, 0),
            Mesh = new CylinderMesh { TopRadius = 0.024f, BottomRadius = 0.028f, Height = 0.34f, RadialSegments = 12 },
            MaterialOverride = corkMat
        });
        // Brass reel
        _rodPivot.AddChild(new MeshInstance3D
        {
            Position = new Vector3(-0.04f, -0.04f, -0.26f),
            RotationDegrees = new Vector3(0, 0, 90),
            Mesh = new CylinderMesh { TopRadius = 0.036f, BottomRadius = 0.036f, Height = 0.045f, RadialSegments = 14 },
            MaterialOverride = metalMat
        });
        // Tapered rod shaft
        _rodPivot.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0.01f, -1.05f),
            RotationDegrees = new Vector3(90, 0, 0),
            Mesh = new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.020f, Height = 1.56f, RadialSegments = 10 },
            MaterialOverride = woodMat
        });
        // Flexible tip
        _rodPivot.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0.02f, -2.18f),
            RotationDegrees = new Vector3(90, 0, 0),
            Mesh = new CylinderMesh { TopRadius = 0.004f, BottomRadius = 0.009f, Height = 0.72f, RadialSegments = 8 },
            MaterialOverride = tipMat
        });

        _rodTip = new Node3D { Name = "RodTip", Position = new Vector3(0, 0.025f, -2.54f) };
        _rodPivot.AddChild(_rodTip);
    }

    private void BuildBobberLineAndFish()
    {
        _bobber = new Node3D { Name = "FishingBobber" };
        AddChild(_bobber);

        var redMat = new StandardMaterial3D { AlbedoColor = new Color("#E63946"), Roughness = 0.25f };
        var whiteMat = new StandardMaterial3D { AlbedoColor = new Color("#FFFDF8"), Roughness = 0.30f };
        _bobber.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, -0.04f, 0),
            Mesh = new SphereMesh { Radius = 0.14f, Height = 0.22f, RadialSegments = 14, Rings = 8 },
            MaterialOverride = redMat
        });
        _bobber.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0.06f, 0),
            Mesh = new SphereMesh { Radius = 0.135f, Height = 0.18f, RadialSegments = 14, Rings = 8 },
            MaterialOverride = whiteMat
        });
        _bobber.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0.22f, 0),
            Mesh = new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.022f, Height = 0.26f, RadialSegments = 8 },
            MaterialOverride = redMat
        });

        _lineMesh = new MeshInstance3D
        {
            Name = "FishingLine",
            Mesh = new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = 1.0f, RadialSegments = 6 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.98f, 1.0f, 0.78f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }
        };
        AddChild(_lineMesh);

        _caughtFish = new Node3D { Name = "CaughtFishJump" };
        var fishMat = new StandardMaterial3D { AlbedoColor = new Color("#E88A42"), Roughness = 0.28f, Metallic = 0.25f };
        _caughtFish.AddChild(new MeshInstance3D
        {
            Scale = new Vector3(0.55f, 0.78f, 1.45f),
            Mesh = new SphereMesh { Radius = 0.20f, Height = 0.40f, RadialSegments = 14, Rings = 8 },
            MaterialOverride = fishMat
        });
        _caughtFish.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0, -0.32f),
            Mesh = new BoxMesh { Size = new Vector3(0.04f, 0.24f, 0.22f) },
            MaterialOverride = fishMat
        });
        AddChild(_caughtFish);
    }

    public void Enter(string spotId, string spotName, Vector3 eyePos, Vector3 lookTarget, Vector3 waterCenter, float waterY)
    {
        _spotId = spotId;
        _spotName = spotName;
        _baseEyePos = eyePos;
        _baseLookTarget = lookTarget;
        _waterCenter = waterCenter;
        _waterY = waterY;
        _lookYawOffset = 0f;
        _lookPitchOffset = 0f;
        _bobberTargetPos = new Vector3(waterCenter.X, waterY + 0.04f, waterCenter.Z);

        // Compute base look yaw/pitch from eyePos -> lookTarget
        var dir = (lookTarget - eyePos).Normalized();
        _baseYaw = Mathf.Atan2(-dir.X, -dir.Z);
        _basePitch = Mathf.Asin(Mathf.Clamp(dir.Y, -0.95f, 0.95f));

        _fpCamera.GlobalPosition = _baseEyePos;
        ApplyCameraLook();
        _fpCamera.MakeCurrent();

        _state = FishingState.Ready;
        _stateTimer = 0;
        SetPropsVisible(true);
        _bobber.Visible = false;
        _lineMesh.Visible = false;
        _caughtFish.Visible = false;

        EmitUi($"{_spotName} • Kova ve yem hazır! Oltanı at.", "🎣 Olta At", BtnBlue, true);
    }

    public void ForceCastPreview()
    {
        if (!IsActive) return;
        _state = FishingState.Waiting;
        _stateTimer = 99.0;
        _bobberTargetPos = new Vector3(_waterCenter.X, _waterY + 0.04f, _waterCenter.Z);
        _bobber.GlobalPosition = _bobberTargetPos;
        _bobber.Visible = true;
        _lineMesh.Visible = true;
        UpdateLineBetweenRodAndBobber();
        EmitUi($"{_spotName} • Şamandıra suda! Balık bekleniyor...", "⏳ Bekleniyor...", BtnAmber, true);
    }

    public void Exit(Camera3D? restoreCamera)
    {
        if (!IsActive) return;
        _state = FishingState.Inactive;
        _isLooking = false;
        SetPropsVisible(false);
        _fpCamera.Current = false;
        restoreCamera?.MakeCurrent();
        Exited?.Invoke();
    }

    public void TriggerPrimaryAction()
    {
        switch (_state)
        {
            case FishingState.Ready:
            case FishingState.Caught:
            case FishingState.Missed:
                StartCast();
                break;

            case FishingState.Waiting:
                _state = FishingState.Missed;
                _bobber.Visible = false;
                _lineMesh.Visible = false;
                EmitUi("Erken çektin! Balık gelince şamandıra batar.", "🎣 Tekrar At", BtnBlue, true);
                break;

            case FishingState.Bite:
                CompleteCatch();
                break;
        }
    }

    private void StartCast()
    {
        _state = FishingState.Casting;
        _stateTimer = 0.42;
        _caughtFish.Visible = false;
        _bobber.Visible = false;
        _lineMesh.Visible = false;

        var jitterX = (float)(_rng.NextDouble() - 0.5) * 2.2f;
        var jitterZ = (float)(_rng.NextDouble() - 0.5) * 1.8f;
        _bobberTargetPos = new Vector3(_waterCenter.X + jitterX, _waterY + 0.04f, _waterCenter.Z + jitterZ);
        EmitUi("Olta atılıyor...", "🎯 Atılıyor...", BtnMuted, false);
    }

    private void CompleteCatch()
    {
        _state = FishingState.Caught;
        _stateTimer = 1.25;
        _caughtFish.Visible = true;
        _caughtFish.GlobalPosition = _bobberTargetPos + new Vector3(0, 0.2f, 0);
        SplashRequested?.Invoke(_bobberTargetPos);
        ChimeRequested?.Invoke();
        _bobber.Visible = false;
        _lineMesh.Visible = false;
        EmitUi("🎉 Harika! Bir balık yakaladın!", "🎣 Tekrar At", BtnBlue, true);
        FishCaught?.Invoke(_spotId);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsActive) return;

        switch (@event)
        {
            case InputEventKey k when k.Pressed && !k.Echo && k.Keycode == Key.Space:
                TriggerPrimaryAction();
                break;

            case InputEventMouseButton mb when mb.ButtonIndex == MouseButton.Right || mb.ButtonIndex == MouseButton.Left:
                _isLooking = mb.Pressed;
                _lastTouchPos = mb.Position;
                break;

            case InputEventMouseMotion mm when _isLooking:
                ApplyLookDelta(mm.Relative);
                break;

            case InputEventScreenTouch st:
                _isLooking = st.Pressed;
                _lastTouchPos = st.Position;
                break;

            case InputEventScreenDrag sd:
                ApplyLookDelta(sd.Position - _lastTouchPos);
                _lastTouchPos = sd.Position;
                break;
        }
    }

    private void ApplyLookDelta(Vector2 delta)
    {
        _lookYawOffset = Mathf.Clamp(_lookYawOffset - delta.X * 0.0026f, -0.45f, 0.45f);
        _lookPitchOffset = Mathf.Clamp(_lookPitchOffset - delta.Y * 0.0022f, -0.26f, 0.18f);
        ApplyCameraLook();
    }

    private void ApplyCameraLook()
    {
        _fpCamera.GlobalRotation = new Vector3(_basePitch + _lookPitchOffset, _baseYaw + _lookYawOffset, 0f);
    }

    public override void _Process(double delta)
    {
        if (!IsActive) return;

        var dt = (float)delta;
        _ambientTime += delta;

        // Subtle breathing motion on camera eye view
        var breathe = Mathf.Sin((float)_ambientTime * 1.4f) * 0.025f;
        _fpCamera.GlobalPosition = _baseEyePos + new Vector3(0, breathe, 0);

        var idleSway = Mathf.Sin((float)_ambientTime * 1.9f) * 1.6f;

        switch (_state)
        {
            case FishingState.Ready:
            case FishingState.Missed:
                _rodPivot.RotationDegrees = _rodPivot.RotationDegrees.Lerp(new Vector3(-20f + idleSway, -12f, 4f), dt * 6f);
                break;

            case FishingState.Casting:
                _stateTimer -= delta;
                var castT = 1.0f - (float)Math.Clamp(_stateTimer / 0.42, 0.0, 1.0);
                var castPitch = castT < 0.45f ? Mathf.Lerp(-12f, 22f, castT / 0.45f) : Mathf.Lerp(22f, -24f, (castT - 0.45f) / 0.55f);
                _rodPivot.RotationDegrees = new Vector3(castPitch, -8f, 2f);
                if (_stateTimer <= 0)
                {
                    _state = FishingState.Waiting;
                    _stateTimer = 1.8 + _rng.NextDouble() * 2.2;
                    _bobber.GlobalPosition = _bobberTargetPos;
                    _bobber.Visible = true;
                    _lineMesh.Visible = true;
                    SplashRequested?.Invoke(_bobberTargetPos);
                    EmitUi("Şamandıra suda! Balık ısırınca hemen çek...", "⏳ Bekleniyor (Erken Çek)", BtnAmber, true);
                }
                break;

            case FishingState.Waiting:
                _stateTimer -= delta;
                _rodPivot.RotationDegrees = _rodPivot.RotationDegrees.Lerp(new Vector3(-22f + idleSway * 0.5f, -8f, 2f), dt * 5f);
                _bobber.GlobalPosition = _bobberTargetPos + new Vector3(
                    Mathf.Sin((float)_ambientTime * 1.3f) * 0.05f,
                    Mathf.Sin((float)_ambientTime * 3.1f) * 0.035f,
                    Mathf.Cos((float)_ambientTime * 1.1f) * 0.04f);
                UpdateLineBetweenRodAndBobber();
                if (_stateTimer <= 0)
                {
                    _state = FishingState.Bite;
                    _biteWindowTimer = 3.4;
                    SplashRequested?.Invoke(_bobberTargetPos);
                    ChimeRequested?.Invoke();
                    EmitUi("⚡ BALIK GELDİ! Şamandıra battı, HEMEN ÇEK!", "⚡ ÇEK! (Balık Geldi!)", BtnCatch, true);
                }
                break;

            case FishingState.Bite:
                _biteWindowTimer -= delta;
                var shake = Mathf.Sin((float)_ambientTime * 34f) * 4.2f;
                _rodPivot.RotationDegrees = new Vector3(-28f + shake, -8f, shake * 0.4f);
                _bobber.GlobalPosition = _bobberTargetPos + new Vector3(
                    Mathf.Sin((float)_ambientTime * 18f) * 0.08f,
                    -0.18f + Mathf.Sin((float)_ambientTime * 16f) * 0.06f,
                    Mathf.Cos((float)_ambientTime * 14f) * 0.08f);
                UpdateLineBetweenRodAndBobber();
                if (_biteWindowTimer <= 0)
                {
                    _state = FishingState.Missed;
                    _bobber.Visible = false;
                    _lineMesh.Visible = false;
                    EmitUi("Balık kaçtı! Tekrar şansını dene.", "🎣 Tekrar At", BtnBlue, true);
                }
                break;

            case FishingState.Caught:
                _stateTimer -= delta;
                var catchT = 1.0f - (float)Math.Clamp(_stateTimer / 1.25, 0.0, 1.0);
                _rodPivot.RotationDegrees = _rodPivot.RotationDegrees.Lerp(new Vector3(16f, -10f, 3f), dt * 8f);
                if (_caughtFish.Visible)
                {
                    var arcHeight = Mathf.Sin(catchT * Mathf.Pi) * 2.2f;
                    var fishTarget = _baseEyePos + new Vector3(0.4f, -0.45f, -0.6f);
                    _caughtFish.GlobalPosition = _bobberTargetPos.Lerp(fishTarget, catchT) + new Vector3(0, arcHeight, 0);
                    _caughtFish.RotateY(dt * 9.0f);
                    if (_stateTimer <= 0) _caughtFish.Visible = false;
                }
                break;
        }
    }

    private void UpdateLineBetweenRodAndBobber()
    {
        var start = _rodTip.GlobalPosition;
        var end = _bobber.GlobalPosition + new Vector3(0, 0.30f, 0);
        var diff = end - start;
        var len = diff.Length();
        if (len < 0.05f) return;

        var mid = (start + end) * 0.5f;
        var up = diff.Normalized();
        var refVec = Mathf.Abs(up.Y) > 0.98f ? Vector3.Right : Vector3.Up;
        var right = refVec.Cross(up).Normalized();
        var forward = up.Cross(right).Normalized();
        _lineMesh.GlobalTransform = new Transform3D(new Basis(right, up, forward), mid);
        _lineMesh.Scale = new Vector3(1f, len, 1f);
    }

    private void SetPropsVisible(bool visible)
    {
        _rodPivot.Visible = visible;
        _bobber.Visible = visible;
        _lineMesh.Visible = visible;
        _caughtFish.Visible = visible;
    }

    private void EmitUi(string status, string actionText, Color color, bool enabled)
    {
        UiUpdated?.Invoke(status, actionText, color, enabled);
    }
}
