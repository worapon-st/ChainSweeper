using System;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §10 music, synthesised once at load (no audio assets): one calm 4-bar loop per ante range, a boss variant,
/// four 8-bar grooves (jazz lounge, funk, disco-funk drive, a dark boss groove; MusicSynth.Grooves.cs) and a tension
/// layer (hats and a soft kick) that fades in while the combo is ≥ 20. Every loop has the same tempo and lasts a whole
/// number of 4-bar tension loops, so the tension layer stays in sync with whichever loop it is started with. Tails wrap
/// around the loop end, so the loops are seamless. Mono 16-bit at <see cref="Rate"/>.
/// </summary>
public static partial class MusicSynth
{
    public const int Rate = 22050;
    public const float Bpm = 96;
    public const int Bars = 4;
    public const int BeatsPerBar = 4;

    /// <summary>
    /// Loop ids: antes 1–3, antes 4–6, antes 7+, the Boss Field variant; then the 8-bar grooves: Lounge (cool jazz,
    /// walking bass), Funk (16th slap bass and clav), Drive (disco-funk octave bass), BossGroove (dark phrygian funk).
    /// </summary>
    public const int Calm = 0, Middle = 1, Late = 2, Boss = 3, Lounge = 4, Funk = 5, Drive = 6, BossGroove = 7, Showdown = 8,
        LoopCount = 9;

    /// <summary>Tempo of a loop: Funk is the 128 BPM heavy groove, Showdown the 288 BPM big-band drum feature.</summary>
    public static float LoopBpm(int id) => id switch { Funk => 128, Showdown => 288, _ => Bpm };

    /// <summary>Showdown is already all drums, so the combo tension layer stays off over it.</summary>
    public static bool HasTension(int id) => id != Showdown;

    // The tempo being rendered (loops are built one at a time on the main thread at load).
    private static float _bpm = Bpm;

    // Per loop: per bar (bass MIDI note, three pad notes). Calm C–Am–F–G; Middle Am–F–C–G; Late Dm–Bb–F–C;
    // Boss Am–Bb–Am–E (a darker, phrygian turn).
    private static readonly int[][][] Progressions =
    {
        new[] { new[] { 36, 60, 64, 67 }, new[] { 45, 57, 60, 64 }, new[] { 41, 57, 60, 65 }, new[] { 43, 59, 62, 67 } },
        new[] { new[] { 45, 57, 60, 64 }, new[] { 41, 57, 60, 65 }, new[] { 36, 55, 60, 64 }, new[] { 43, 55, 59, 62 } },
        new[] { new[] { 38, 57, 62, 65 }, new[] { 46, 58, 62, 65 }, new[] { 41, 57, 60, 65 }, new[] { 36, 55, 60, 64 } },
        new[] { new[] { 33, 57, 60, 64 }, new[] { 34, 58, 62, 65 }, new[] { 33, 57, 60, 64 }, new[] { 40, 56, 59, 64 } },
    };
    private static readonly int[] ArpPattern = { 0, 1, 2, 1, 0, 2, 1, 2 };

    private static float SecondsPerBeat => 60f / _bpm;
    public static int LoopSamples => (int)(Bars * BeatsPerBar * SecondsPerBeat * Rate);

    public static AudioStreamWav Loop(int id)
    {
        var b = Render(id);
        return Wav(b, id >= Lounge ? GroovePeak(b) : 0.42f);
    }

    /// <summary>The loop's mono samples before normalising (also used by the --export-music dev hook).</summary>
    public static float[] Render(int id)
    {
        if (id >= Lounge) return RenderGroove(id);
        _bpm = Bpm;
        var b = new float[LoopSamples];
        var prog = Progressions[Math.Clamp(id, 0, LoopCount - 1)];
        float beat = SecondsPerBeat, bar = beat * BeatsPerBar;
        bool boss = id == Boss;
        for (int k = 0; k < Bars; k++)
        {
            var chord = prog[k];
            float start = k * bar;
            // Pad: three soft detuned voices with a slow swell, held for the bar (tail wraps into the next).
            for (int v = 1; v < chord.Length; v++)
                AddTone(b, start, bar + 0.6f, Hz(chord[v]), 0.09f, attack: 0.45f, release: 0.6f, detune: 0.004f, soft: true);
            // Bass: a plucked root on beats 1 and 3 (the boss pulses on every 8th).
            int hits = boss ? 8 : 2;
            for (int h = 0; h < hits; h++)
                AddTone(b, start + h * bar / hits, 0.5f, Hz(chord[0]), boss ? 0.12f : 0.18f, attack: 0.005f, release: 0.35f, detune: 0, soft: false);
            // Arp: pentatonic-safe chord tones an octave up, on 8ths, quiet.
            for (int e = 0; e < 8; e++)
            {
                int note = chord[1 + ArpPattern[e]] + 12;
                AddTone(b, start + e * beat / 2, 0.4f, Hz(note), 0.05f, attack: 0.004f, release: 0.18f, detune: 0, soft: false);
            }
        }
        return b;
    }

