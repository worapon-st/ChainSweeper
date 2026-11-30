namespace ChainSweep.Core.Common;

/// <summary>
/// Allocation-free 64-bit hashing used to derive RNG stream seeds (ARCHITECTURE.md §13).
/// FNV-1a over the inputs, finished with a SplitMix64 avalanche.
/// </summary>
public static class Hash64
{
    private const ulong FnvOffset = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;

    public static ulong Combine(ulong seed, string name, long a = 0, long b = 0)
    {
        ulong h = FnvOffset;
        h = MixU64(h, seed);
        for (int i = 0; i < name.Length; i++)
        {
            h ^= name[i];
            h = unchecked(h * FnvPrime);
        }
        h = MixU64(h, unchecked((ulong)a));
        h = MixU64(h, unchecked((ulong)b));
        return Avalanche(h);
    }

    public static ulong Combine(ulong seed, long a, long b)
    {
        ulong h = FnvOffset;
        h = MixU64(h, seed);
        h = MixU64(h, unchecked((ulong)a));
        h = MixU64(h, unchecked((ulong)b));
        return Avalanche(h);
    }

    private static ulong MixU64(ulong h, ulong v)
    {
        for (int i = 0; i < 8; i++)
        {
            h ^= (v >> (i * 8)) & 0xFF;
            h = unchecked(h * FnvPrime);
        }
        return h;
    }

    private static ulong Avalanche(ulong z)
    {
        unchecked
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
