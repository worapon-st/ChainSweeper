using System;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// The bass-forward 8-bar grooves (ARTSTYLE §10): same 96 BPM as the calm loops, so the tension layer still locks to
/// them (8 bars = two tension loops). Instruments are tiny additive / FM voices: a plucked bass whose upper harmonics
/// die first (finger, or a bright "pop" for slaps), a sub sine under it, an FM electric piano, a clav, a brass stab,
/// a vibraphone lead, and noise / tone drums. Everything is written into one buffer with wrap-around tails.
/// </summary>
public static partial class MusicSynth
{
    private static int _bars = 8; // bars of the groove being rendered
    private const int Steps = 16; // 16th notes per bar
    private const float Swing = 2f / 3f; // jazz 8ths: the off-beat sits 2/3 into the beat

    private static int GrooveSamples => (int)(_bars * BeatsPerBar * SecondsPerBeat * Rate);
    private const float Melodic = 1.8f; // chords, stabs and the tune sit ~5 dB up so the heavy bass doesn't bury them
    private static float Step16 => SecondsPerBeat / 4;
    private static float BarSeconds => SecondsPerBeat * BeatsPerBar;

    private static float[] RenderGroove(int id)
    {
        _bpm = LoopBpm(id);
        _bars = id switch { Funk => 16, Showdown => 24, _ => 8 };
        var b = new float[GrooveSamples];
        uint noise = 0x9E3779B9u ^ (uint)id;
        switch (id)
        {
            case Lounge: RenderLounge(b, ref noise); break;
            case Funk: RenderFunk(b, ref noise); break;
            case Drive: RenderDrive(b, ref noise); break;
            case Showdown: RenderShowdown(b, ref noise); break;
            default: RenderBossGroove(b, ref noise); break;
        }
        Glue(b);
        _bpm = Bpm;
        return b;
    }

    // ---------------------------------------------------------------- songs

    // Cool jazz, swung: Dm9 | G13 | Cmaj9 | Cmaj9 | Fmaj7 | Bb13 | Em7 | A7b9, walking upright bass, Rhodes comping,
    // ride + brushes, and a vibraphone tune on chord tones.
    private static readonly int[] LoungeRoots = { 38, 43, 36, 36, 41, 34, 40, 33 };
    private static readonly bool[] LoungeMinor = { true, false, false, false, false, false, true, false };
    private static readonly int[][] LoungeVoicings =
    {
        new[] { 53, 57, 60, 64 }, new[] { 53, 57, 59, 64 }, new[] { 52, 55, 59, 62 }, new[] { 52, 55, 59, 62 },
        new[] { 57, 60, 64, 67 }, new[] { 56, 62, 67 }, new[] { 55, 59, 62, 66 }, new[] { 55, 58, 61, 64 },
    };
    // (beat, midi, beats): swung positions use .67.
    private static readonly float[] LoungeTune =
    {
        0, 69, 1.5f, 1.67f, 72, 0.33f, 2, 76, 2,
        4, 74, 1, 5, 71, 0.67f, 5.67f, 69, 0.33f, 6, 76, 2,
        8, 74, 1.5f, 9.67f, 71, 0.33f, 10, 67, 2,
        14, 64, 0.67f, 14.67f, 67, 0.33f, 15, 71, 1,
        16, 72, 1.5f, 17.67f, 69, 0.33f, 18, 76, 2,
        20, 74, 1, 21, 79, 1.5f, 22.67f, 77, 0.33f, 23, 74, 1,
        24, 71, 1, 25, 74, 0.67f, 25.67f, 78, 0.33f, 26, 76, 2,
        28, 73, 1, 29, 70, 1, 30, 67, 1, 31, 69, 1,
    };

