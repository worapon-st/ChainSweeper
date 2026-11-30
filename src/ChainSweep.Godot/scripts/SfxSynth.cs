using System;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Builds every SFX from code at load (ARTSTYLE §10; the game ships no audio assets). Each sound is a short mono
/// 16-bit <see cref="AudioStreamWav"/>; nothing here runs per click.
/// </summary>
public static class SfxSynth
{
    public const int MixRate = 44100;

    // C5: the root of the dig/chord pentatonic scale (ARTSTYLE §10).
    private const float RootHz = 523.25f;

    private static uint _noise = 0x9E3779B9u;

    public static AudioStreamWav Build(SfxId id) => id switch
    {
        SfxId.Dig => Dig(),
        SfxId.Cascade => Cascade(),
        SfxId.Flag => Flag(880, 0.05f),
        SfxId.Unflag => Flag(620, 0.04f),
        SfxId.Chord => Chord(),
        SfxId.MineHit => MineHit(),
        SfxId.DeadClick => DeadClick(),
        SfxId.ComboTier => Arpeggio(new[] { 1f, 1.26f, 1.5f, 2f, 2.52f }, 0.022f, 0.22f, 0.5f), // a fast rising (rolled) chord
        SfxId.ComboBreak => Scratch(),
        SfxId.FullClear => Arpeggio(new[] { 1f, 1.26f, 1.5f, 2f, 2.52f, 3f, 4f }, 0.06f, 0.3f, 0.45f),
        SfxId.UiClick => Ui(),
        SfxId.ItemTrigger => Flag(1320, 0.04f),
        SfxId.Consumable => Arpeggio(new[] { 1.5f, 2f, 3f }, 0.035f, 0.08f, 0.4f),
        SfxId.Buy => Arpeggio(new[] { 2f, 2.52f }, 0.05f, 0.09f, 0.45f),
        SfxId.Sell => Arpeggio(new[] { 2.52f, 2f }, 0.05f, 0.08f, 0.4f),
        SfxId.Reroll => Cascade(),
        SfxId.CashTick => Flag(1760, 0.03f),
        SfxId.Error => DeadClick(),
        SfxId.EventStart => Arpeggio(new[] { 1f, 1.5f, 1.26f }, 0.09f, 0.18f, 0.4f),
        SfxId.SandWarning => Wind(0.6f, 0.25f),
        SfxId.SandGust => Wind(0.35f, 0.5f),
        SfxId.FloodRise => Bubble(),
        SfxId.GoldVein => Arpeggio(new[] { 3f, 4f }, 0.04f, 0.1f, 0.4f),
        SfxId.Aftershock => Rumble(),
        SfxId.ScoreTick => Tick(),
        _ => throw new ArgumentOutOfRangeException(nameof(id)),
    };

