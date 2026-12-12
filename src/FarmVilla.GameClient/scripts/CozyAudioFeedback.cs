using System;
using Godot;

namespace FarmVilla.GameClient;

/// <summary>
/// Lightweight procedural warm chime generator (zero external audio files required).
/// Supports mute toggle for both mobile and PC settings.
/// </summary>
public partial class CozyAudioFeedback : Node
{
    private AudioStreamPlayer? _player;
    private AudioStreamGeneratorPlayback? _playback;
    public bool IsMuted { get; set; }

    public override void _Ready()
    {
        var gen = new AudioStreamGenerator
        {
            MixRate = 22050,
            BufferLength = 0.25f
        };
        _player = new AudioStreamPlayer { Stream = gen, VolumeDb = -10.0f };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public void PlayPlantChime() => PlayTone(440.00f, 0.09f);    // A4
    public void PlayWaterChime() => PlayTone(587.33f, 0.11f);    // D5
    public void PlayHarvestChime() => PlayTone(523.25f, 0.14f);  // C5
    public void PlayCoinChime() => PlayTone(659.25f, 0.16f);     // E5
    public void PlayLevelUpChime()
    {
        PlayTone(523.25f, 0.10f);
        PlayTone(659.25f, 0.10f);
        PlayTone(783.99f, 0.18f);
    }

    private void PlayTone(float freqHz, float durationSec)
    {
        if (IsMuted || _playback is null) return;
        const float mixRate = 22050f;
        var frames = Math.Min((int)(mixRate * durationSec), _playback.GetFramesAvailable());
        for (var i = 0; i < frames; i++)
        {
            var t = i / mixRate;
            var env = 1.0f - (i / (float)frames);
            var sample = Mathf.Sin(Mathf.Tau * freqHz * t) * env * 0.35f;
            _playback.PushFrame(new Vector2(sample, sample));
        }
    }
}