    private static void RenderLounge(float[] b, ref uint noise)
    {
        float beat = SecondsPerBeat;
        for (int bar = 0; bar < _bars; bar++)
        {
            float t0 = bar * BarSeconds;
            int root = LoungeRoots[bar], next = LoungeRoots[(bar + 1) % _bars];
            // Walking bass: root, 3rd, 5th, then a chromatic step into the next root.
            int third = root + (LoungeMinor[bar] ? 3 : 4), fifth = root + 7;
            int approach = next + (next > root ? -1 : 1);
            int[] walk = { root, third, fifth, approach };
            for (int q = 0; q < 4; q++)
                Bass(b, t0 + q * beat, beat * 0.92f, Fold(walk[q]), 0.55f, bright: 0.45f, decay: 0.9f);
            // Rhodes: Charleston on odd bars (1, and-of-2), anticipations on even bars (2, and-of-4 pushed into the next).
            var v = LoungeVoicings[bar];
            if ((bar & 1) == 0)
            {
                Chord(b, t0, beat * 0.8f, v, 0.11f);
                Chord(b, t0 + beat * (1 + Swing), beat * 1.1f, v, 0.09f);
            }
            else
            {
                Chord(b, t0 + beat, beat * 0.7f, v, 0.09f);
                Chord(b, t0 + beat * (3 + Swing), beat * 1.2f, LoungeVoicings[(bar + 1) % _bars], 0.1f);
            }
            // Ride: ding, ding-a, ding, ding-a (swung skip beats), brushes on 2 and 4, a feathered kick.
            for (int q = 0; q < 4; q++)
            {
                Ride(b, t0 + q * beat, (q & 1) == 1 ? 0.2f : 0.15f, ref noise);
                if ((q & 1) == 1) Ride(b, t0 + (q + Swing) * beat, 0.1f, ref noise);
                if ((q & 1) == 1) Brush(b, t0 + q * beat, 0.14f, ref noise);
                Kick(b, t0 + q * beat, 0.12f);
            }
        }
        for (int i = 0; i + 2 < LoungeTune.Length; i += 3)
            Vibes(b, LoungeTune[i] * beat, LoungeTune[i + 2] * beat, (int)LoungeTune[i + 1], 0.13f);
    }

    // Funk in E: Em9 | Em9 | A9 | A9 | Em9 | Em9 | C9 | B7#9, 16th slap bass with octave pops and ghost notes and clav
    // on the off-16ths (the heavy 128 BPM arrangement is below).
    private static readonly int[] FunkRoots = { 28, 28, 33, 33, 28, 28, 36, 35 };
    private static readonly int[][] FunkVoicings =
    {
        new[] { 67, 71, 74, 78 }, new[] { 67, 71, 74, 78 }, new[] { 61, 67, 71, 76 }, new[] { 61, 67, 71, 76 },
        new[] { 67, 71, 74, 78 }, new[] { 67, 71, 74, 78 }, new[] { 64, 70, 74 }, new[] { 63, 69, 74 },
    };
    // (step, semitones over the root, length in steps, gain, pop 0/1)
    private static readonly float[] FunkBassA =
    {
        0, 0, 2, 1f, 0, 3, 0, 1, 0.35f, 0, 4, 0, 1, 0.7f, 0, 6, 12, 1, 0.85f, 1, 7, 10, 1, 0.6f, 0,
        8, 0, 2, 0.9f, 0, 10, 7, 1, 0.6f, 0, 11, 10, 1, 0.6f, 0, 13, 12, 1, 0.85f, 1, 14, 7, 1, 0.55f, 0, 15, 3, 1, 0.5f, 0,
    };
    private static readonly float[] FunkBassB =
    {
        0, 0, 2, 1f, 0, 3, 0, 1, 0.35f, 0, 4, 0, 1, 0.7f, 0, 6, 12, 1, 0.85f, 1, 7, 10, 1, 0.6f, 0,
        8, 0, 1, 0.9f, 0, 9, 0, 1, 0.35f, 0, 10, 12, 1, 0.85f, 1, 12, 5, 1, 0.65f, 0, 13, 6, 1, 0.65f, 0,
        14, 7, 1, 0.7f, 0, 15, 10, 1, 0.7f, 0,
    };
    private static readonly int[] FunkClavSteps = { 2, 5, 7, 10, 13, 15 };

    // Heavy funk at 128 BPM, 16 bars: the 8-bar form twice. Slap bass with a sine sub under every root hit, a busy
    // kick, snare + clap backbeat with ghost notes, 16th hats (accented 8ths, open hats on the "and"), a tom fill and a
    // crash into every 8th bar; the second pass doubles the clap and pushes the kick harder.
    private static readonly int[] FunkKickA = { 0, 3, 6, 8, 10, 14 };
    private static readonly int[] FunkKickB = { 0, 3, 6, 8, 10, 11, 14 };
    private static readonly float[] FunkTomHz = { 220, 220, 185, 185, 150, 150, 120, 110 };

