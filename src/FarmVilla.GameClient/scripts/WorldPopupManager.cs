using System.Collections.Generic;
using Godot;

namespace FarmVilla.GameClient;

/// <summary>
/// Spawns crisp 3D rising & fading feedback popups ("+2 Havuç", "+35 Altın", "Sulandı!")
/// above interacted plots and buildings.
/// </summary>
public partial class WorldPopupManager : Node3D
{
    private sealed class ActivePopup
    {
        public required Label3D Label { get; init; }
        public double RemainingSeconds { get; set; }
    }

    private readonly List<ActivePopup> _popups = new();

    public void Spawn(Vector3 worldPos, string text, Color color)
    {
        var lbl = new Label3D
        {
            Text = text,
            Position = worldPos + new Vector3(0, 2.6f, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 36,
            OutlineSize = 6,
            Modulate = color,
            OutlineModulate = new Color("#261F18"),
            PixelSize = 0.026f
        };
        AddChild(lbl);
        _popups.Add(new ActivePopup { Label = lbl, RemainingSeconds = 1.4 });
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        for (var i = _popups.Count - 1; i >= 0; i--)
        {
            var p = _popups[i];
            p.RemainingSeconds -= delta;
            if (p.RemainingSeconds <= 0)
            {
                p.Label.QueueFree();
                _popups.RemoveAt(i);
                continue;
            }
            p.Label.Position += new Vector3(0, dt * 0.9f, 0);
            var alpha = Mathf.Clamp((float)(p.RemainingSeconds / 1.4), 0f, 1f);
            p.Label.Modulate = new Color(p.Label.Modulate.R, p.Label.Modulate.G, p.Label.Modulate.B, alpha);
        }
    }
}
