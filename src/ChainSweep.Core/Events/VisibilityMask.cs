using System;

namespace ChainSweep.Core.Events;

/// <summary>
/// What the player can see this frame under Fog or Eclipse (ARCHITECTURE §9): per cell, whether its number shows and
/// whether a revealed tile is drawn fogged (flat, 35% brightness, ARTSTYLE §4.2). Flags always stay visible. A
/// rendering hint only: it never changes board state. One buffer per event, refilled on each request (no allocation).
/// </summary>
public sealed class VisibilityMask
{
    private const byte NumberHidden = 1;
    private const byte Fogged = 2;

    private readonly byte[] _v;

    internal VisibilityMask(int cellCount)
    {
        _v = new byte[cellCount];
    }

    public int Count => _v.Length;

    /// <summary>The tile's number may be drawn.</summary>
    public bool ShowsNumber(int cell) => (_v[cell] & NumberHidden) == 0;

    /// <summary>Fog: a revealed tile outside the radius looks flat and unnumbered.</summary>
    public bool IsFogged(int cell) => (_v[cell] & Fogged) != 0;

    internal void Clear() => Array.Clear(_v);

    internal void HideNumber(int cell) => _v[cell] |= NumberHidden;

    internal void Fog(int cell) => _v[cell] |= NumberHidden | Fogged;
}