    private static void RenderFunk(float[] b, ref uint noise)
    {
        float st = Step16;
        for (int bar = 0; bar < _bars; bar++)
        {
            float t0 = bar * BarSeconds;
            int f = bar % 8;
            bool second = bar >= 8, fill = f == 7;
            int root = Fold(FunkRoots[f]);
            BassPattern(b, t0, FunkRoots[f], (bar & 1) == 1 ? FunkBassB : FunkBassA, 0.7f);
            Sub(b, t0, st * 2.5f, root, 0.5f);
            Sub(b, t0 + 8 * st, st * 2f, root, 0.42f);
            foreach (int s in FunkClavSteps)
                Clav(b, t0 + s * st, st * 0.7f, FunkVoicings[f], s % 4 == 2 ? 0.09f : 0.065f);
            if (f == 2 || f == 6) Brass(b, t0 + 14 * st, st * 3f, FunkVoicings[f + 1], 0.12f);
            if (f == 3) Brass(b, t0 + 4 * st, st * 2f, FunkVoicings[f], 0.1f);
            if (f == 0) Crash(b, t0, 0.32f, ref noise);
            var kicks = second ? FunkKickB : FunkKickA;
            for (int s = 0; s < Steps; s++)
            {
                float t = t0 + s * st;
                if (fill && s >= 8)
                {
                    // Tom fill down the kit, kick under the last two.
                    Tom(b, t, FunkTomHz[s - 8], 0.6f);
                    if (s >= 14) Kick(b, t, 0.8f);
                    Hat(b, t, 0.05f, open: false, ref noise);
                    continue;
                }
                if (Array.IndexOf(kicks, s) >= 0) Kick(b, t, s == 0 || s == 8 ? 0.95f : 0.75f);
                if (s == 4 || s == 12)
                {
                    Snare(b, t, 0.6f, ref noise);
                    Clap(b, t, second ? 0.4f : 0.25f, ref noise);
                }
                else if (s == 7 || s == 9 || s == 15) Snare(b, t, 0.13f, ref noise);
                if (s == 6 || (second && s == 14)) Hat(b, t, 0.17f, open: true, ref noise);
                else Hat(b, t, (s & 1) == 0 ? 0.16f : 0.08f, open: false, ref noise);
            }
        }
    }

    // Disco-funk drive in D minor: Dm9 | Dm9 | Bbmaj7 | C9 | Dm9 | Dm9 | Gm9 | A7#9. Octave-bouncing 8th bass with 16th
    // pickups, four-on-the-floor, open hats on the off-beats, Rhodes chords and a short brass hook.
    private static readonly int[] DriveRoots = { 38, 38, 34, 36, 38, 38, 43, 33 };
    private static readonly int[][] DriveVoicings =
    {
        new[] { 60, 64, 65, 69 }, new[] { 60, 64, 65, 69 }, new[] { 57, 62, 65, 69 }, new[] { 58, 62, 64, 67 },
        new[] { 60, 64, 65, 69 }, new[] { 60, 64, 65, 69 }, new[] { 58, 62, 65, 69 }, new[] { 61, 67, 72 },
    };

    private static void RenderDrive(float[] b, ref uint noise)
    {
        float st = Step16, beat = SecondsPerBeat;
        for (int bar = 0; bar < _bars; bar++)
        {
            float t0 = bar * BarSeconds;
            int root = Fold(DriveRoots[bar]);
            for (int e = 0; e < 8; e++)
            {
                bool up = (e & 1) == 1;
                Bass(b, t0 + e * 2 * st, st * 1.6f, root + (up ? 12 : 0), up ? 0.6f : 0.75f, bright: up ? 1.6f : 0.8f, decay: 0.35f);
            }
            if ((bar & 1) == 1) // a 16th pickup run into the next bar
                for (int k = 0; k < 3; k++) Bass(b, t0 + (13 + k) * st, st * 0.8f, root + 7 + 3 * k, 0.5f, bright: 1.1f, decay: 0.2f);
            Chord(b, t0, beat * 1.4f, DriveVoicings[bar], 0.08f);
            Chord(b, t0 + beat * 2.5f, beat * 1.2f, DriveVoicings[bar], 0.07f);
            if (bar == 3 || bar == 7)
            {
                Brass(b, t0 + 8 * st, st * 1.5f, DriveVoicings[bar], 0.11f);
                Brass(b, t0 + 11 * st, st * 3f, DriveVoicings[(bar + 1) % _bars], 0.12f);
            }
            for (int s = 0; s < Steps; s++)
            {
                float t = t0 + s * st;
                if ((s & 3) == 0) Kick(b, t, 0.8f);
                if (s == 4 || s == 12) Snare(b, t, 0.5f, ref noise);
                else if (s == 11 || s == 15) Snare(b, t, 0.1f, ref noise);
                if ((s & 3) == 2) Hat(b, t, 0.15f, open: true, ref noise);
                else Hat(b, t, 0.07f, open: false, ref noise);
            }
        }
    }

