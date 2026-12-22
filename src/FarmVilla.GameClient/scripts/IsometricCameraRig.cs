using Godot;

namespace FarmVilla.GameClient;

/// <summary>
/// Cross-platform isometric 3D diorama camera rig supporting:
/// - PC: WASD/Arrow keys + Right/Middle mouse drag + Mouse wheel zoom
/// - Mobile: Single-finger pan drag + Two-finger pinch zoom
/// </summary>
public partial class IsometricCameraRig : Node3D
{
    [Export] public float PanSpeed { get; set; } = 46.0f;
    [Export] public float MinOrthoSize { get; set; } = 14.0f;
    [Export] public float MaxOrthoSize { get; set; } = 96.0f;
    [Export] public float ZoomStep { get; set; } = 3.2f;
    [Export] public float DragSensitivity { get; set; } = 1.0f;
    [Export] public Vector2 BoundsMin { get; set; } = new(-250, -230);
    [Export] public Vector2 BoundsMax { get; set; } = new(250, 230);

    public Camera3D? Camera { get; private set; }
    public bool IsGestureActive => _touchMoved || _touchPoints.Count >= 2;
    public bool InputBlocked { get; set; }
    public System.Func<Vector2, bool>? IsPointerOverUi { get; set; }

    private bool _isDragging;
    private bool _touchStartedOnUi;
    private Vector2 _touchStartPos;
    private bool _touchMoved;
    private readonly System.Collections.Generic.Dictionary<int, Vector2> _touchPoints = new();
    private float _lastPinchDistance;
    private Vector3 _targetPos;
    private float _targetOrthoSize = 36.0f;

    public void CancelActiveGestures()
    {
        _isDragging = false;
        _touchStartedOnUi = false;
        _touchMoved = false;
        _touchPoints.Clear();
        _lastPinchDistance = 0f;
    }

    public override void _Ready()
    {
        Position = new Vector3(-2.6f * 2.4f, 0, 1.2f * 2.4f);
        _targetPos = Position;
        Camera = GetNodeOrNull<Camera3D>("Camera3D");
        if (Camera is null)
        {
            Camera = new Camera3D
            {
                Name = "Camera3D",
                Projection = Camera3D.ProjectionType.Orthogonal,
                Size = 36.0f,
                Near = 0.1f,
                Far = 600.0f
            };
            AddChild(Camera);
            UpdateCameraTilt();
        }
        _targetOrthoSize = Camera.Size;
    }

