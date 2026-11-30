using System;

namespace ChainSweep.Core.Common.Rng;

/// <summary>
/// PCG32 (XSH RR) generator. Deterministic across platforms; the only randomness source in Core
/// (CLAUDE.md hard rule 1: never System.Random). Create instances through <see cref="RngStreams"/>.
/// </summary>
public sealed class Pcg32
{
    private const ulong Multiplier = 6364136223846793005UL;

    private ulong _state;
    private readonly ulong _inc;

    public Pcg32(ulong seed, ulong sequence)
    {
        _inc = (sequence << 1) | 1UL;
        _state = 0;
        NextUInt();
        _state += seed;
        NextUInt();
    }

    private Pcg32(ulong state, ulong inc, bool raw)
    {
        _state = state;
        _inc = inc;
    }

    /// <summary>Raw generator state, for saves (ARCHITECTURE §14). Restore with <see cref="FromState"/>.</summary>
    internal ulong State => _state;
    internal ulong Increment => _inc;

    internal static Pcg32 FromState(ulong state, ulong increment) => new(state, increment, raw: true);

    public uint NextUInt()
    {
        ulong old = _state;
        _state = unchecked(old * Multiplier + _inc);
        uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
        int rot = (int)(old >> 59);
        return (xorShifted >> rot) | (xorShifted << ((-rot) & 31));
    }

    /// <summary>Uniform integer in [0, bound). Unbiased (rejection sampling).</summary>
    public int NextInt(int bound)
    {
        if (bound <= 0) throw new ArgumentOutOfRangeException(nameof(bound));
        uint b = (uint)bound;
        uint threshold = (uint)(-(int)b) % b; // = (2^32 - b) % b
        while (true)
        {
            uint r = NextUInt();
            if (r >= threshold) return (int)(r % b);
        }
    }

    /// <summary>Uniform double in [0, 1) with 32 bits of randomness.</summary>
    public double NextDouble() => NextUInt() * (1.0 / 4294967296.0);
}