    // Boss groove in A phrygian: A5 | Bb | A5 | Eb (tritone) twice. A half-time riff that leans on the b2 and the b5,
    // dissonant brass hits, a heavy backbeat on 3.
    private static readonly int[] BossRoots = { 33, 34, 33, 39, 33, 34, 33, 40 };
    private static readonly int[][] BossStabs =
    {
        new[] { 57, 60, 63 }, new[] { 58, 62, 65 }, new[] { 57, 60, 63 }, new[] { 63, 66, 69 },
        new[] { 57, 60, 63 }, new[] { 58, 62, 65 }, new[] { 57, 60, 63 }, new[] { 64, 68, 70 },
    };
    private static readonly float[] BossBass =
    {
        0, 0, 2, 1f, 0, 3, 0, 1, 0.4f, 0, 4, 12, 1, 0.8f, 1, 6, 1, 2, 0.75f, 0,
        8, 0, 1, 0.85f, 0, 10, 3, 1, 0.65f, 0, 11, 6, 2, 0.7f, 0, 13, 7, 1, 0.65f, 0, 14, 13, 1, 0.75f, 1, 15, 12, 1, 0.6f, 0,
    };

    private static void RenderBossGroove(float[] b, ref uint noise)
    {
        float st = Step16;
        for (int bar = 0; bar < _bars; bar++)
        {
            float t0 = bar * BarSeconds;
            BassPattern(b, t0, BossRoots[bar], BossBass, 0.65f);
            Brass(b, t0, st * 2f, BossStabs[bar], 0.1f);
            if ((bar & 1) == 1) Brass(b, t0 + 6 * st, st * 1.5f, BossStabs[bar], 0.09f);
            Chord(b, t0, BarSeconds * 0.9f, BossStabs[bar], 0.05f); // a dark Rhodes bed under the hits
            for (int s = 0; s < Steps; s++)
            {
                float t = t0 + s * st;
                if (s == 0 || s == 3 || s == 10) Kick(b, t, 0.85f);
                if (s == 8) Snare(b, t, 0.7f, ref noise);
                else if (s == 14 && (bar & 1) == 1) Snare(b, t, 0.2f, ref noise);
                if ((s & 1) == 0) Hat(b, t, (s & 3) == 0 ? 0.12f : 0.08f, open: s == 12, ref noise);
            }
        }
    }

    // "Showdown": an original fast big-band swing in F minor at 288 BPM, written as a drum feature (style only; no
    // existing tune). A (bars 0-7): walking bass, ride and hi-hat, a trumpet tune over sax pads. B (8-15): the shout
    // chorus, band hits on the beat and the drums fill every gap. C (16-21): drum solo over a pedal C that builds from
    // triplets to a 16th snare roll. D (22-23): band hits with crashes, then back to the top.
    private const int SdFm = 0, SdDb7 = 1, SdC7 = 2, SdGb7 = 3;
    private static readonly int[] SdRoots = { 41, 37, 36, 42 };
    private static readonly bool[] SdMinor = { true, false, false, false };
    private static readonly int[][] SdVoicings =
    {
        new[] { 56, 60, 63, 67 }, new[] { 53, 56, 59, 63 }, new[] { 52, 55, 58, 61 }, new[] { 52, 58, 61, 66 },
    };
    private static readonly int[] SdChart =
    {
        SdFm, SdFm, SdDb7, SdC7, SdFm, SdFm, SdGb7, SdC7,          // A
        SdFm, SdFm, SdDb7, SdDb7, SdGb7, SdGb7, SdC7, SdC7,        // B
        SdC7, SdC7, SdC7, SdC7, SdC7, SdC7,                        // C (pedal)
        SdC7, SdFm,                                                // D
    };
    // A-section trumpet: (bar, beat, midi, beats), played an octave up.
    private static readonly float[] SdTune =
    {
        0, 0, 72, 3, 0, 3, 68, 1,
        1, 0, 67, 2, 1, 2, 65, 1, 1, 3, 64, 1,
        2, 0, 65, 2, 2, 2, 68, 1, 2, 3, 71, 1,
        3, 0, 70, 1, 3, 1, 73, 1, 3, 2, 76, 2,
        4, 0, 77, 3, 4, 3, 75, 1,
        5, 0, 72, 2, 5, 2, 68, 1, 5, 3, 67, 1,
        6, 0, 70, 2, 6, 2, 73, 1, 6, 3, 76, 1,
        7, 0, 73, 1, 7, 1, 71, 1, 7, 2, 67, 1, 7, 3, 64, 1,
    };
    private static readonly float[] SdOutroHits = { 0f, 1.5f, 3f };
    private const float SdSwing = 0.62f; // at 288 BPM the swing flattens out

