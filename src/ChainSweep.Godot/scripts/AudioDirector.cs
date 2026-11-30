using System;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARCHITECTURE §12.2 audio: every SFX is built once at load and played through one
/// <see cref="AudioStreamPolyphonic"/> on the "SFX" bus; the procedural music (<see cref="MusicSynth"/>) plays on the
/// "Music" bus. Combo notes reuse one sample, pitch-shifted along a
/// pentatonic scale that wraps every 2 octaves (ARTSTYLE §10). Playing a sound allocates nothing.
/// </summary>
public sealed partial class AudioDirector : Node
{
    private const string SfxBusName = "SFX";
    private const string MusicBusName = "Music";
    // ARTSTYLE §10 music: the tension layer fades in while the combo is >= 20.
    public const int TensionCombo = 20;
    private const float TensionOnDb = -4f, LayerOffDb = -60f, FadeDbPerSecond = 40f;
    private const int Polyphony = 32;
    private const float MutedDb = -80f;

    // ARTSTYLE §10: pentatonic steps (semitones); 5 notes per octave, wraps after 2 octaves.
    private static readonly int[] Pentatonic = { 0, 2, 4, 7, 9 };
    private const int ScaleOctaves = 2;

    private readonly AudioStreamWav[] _streams = new AudioStreamWav[Enum.GetValues<SfxId>().Length];
    private readonly float[] _comboPitch = new float[Pentatonic.Length * ScaleOctaves];
    private readonly StringName _bus = SfxBusName;
    private AudioStreamPlayer _player = null!;
    private AudioStreamPlaybackPolyphonic? _playback;
    private AudioStreamPlayer? _music, _tension;
    private readonly AudioStreamWav?[] _loops = new AudioStreamWav?[MusicSynth.LoopCount];
    // The tension layer per loop, built at that loop's tempo (shared between loops of the same tempo); null = none.
    private readonly AudioStreamWav?[] _tensions = new AudioStreamWav?[MusicSynth.LoopCount];
    private int _loop = -1;
    private float _tensionDb = LayerOffDb;

    /// <summary>The music loop playing (-1 none: headless) and whether the tension layer is audible (smoke test).</summary>
    public int MusicLoop => _loop;
    public bool TensionAudible => _tensionDb > LayerOffDb + 1;

    public override void _Ready()
    {
        EnsureBus(SfxBusName);
        EnsureBus(MusicBusName);
        for (int i = 0; i < _streams.Length; i++) _streams[i] = SfxSynth.Build((SfxId)i);
        for (int i = 0; i < _comboPitch.Length; i++)
        {
            int semis = 12 * (i / Pentatonic.Length) + Pentatonic[i % Pentatonic.Length];
            _comboPitch[i] = MathF.Pow(2, semis / 12f);
        }
        _player = new AudioStreamPlayer
        {
            Name = "SfxPlayer",
            Stream = new AudioStreamPolyphonic { Polyphony = Polyphony },
            Bus = SfxBusName,
        };
        AddChild(_player);
        // The headless Dummy driver never mixes, so voices would never finish (and leak at exit): stay silent.
        if (AudioServer.GetDriverName() == "Dummy") return;
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamPlaybackPolyphonic;
        // Music (ARTSTYLE §10): built once; the base loop and the tension layer play in sync on the Music bus.
        for (int i = 0; i < _loops.Length; i++)
        {
            _loops[i] = MusicSynth.Loop(i);
            if (!MusicSynth.HasTension(i)) continue;
            for (int j = 0; j < i && _tensions[i] is null; j++)
                if (_tensions[j] is not null && MusicSynth.LoopBpm(j) == MusicSynth.LoopBpm(i)) _tensions[i] = _tensions[j];
            _tensions[i] ??= MusicSynth.Tension(i);
        }
        _music = new AudioStreamPlayer { Name = "Music", Bus = MusicBusName };
        _tension = new AudioStreamPlayer { Name = "Tension", Bus = MusicBusName, VolumeDb = LayerOffDb };
        AddChild(_music);
        AddChild(_tension);
    }

    /// <summary>
    /// Per frame: switch to <paramref name="loop"/> (restarting the tension layer with it, so they stay in sync) and
    /// fade the tension layer toward <paramref name="tension"/>.
    /// </summary>
    public void UpdateMusic(int loop, bool tension, double dtMs)
    {
        if (_music is null || _tension is null) return;
        if (loop != _loop)
        {
            _loop = loop;
            _music.Stream = _loops[loop];
            _music.Play();
            _tension.Stream = _tensions[loop];
            if (_tension.Stream is null) _tension.Stop(); // Showdown: no tension layer
            else _tension.Play();
        }
        float target = tension ? TensionOnDb : LayerOffDb;
        float step = FadeDbPerSecond * (float)(dtMs / 1000);
        _tensionDb = _tensionDb < target ? MathF.Min(target, _tensionDb + step) : MathF.Max(target, _tensionDb - step);
        _tension.VolumeDb = _tensionDb;
    }

    public override void _ExitTree()
    {
        // Stop voices still ringing at quit so their playbacks (and our samples) are released, not leaked.
        _player.Stop();
        _music?.Stop();
        _tension?.Stop();
        _playback?.Dispose();
        _playback = null;
        for (int i = 0; i < _streams.Length; i++) _streams[i]?.Dispose();
    }

    private static void EnsureBus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0) return;
        AudioServer.AddBus();
        int idx = AudioServer.BusCount - 1;
        AudioServer.SetBusName(idx, name);
        AudioServer.SetBusSend(idx, "Master");
    }

    public void ApplyVolumes(GameSettings s)
    {
        SetBus(0, s.MasterVolume);
        int sfx = AudioServer.GetBusIndex(SfxBusName);
        if (sfx >= 0) SetBus(sfx, s.SfxVolume);
        int music = AudioServer.GetBusIndex(MusicBusName);
        if (music >= 0) SetBus(music, s.MusicVolume);
    }

    private static void SetBus(int bus, float linear)
    {
        AudioServer.SetBusMute(bus, linear <= 0.001f);
        AudioServer.SetBusVolumeDb(bus, linear <= 0.001f ? MutedDb : Mathf.LinearToDb(linear));
    }

    public void Play(SfxId id, float pitch = 1f)
    {
        _playback?.PlayStream(_streams[(int)id], 0, 0, pitch, AudioServer.PlaybackType.Default, _bus);
    }

    /// <summary>Combo step n plays the n-th note of the scale (combo 1 = root).</summary>
    public void PlayCombo(SfxId id, int combo) => Play(id, _comboPitch[Math.Max(0, combo - 1) % _comboPitch.Length]);
}