    public override void _Process(double delta)
    {
        if (InputBlocked)
        {
            CancelActiveGestures();
            return;
        }

        var dt = (float)delta;
        var inputDir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) inputDir.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) inputDir.Y += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) inputDir.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) inputDir.X += 1;

        if (inputDir != Vector2.Zero)
        {
            var zoomScaledSpeed = PanSpeed * Mathf.Clamp(_targetOrthoSize / 36.0f, 0.65f, 2.6f);
            MoveIso(inputDir.Normalized() * zoomScaledSpeed * dt);
        }

        // Smooth damped motion, zoom & subtle horizon tilt on close-up
        var smooth = Math.Clamp(dt * 10.5f, 0f, 1f);
        Position = Position.Lerp(_targetPos, smooth);
        if (Camera is not null && Mathf.Abs(Camera.Size - _targetOrthoSize) > 0.005f)
        {
            Camera.Size = Mathf.Lerp(Camera.Size, _targetOrthoSize, smooth);
            UpdateCameraTilt();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Camera is null || InputBlocked)
        {
            CancelActiveGestures();
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton mb:
                if (IsPointerOverUi?.Invoke(mb.Position) == true)
                {
                    if (!mb.Pressed) _isDragging = false;
                    break;
                }
                if (mb.ButtonIndex == MouseButton.Right || mb.ButtonIndex == MouseButton.Middle)
                {
                    _isDragging = mb.Pressed;
                }
                else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
                {
                    SetOrthoSize(_targetOrthoSize - ZoomStep);
                }
                else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
                {
                    SetOrthoSize(_targetOrthoSize + ZoomStep);
                }
                break;

            case InputEventMouseMotion mm when _isDragging:
                var scale = Camera.Size / 680.0f;
                MoveIso(new Vector2(-mm.Relative.X, -mm.Relative.Y) * scale * DragSensitivity * 1.25f);
                break;

            case InputEventScreenTouch st:
                if (st.Pressed)
                {
                    if (_touchPoints.Count == 0)
                        _touchStartedOnUi = IsPointerOverUi?.Invoke(st.Position) == true;
                    if (_touchStartedOnUi)
                        break;
                    _touchPoints[st.Index] = st.Position;
                    if (_touchPoints.Count == 1)
                    {
                        _touchStartPos = st.Position;
                        _touchMoved = false;
                    }
                }
                else
                {
                    _touchPoints.Remove(st.Index);
                    if (_touchPoints.Count == 0)
                    {
                        _touchMoved = false;
                        _touchStartedOnUi = false;
                    }
                }

                if (_touchPoints.Count == 2)
                {
                    var pts = new System.Collections.Generic.List<Vector2>(_touchPoints.Values);
                    _lastPinchDistance = pts[0].DistanceTo(pts[1]);
                }
                break;

            case InputEventScreenDrag sd:
                if (_touchStartedOnUi)
                    break;
                _touchPoints[sd.Index] = sd.Position;
                if (_touchPoints.Count == 1)
                {
                    if (!_touchMoved && sd.Position.DistanceTo(_touchStartPos) < 8.0f)
                        break;
                    _touchMoved = true;
                    var touchScale = Camera.Size / 680.0f;
                    MoveIso(new Vector2(-sd.Relative.X, -sd.Relative.Y) * touchScale * DragSensitivity);
                }
                else if (_touchPoints.Count == 2)
                {
                    var pts = new System.Collections.Generic.List<Vector2>(_touchPoints.Values);
                    var dist = pts[0].DistanceTo(pts[1]);
                    if (_lastPinchDistance > 0.1f)
                    {
                        var deltaZoom = (_lastPinchDistance - dist) * 0.03f;
                        SetOrthoSize(Camera.Size + deltaZoom);
                    }
                    _lastPinchDistance = dist;
                }
                break;
        }
    }

    private void MoveIso(Vector2 screenDelta)
    {
        // Project screen-space delta onto isometric XZ ground plane
        var right = new Vector3(1, 0, -1).Normalized();
        var forward = new Vector3(1, 0, 1).Normalized();
        var worldDelta = right * screenDelta.X + forward * screenDelta.Y;

        var next = _targetPos + worldDelta;
        next.X = Mathf.Clamp(next.X, BoundsMin.X, BoundsMax.X);
        next.Z = Mathf.Clamp(next.Z, BoundsMin.Y, BoundsMax.Y);
        _targetPos = next;
    }

    public void FocusOn(Vector3 target)
    {
        _targetPos = new Vector3(
            Mathf.Clamp(target.X, BoundsMin.X, BoundsMax.X),
            Mathf.Clamp(target.Y, 0f, 20f),
            Mathf.Clamp(target.Z, BoundsMin.Y, BoundsMax.Y));
    }

    /// <summary>Instantly places the camera (no smoothing). Used by preview capture and region focus.</summary>
    public void SnapTo(Vector3 target, float orthoSize)
    {
        FocusOn(target);
        Position = _targetPos;
        SetOrthoSize(orthoSize);
        if (Camera is not null)
        {
            Camera.Size = _targetOrthoSize;
            UpdateCameraTilt();
        }
    }

    private void UpdateCameraTilt()
    {
        if (Camera is null) return;
        var zoomT = Mathf.Clamp((Camera.Size - MinOrthoSize) / Math.Max(1f, MaxOrthoSize - MinOrthoSize), 0f, 1f);
        var camY = Mathf.Lerp(26.0f, 38.0f, zoomT);
        var camXZ = Mathf.Lerp(38.0f, 35.0f, zoomT);
        var localPos = new Vector3(camXZ, camY, camXZ);
        // Use pure local-space Basis.LookingAt so panning away from world (0,0,0) never rotates the map on zoom
        Camera.Transform = new Transform3D(Basis.LookingAt(-localPos, Vector3.Up), localPos);
    }

    private void SetOrthoSize(float size)
    {
        if (Camera is null) return;
        _targetOrthoSize = Mathf.Clamp(size, MinOrthoSize, MaxOrthoSize);
    }
}