    private static void RenderShowdown(float[] b, ref uint noise)
    {
        float beat = SecondsPerBeat;
        var one = new int[1];
        for (int bar = 0; bar < _bars; bar++)
        {
            float t0 = bar * BarSeconds;
            int chord = SdChart[bar], next = SdChart[(bar + 1) % _bars];
            int root = Fold(SdRoots[chord]);
            var v = SdVoicings[chord];
            bool a = bar < 8, shout = bar >= 8 && bar < 16, solo = bar >= 16 && bar < 22;

            // ---- bass
            if (a || shout)
            {
                int third = root + (SdMinor[chord] ? 3 : 4), nextRoot = Fold(SdRoots[next]);
                int approach = nextRoot + (nextRoot > root ? -1 : 1);
                Bass(b, t0, beat * 0.9f, Fold(root), 0.6f, bright: 0.6f, decay: 0.5f);
                Bass(b, t0 + beat, beat * 0.9f, Fold(third), 0.6f, bright: 0.6f, decay: 0.5f);
                Bass(b, t0 + 2 * beat, beat * 0.9f, Fold(root + 7), 0.6f, bright: 0.6f, decay: 0.5f);
                Bass(b, t0 + 3 * beat, beat * 0.9f, Fold(approach), 0.6f, bright: 0.6f, decay: 0.5f);
            }
            else if (solo) Bass(b, t0, beat * 0.8f, root, 0.55f, bright: 0.5f, decay: 0.5f);

            // ---- band
            if (a)
            {
                Brass(b, t0, BarSeconds * 0.95f, v, 0.035f); // sax pad
                for (int i = 0; i + 3 < SdTune.Length; i += 4)
                {
                    if ((int)SdTune[i] != bar) continue;
                    one[0] = (int)SdTune[i + 2] + 12;
                    Brass(b, t0 + SdTune[i + 1] * beat, SdTune[i + 3] * beat * 0.92f, one, 0.12f);
                }
            }
            else if (shout)
            {
                Brass(b, t0, beat * 1.2f, v, 0.11f);
                Brass(b, t0 + 2.5f * beat, beat * 0.4f, v, 0.1f);
                if ((bar & 1) == 1) Brass(b, t0 + 3.5f * beat, beat * 0.5f, SdVoicings[next], 0.11f);
            }
            else if (!solo)
            {
                if (bar == 22)
                    foreach (float h in SdOutroHits) Brass(b, t0 + h * beat, beat * (h == 3 ? 0.9f : 0.5f), v, 0.12f);
                else Brass(b, t0, beat * 3f, v, 0.12f);
            }

            // ---- drums
            if (a)
            {
                for (int q = 0; q < 4; q++)
                {
                    float t = t0 + q * beat;
                    Ride(b, t, 0.2f, ref noise);
                    if ((q & 1) == 1)
                    {
                        Ride(b, t + SdSwing * beat, 0.12f, ref noise);
                        Hat(b, t, 0.12f, open: false, ref noise); // hi-hat foot on 2 and 4
                    }
                    Kick(b, t, 0.18f);
                    if (Hash01(bar * 4 + q, 11) < 0.35f) Snare(b, t + SdSwing * beat, 0.16f, ref noise); // comping
                }
                if (bar == 7) Fill(b, t0 + 2 * beat, 6, beat / 3, 0.35f, ref noise);
            }
            else if (shout)
            {
                Crash(b, t0, 0.28f, ref noise);
                Kick(b, t0, 0.8f);
                Kick(b, t0 + 2.5f * beat, 0.6f);
                Snare(b, t0 + 2.5f * beat, 0.4f, ref noise);
                Fill(b, t0 + beat, 4, beat / 3, 0.32f, ref noise); // triplets in the gap after the hit
                Ride(b, t0 + 3 * beat, 0.14f, ref noise);
                Hat(b, t0 + beat, 0.1f, open: false, ref noise);
                Hat(b, t0 + 3 * beat, 0.1f, open: false, ref noise);
            }
            else if (solo)
            {
                int k = bar - 16;
                if (k < 2) Fill(b, t0, 12, beat / 3, 0.28f + 0.04f * k, ref noise); // 8th triplets around the kit
                else if (k < 4)
                {
                    for (int i = 0; i < 16; i++)
                    {
                        float t = t0 + i * beat / 4;
                        if ((i & 3) == 0)
                        {
                            Kick(b, t, 0.7f);
                            Tom(b, t, 110 + 40 * ((i >> 2) & 1), 0.45f);
                        }
                        else Snare(b, t, (i & 1) == 0 ? 0.3f : 0.18f, ref noise);
                    }
                }
                else
                {
                    if (k == 4) Crash(b, t0, 0.35f, ref noise);
                    for (int i = 0; i < 16; i++) // the roll: 16ths, crescendo over two bars
                    {
                        float t = t0 + i * beat / 4;
                        float grow = ((k - 4) * 16 + i) / 32f;
                        Snare(b, t, 0.15f + 0.5f * grow, ref noise);
                        if ((i & 3) == 0) Kick(b, t, 0.6f + 0.3f * grow);
                    }
                }
                Hat(b, t0 + beat, 0.1f, open: false, ref noise);
                Hat(b, t0 + 3 * beat, 0.1f, open: false, ref noise);
            }
            else if (bar == 22)
            {
                foreach (float h in SdOutroHits)
                {
                    Crash(b, t0 + h * beat, 0.3f, ref noise);
                    Kick(b, t0 + h * beat, 0.9f);
                    Snare(b, t0 + h * beat, 0.5f, ref noise);
                }
            }
            else
            {
                Crash(b, t0, 0.4f, ref noise);
                Kick(b, t0, 1f);
                for (int i = 0; i < 10; i++) Snare(b, t0 + i * beat / 4, 0.12f + 0.05f * i, ref noise); // swell into the top
            }
        }
    }