    /// <summary>Sandstorm: filtered noise that swells and fades (the wind arrow, then the gust).</summary>
    private static AudioStreamWav Wind(float seconds, float gain)
    {
        var b = Buffer(seconds);
        float lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            float env = MathF.Sin(MathF.PI * t / seconds);
            lp += 0.08f * (Noise() - lp); // one-pole low-pass: a soft hiss
            b[i] = env * lp;
        }
        return Wav(b, gain);
    }

    /// <summary>Flood: a rising bubble blip.</summary>
    private static AudioStreamWav Bubble()
    {
        var b = Buffer(0.25f);
        float phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            float hz = 220 + 500 * t / 0.25f;
            phase += 2 * MathF.PI * hz / MixRate;
            b[i] = Attack(t, 0.01f) * MathF.Exp(-t / 0.1f) * MathF.Sin(phase);
        }
        return Wav(b, 0.4f);
    }

    /// <summary>Aftershock: a low rumble.</summary>
    private static AudioStreamWav Rumble()
    {
        var b = Buffer(0.5f);
        float lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            lp += 0.02f * (Noise() - lp);
            b[i] = Attack(t, 0.02f) * MathF.Exp(-t / 0.18f) * (lp * 4 + 0.4f * Sin(55, t));
        }
        return Wav(b, 0.7f);
    }

    private static AudioStreamWav Dig()
    {
        // A woody tile tap (short filtered noise) under the pitched note that climbs the combo scale.
        var b = Buffer(0.14f);
        float lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            float env = Attack(t, 0.002f) * MathF.Exp(-t / 0.045f);
            lp += 0.25f * (Noise() - lp);
            float tap = MathF.Exp(-t / 0.006f) * lp * 0.6f;
            b[i] = env * (0.8f * Sin(RootHz, t) + 0.2f * Sin(RootHz * 2, t) + 0.12f * Sin(RootHz * 3, t)) + tap;
        }
        return Wav(b, 0.55f);
    }

    /// <summary>ARTSTYLE §10 score tick: a soft click (a damped high blip with a breath of noise).</summary>
    private static AudioStreamWav Tick()
    {
        var b = Buffer(0.025f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            b[i] = Attack(t, 0.0005f) * MathF.Exp(-t / 0.005f) * (Sin(2400, t) + 0.3f * Noise());
        }
        return Wav(b, 0.16f);
    }

    private static AudioStreamWav Cascade()
    {
        // Three quick high notes: a small ripple that suggests the rings opening.
        var b = Buffer(0.22f);
        float[] notes = { RootHz * 2f, RootHz * 2.52f, RootHz * 3f };
        for (int n = 0; n < notes.Length; n++)
        {
            float start = n * 0.035f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = T(i) - start;
                if (t < 0) continue;
                b[i] += Attack(t, 0.002f) * MathF.Exp(-t / 0.05f) * Sin(notes[n], t);
            }
        }
        return Wav(b, 0.25f);
    }

    private static AudioStreamWav Flag(float hz, float length)
    {
        var b = Buffer(length);
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            b[i] = Attack(t, 0.001f) * MathF.Exp(-t / 0.012f) * Square(hz, t) * 0.5f;
        }
        return Wav(b, 0.35f);
    }

    private static AudioStreamWav Chord()
    {
        var b = Buffer(0.2f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            float env = Attack(t, 0.003f) * MathF.Exp(-t / 0.06f);
            b[i] = env * (0.5f * Sin(RootHz, t) + 0.35f * Sin(RootHz * 1.5f, t) + 0.15f * Sin(RootHz * 2, t));
        }
        return Wav(b, 0.6f);
    }

    private static AudioStreamWav MineHit()
    {
        // Muffled thump (falling sine) plus a short glass crack (high noise) (ARTSTYLE §10).
        var b = Buffer(0.45f);
        float phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            float hz = 40 + 70 * MathF.Exp(-t / 0.08f);
            phase += 2 * MathF.PI * hz / MixRate;
            float thump = Attack(t, 0.003f) * MathF.Exp(-t / 0.12f) * MathF.Sin(phase);
            float ct = t - 0.02f;
            float crack = ct < 0 ? 0 : MathF.Exp(-ct / 0.03f) * HighNoise() * 0.5f;
            b[i] = thump + crack;
        }
        return Wav(b, 0.9f);
    }

    private static AudioStreamWav DeadClick()
    {
        var b = Buffer(0.1f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            b[i] = Attack(t, 0.002f) * MathF.Exp(-t / 0.04f) * Square(140, t) * 0.6f;
        }
        return Wav(b, 0.35f);
    }

    private static AudioStreamWav Scratch()
    {
        // Record scratch: a buzzy saw that sweeps down, roughened with noise.
        var b = Buffer(0.26f);
        float phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            float hz = 120 + 700 * MathF.Exp(-t / 0.07f);
            phase += hz / MixRate;
            float saw = 2 * (phase - MathF.Floor(phase)) - 1;
            float env = Attack(t, 0.004f) * MathF.Exp(-t / 0.09f);
            b[i] = env * (0.6f * saw + 0.4f * Noise());
        }
        return Wav(b, 0.4f);
    }

    private static AudioStreamWav Arpeggio(float[] ratios, float step, float noteDecay, float gain)
    {
        float length = ratios.Length * step + noteDecay * 3;
        var b = Buffer(length);
        for (int n = 0; n < ratios.Length; n++)
        {
            float start = n * step, hz = RootHz * ratios[n];
            for (int i = 0; i < b.Length; i++)
            {
                float t = T(i) - start;
                if (t < 0) continue;
                b[i] += Attack(t, 0.003f) * MathF.Exp(-t / noteDecay) * (0.8f * Sin(hz, t) + 0.2f * Sin(hz * 2, t));
            }
        }
        return Wav(b, gain);
    }

    private static AudioStreamWav Ui()
    {
        var b = Buffer(0.03f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = T(i);
            b[i] = Attack(t, 0.001f) * MathF.Exp(-t / 0.008f) * Sin(1500, t);
        }
        return Wav(b, 0.3f);
    }

    // ---- helpers ----

    private static float[] Buffer(float seconds) => new float[(int)(seconds * MixRate)];
    private static float T(int i) => (float)i / MixRate;
    private static float Sin(float hz, float t) => MathF.Sin(2 * MathF.PI * hz * t);
    private static float Square(float hz, float t) => Sin(hz, t) >= 0 ? 1 : -1;
    private static float Attack(float t, float attack) => t >= attack ? 1 : t / attack;

    private static float Noise()
    {
        _noise ^= _noise << 13;
        _noise ^= _noise >> 17;
        _noise ^= _noise << 5;
        return (_noise & 0xFFFF) / 32768f - 1f;
    }

    private static float _lastNoise;

    private static float HighNoise()
    {
        float n = Noise();
        float h = n - _lastNoise; // first difference: a cheap high-pass
        _lastNoise = n;
        return h * 0.5f;
    }

    /// <summary>Normalises to <paramref name="gain"/> peak and packs as 16-bit little-endian PCM.</summary>
    private static AudioStreamWav Wav(float[] samples, float gain)
    {
        float peak = 0;
        for (int i = 0; i < samples.Length; i++) peak = MathF.Max(peak, MathF.Abs(samples[i]));
        float k = peak > 0 ? gain / peak : 0;
        // Short fade-out on the last 64 samples so no sound ends with a click.
        int fade = Math.Min(64, samples.Length);
        var data = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            float f = samples[i] * k;
            int fromEnd = samples.Length - 1 - i;
            if (fromEnd < fade) f *= (float)fromEnd / fade;
            short s = (short)Math.Clamp((int)(f * short.MaxValue), short.MinValue, short.MaxValue);
            data[2 * i] = (byte)(s & 0xFF);
            data[2 * i + 1] = (byte)((s >> 8) & 0xFF);
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = MixRate,
            Stereo = false,
            Data = data,
        };
    }
}