    /// <summary>
    /// The tension layer for <paramref name="loopId"/>'s tempo: closed hats on 8ths, an open hat on the off-beat, a soft
    /// kick on every beat; 4 bars, so it repeats a whole number of times per loop. Null for loops without one.
    /// </summary>
    public static AudioStreamWav? Tension(int loopId = Calm)
    {
        if (!HasTension(loopId)) return null;
        _bpm = LoopBpm(loopId);
        var b = new float[LoopSamples];
        float beat = SecondsPerBeat;
        uint noise = 0x2545F491u;
        int beats = Bars * BeatsPerBar;
        for (int q = 0; q < beats * 2; q++)
        {
            float start = q * beat / 2;
            bool open = (q & 3) == 2;
            int len = (int)((open ? 0.16f : 0.05f) * Rate);
            float last = 0;
            for (int i = 0; i < len; i++)
            {
                noise ^= noise << 13; noise ^= noise >> 17; noise ^= noise << 5;
                float n = (noise & 0xFFFF) / 32768f - 1f;
                float hp = n - last; // first difference: bright, hat-like
                last = n;
                float t = (float)i / Rate;
                b[Wrap(start, i)] += hp * MathF.Exp(-t / (open ? 0.05f : 0.012f)) * 0.25f;
            }
        }
        for (int q = 0; q < beats; q++)
        {
            float start = q * beat;
            int len = (int)(0.25f * Rate);
            float phase = 0;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / Rate;
                phase += 2 * MathF.PI * (45 + 90 * MathF.Exp(-t / 0.04f)) / Rate;
                b[Wrap(start, i)] += MathF.Sin(phase) * MathF.Exp(-t / 0.09f) * 0.5f;
            }
        }
        _bpm = Bpm;
        return Wav(b, 0.35f);
    }

    private static int Wrap(float startSeconds, int i) => ((int)(startSeconds * Rate) + i) % LoopSamples;
    private static int Wrap(float[] b, float startSeconds, int i) => ((int)(startSeconds * Rate) + i) % b.Length;

    private static float Hz(int midi) => 440f * MathF.Pow(2, (midi - 69) / 12f);

    private static void AddTone(float[] b, float startSeconds, float seconds, float hz, float gain, float attack, float release,
        float detune, bool soft)
    {
        int len = (int)(seconds * Rate);
        float sustainEnd = seconds - release;
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            float env = t < attack ? t / attack : t < sustainEnd ? 1 : MathF.Max(0, 1 - (t - sustainEnd) / release);
            if (!soft) env *= MathF.Exp(-t / (release + 0.05f));
            float w = 2 * MathF.PI * hz * t;
            float s = soft
                ? 0.5f * (MathF.Sin(w * (1 + detune)) + MathF.Sin(w * (1 - detune))) + 0.15f * MathF.Sin(2 * w)
                : MathF.Sin(w) + 0.25f * MathF.Sin(2 * w);
            b[Wrap(b, startSeconds, i)] += env * gain * s;
        }
    }

    public static AudioStreamWav Wav(float[] samples, float peakGain)
    {
        float peak = 0;
        foreach (float f in samples) peak = MathF.Max(peak, MathF.Abs(f));
        float k = peak > 0 ? peakGain / peak : 0;
        var data = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short s = (short)Math.Clamp((int)(samples[i] * k * short.MaxValue), short.MinValue, short.MaxValue);
            data[2 * i] = (byte)(s & 0xFF);
            data[2 * i + 1] = (byte)((s >> 8) & 0xFF);
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = Rate,
            Stereo = false,
            Data = data,
            LoopMode = AudioStreamWav.LoopModeEnum.Forward,
            LoopBegin = 0,
            LoopEnd = samples.Length,
        };
    }
}