    /// <summary>A fill: <paramref name="hits"/> notes <paramref name="step"/> apart, snare and toms walking down.</summary>
    private static void Fill(float[] b, float start, int hits, float step, float gain, ref uint noise)
    {
        for (int i = 0; i < hits; i++)
        {
            float t = start + i * step;
            int slot = i % 4;
            if (slot == 0) Snare(b, t, gain, ref noise);
            else Tom(b, t, 240 - 45 * slot - 10 * (i / 4), gain);
            if (i % 3 == 0) Kick(b, t, gain * 1.2f);
        }
    }

    /// <summary>Cheap integer hash → [0, 1) for deterministic comping (no System.Random in the synth).</summary>
    private static float Hash01(int a, int b)
    {
        uint h = (uint)a * 0x8DA6B343u ^ (uint)b * 0xD8163841u;
        h ^= h >> 13;
        h *= 0x85EBCA6Bu;
        h ^= h >> 16;
        return (h & 0xFFFF) / 65536f;
    }

    // ---------------------------------------------------------------- instruments

    /// <summary>Plays a (step, semis, steps, gain, pop) bass pattern over a root.</summary>
    private static void BassPattern(float[] b, float t0, int root, float[] pattern, float gain)
    {
        float st = Step16;
        root = Fold(root);
        for (int i = 0; i + 4 < pattern.Length; i += 5)
        {
            bool pop = pattern[i + 4] > 0;
            Bass(b, t0 + pattern[i] * st, pattern[i + 2] * st * 0.9f, root + (int)pattern[i + 1], gain * pattern[i + 3],
                bright: pop ? 2.2f : 0.9f, decay: pop ? 0.18f : 0.4f);
        }
    }

    /// <summary>Keeps bass notes between E1 and G2 so the low end stays tight.</summary>
    private static int Fold(int midi)
    {
        while (midi > 43) midi -= 12;
        while (midi < 28) midi += 12;
        return midi;
    }

    /// <summary>
    /// Plucked electric / upright bass: a sine fundamental, a sub-octave-free body, and upper harmonics that decay
    /// faster the higher they are (brighter for slaps). Gated at <paramref name="seconds"/> with a short release.
    /// </summary>
    private static void Bass(float[] b, float start, float seconds, int midi, float gain, float bright, float decay)
    {
        float hz = Hz(midi);
        const float release = 0.04f;
        int len = (int)((seconds + release) * Rate);
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            float env = MathF.Min(1, t / 0.004f) * MathF.Exp(-t / (decay + 0.25f));
            if (t > seconds) env *= MathF.Max(0, 1 - (t - seconds) / release);
            float w = 2 * MathF.PI * hz * t;
            float s = MathF.Sin(w);
            for (int k = 2; k <= 6; k++) s += bright * (0.55f / k) * MathF.Exp(-t * k * 9 / (decay * 4 + 0.6f)) * MathF.Sin(k * w);
            b[Wrap(b, start, i)] += gain * env * MathF.Tanh(1.3f * s);
        }
    }

    /// <summary>FM electric piano chord: each voice a sine with a decaying self-modulation and a little tine click.</summary>
    private static void Chord(float[] b, float start, float seconds, int[] notes, float gain)
    {
        foreach (int n in notes) EPiano(b, start, seconds, n, gain);
    }

    private static void EPiano(float[] b, float start, float seconds, int midi, float gain)
    {
        float hz = Hz(midi);
        const float release = 0.25f;
        int len = (int)((seconds + release) * Rate);
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            float env = MathF.Min(1, t / 0.006f) * MathF.Exp(-t / 1.4f);
            if (t > seconds) env *= MathF.Max(0, 1 - (t - seconds) / release);
            float w = 2 * MathF.PI * hz * t;
            float mod = 1.1f * MathF.Exp(-t / 0.3f) + 0.2f;
            float s = MathF.Sin(w + mod * MathF.Sin(w)) + 0.12f * MathF.Exp(-t / 0.04f) * MathF.Sin(7 * w);
            b[Wrap(b, start, i)] += Melodic * gain * env * s;
        }
    }

    /// <summary>Clavinet-ish stab: bright buzzy harmonics with a fast decay, very short.</summary>
    private static void Clav(float[] b, float start, float seconds, int[] notes, float gain)
    {
        foreach (int n in notes)
        {
            float hz = Hz(n);
            int len = (int)((seconds + 0.02f) * Rate);
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / Rate;
                float env = MathF.Min(1, t / 0.002f) * MathF.Exp(-t / 0.06f);
                if (t > seconds) env *= MathF.Max(0, 1 - (t - seconds) / 0.02f);
                float w = 2 * MathF.PI * hz * t, s = 0;
                for (int k = 1; k <= 7; k++) s += ((k & 1) == 1 ? 1f : 0.55f) / k * MathF.Sin(k * w);
                b[Wrap(b, start, i)] += Melodic * gain * env * s;
            }
        }
    }

    /// <summary>Brass stab: saw-like harmonics that open up over 40 ms, with a small upward scoop into the pitch.</summary>
    private static void Brass(float[] b, float start, float seconds, int[] notes, float gain)
    {
        foreach (int n in notes)
        {
            float hz = Hz(n);
            const float release = 0.08f;
            int len = (int)((seconds + release) * Rate);
            float phase = 0;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / Rate;
                float env = MathF.Min(1, t / 0.015f);
                if (t > seconds) env *= MathF.Max(0, 1 - (t - seconds) / release);
                float open = MathF.Min(1, t / 0.04f);
                phase += 2 * MathF.PI * hz * (1 - 0.03f * MathF.Exp(-t / 0.03f)) / Rate;
                float s = 0;
                for (int k = 1; k <= 6; k++) s += MathF.Pow(open, k - 1) / k * MathF.Sin(k * phase);
                b[Wrap(b, start, i)] += Melodic * gain * env * s;
            }
        }
    }

    /// <summary>Vibraphone: a sine with a quiet 4th partial and a slow tremolo.</summary>
    private static void Vibes(float[] b, float start, float seconds, int midi, float gain)
    {
        float hz = Hz(midi);
        int len = (int)((seconds + 0.6f) * Rate);
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            float env = MathF.Min(1, t / 0.003f) * MathF.Exp(-t / 1.1f);
            if (t > seconds) env *= MathF.Max(0, 1 - (t - seconds) / 0.6f);
            float trem = 1 - 0.18f * (0.5f + 0.5f * MathF.Sin(2 * MathF.PI * 5.5f * t));
            float w = 2 * MathF.PI * hz * t;
            float s = MathF.Sin(w) + 0.18f * MathF.Exp(-t / 0.15f) * MathF.Sin(4 * w);
            b[Wrap(b, start, i)] += Melodic * gain * env * trem * s;
        }
    }

    private static void Kick(float[] b, float start, float gain)
    {
        int len = (int)(0.3f * Rate);
        float phase = 0;
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            phase += 2 * MathF.PI * (48 + 120 * MathF.Exp(-t / 0.03f)) / Rate;
            b[Wrap(b, start, i)] += gain * MathF.Sin(phase) * MathF.Exp(-t / 0.12f);
        }
    }

    /// <summary>Sub bass: a plain sine at the bass note that adds weight under the plucked bass.</summary>
    private static void Sub(float[] b, float start, float seconds, int midi, float gain)
    {
        float hz = Hz(midi);
        const float release = 0.05f;
        int len = (int)((seconds + release) * Rate);
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            float env = MathF.Min(1, t / 0.006f) * MathF.Exp(-t / 0.5f);
            if (t > seconds) env *= MathF.Max(0, 1 - (t - seconds) / release);
            b[Wrap(b, start, i)] += gain * env * MathF.Sin(2 * MathF.PI * hz * t);
        }
    }

    /// <summary>Tom: a sine that drops a little in pitch, with a short decay.</summary>
    private static void Tom(float[] b, float start, float hz, float gain)
    {
        int len = (int)(0.32f * Rate);
        float phase = 0;
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            phase += 2 * MathF.PI * hz * (1 + 0.45f * MathF.Exp(-t / 0.025f)) / Rate;
            b[Wrap(b, start, i)] += gain * MathF.Sin(phase) * MathF.Exp(-t / 0.16f);
        }
    }

    /// <summary>Crash cymbal: a long bright noise wash with a metallic shimmer.</summary>
    private static void Crash(float[] b, float start, float gain, ref uint noise)
    {
        int len = (int)(1.4f * Rate);
        float last = 0;
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            float n = Noise(ref noise);
            float hp = n - last;
            last = n;
            float shimmer = MathF.Sin(2 * MathF.PI * 5300 * t) * MathF.Sin(2 * MathF.PI * 7100 * t);
            b[Wrap(b, start, i)] += gain * (0.6f * hp + 0.15f * shimmer) * MathF.Exp(-t / 0.45f) * MathF.Min(1, t / 0.002f);
        }
    }

    /// <summary>Hand clap: three quick noise bursts, then a short tail.</summary>
    private static void Clap(float[] b, float start, float gain, ref uint noise)
    {
        int len = (int)(0.18f * Rate);
        float last = 0;
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            float n = Noise(ref noise);
            float band = n - 0.4f * last;
            last = n;
            float burst = t < 0.03f ? MathF.Exp(-(t % 0.01f) / 0.003f) : MathF.Exp(-(t - 0.03f) / 0.05f);
            b[Wrap(b, start, i)] += gain * band * burst;
        }
    }

    private static void Snare(float[] b, float start, float gain, ref uint noise)
    {
        int len = (int)(0.22f * Rate);
        float last = 0;
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            float n = Noise(ref noise);
            float bright = n - 0.6f * last;
            last = n;
            float body = MathF.Sin(2 * MathF.PI * 185 * t) * MathF.Exp(-t / 0.045f);
            b[Wrap(b, start, i)] += gain * (0.55f * body + 0.6f * bright * MathF.Exp(-t / 0.07f));
        }
    }

    private static void Hat(float[] b, float start, float gain, bool open, ref uint noise)
    {
        int len = (int)((open ? 0.18f : 0.05f) * Rate);
        float last = 0;
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            float n = Noise(ref noise);
            float hp = n - last;
            last = n;
            b[Wrap(b, start, i)] += gain * hp * MathF.Exp(-t / (open ? 0.06f : 0.012f));
        }
    }

    /// <summary>Ride cymbal: bright noise wash plus two inharmonic bell partials.</summary>
    private static void Ride(float[] b, float start, float gain, ref uint noise)
    {
        int len = (int)(0.6f * Rate);
        float last = 0;
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            float n = Noise(ref noise);
            float hp = n - last;
            last = n;
            float bell = MathF.Sin(2 * MathF.PI * 3150 * t) + 0.7f * MathF.Sin(2 * MathF.PI * 4730 * t);
            b[Wrap(b, start, i)] += gain * (0.35f * hp * MathF.Exp(-t / 0.18f) + 0.12f * bell * MathF.Exp(-t / 0.35f));
        }
    }

    /// <summary>Brush on the snare: soft, dark noise with a slow swish attack.</summary>
    private static void Brush(float[] b, float start, float gain, ref uint noise)
    {
        int len = (int)(0.2f * Rate);
        float lp = 0;
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / Rate;
            lp += 0.35f * (Noise(ref noise) - lp);
            b[Wrap(b, start, i)] += gain * lp * MathF.Min(1, t / 0.02f) * MathF.Exp(-t / 0.08f);
        }
    }

    private static float Noise(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0xFFFF) / 32768f - 1f;
    }

    // The calm loops sit near -20 dBFS RMS at their 0.42 peak; the grooves (denser, soft-clipped) are matched to that
    // by RMS rather than by peak, so switching boards doesn't jump in loudness. The peak is capped for headroom.
    private const float GrooveRmsDb = -19.5f, GroovePeakCap = 0.6f;

    /// <summary>The <see cref="Wav"/> peak that puts the groove at <see cref="GrooveRmsDb"/>.</summary>
    private static float GroovePeak(float[] b)
    {
        double sum = 0;
        float peak = 0;
        foreach (float f in b) { sum += f * f; peak = MathF.Max(peak, MathF.Abs(f)); }
        float rms = (float)Math.Sqrt(sum / b.Length);
        if (rms <= 0 || peak <= 0) return 0.42f;
        float target = MathF.Pow(10, GrooveRmsDb / 20);
        return MathF.Min(GroovePeakCap, target / rms * peak);
    }

    /// <summary>
    /// Bus glue: a gentle soft clip after normalising, so drum peaks don't push the bass and chords down when
    /// <see cref="Wav"/> normalises to its peak (the grooves then sit at about the calm loops' loudness).
    /// </summary>
    private static void Glue(float[] b)
    {
        float peak = 0;
        foreach (float f in b) peak = MathF.Max(peak, MathF.Abs(f));
        if (peak <= 0) return;
        const float drive = 1.4f;
        float norm = 1 / peak, outGain = 1 / MathF.Tanh(drive);
        for (int i = 0; i < b.Length; i++) b[i] = MathF.Tanh(drive * b[i] * norm) * outGain;
    }
}
