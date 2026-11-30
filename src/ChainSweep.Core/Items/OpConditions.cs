using System;

namespace ChainSweep.Core.Items;

/// <summary>Closed set of op conditions (ARCHITECTURE.md §8), ANDed together. Parameters live on <see cref="ItemOp"/>.</summary>
[Flags]
public enum OpConditions : uint
{
    None = 0,
    /// <summary>combo after the action ≥ ItemOp.ComboAtLeast.</summary>
    ComboAtLeast = 1,
    /// <summary>two direct tiles show the same number.</summary>
    DirectHasPair = 2,
    /// <summary>at least one direct tile is on the board edge.</summary>
    DirectOnEdge = 4,
    /// <summary>action kind == ItemOp.Action.</summary>
    ActionIs = 8,
    BoardShapeRect = 16,
    BoardShapeHex = 32,
    /// <summary>this board's event id == ItemOp.EventId (Fog Lamp: during Fog).</summary>
    EventIs = 64,
    /// <summary>Items+ Wide Net: cascade tiles ≥ ItemOp.CascadeAtLeast.</summary>
    CascadeAtLeast = 128,
    /// <summary>Items+ First Blood: the board's first scoring action.</summary>
    FirstAction = 256,
    /// <summary>Items+ Perfect Read: every flag on the board is on a mine.</summary>
    FlagsAllCorrect = 512,
    /// <summary>flags on the board ≥ ItemOp.FlagsAtLeast.</summary>
    FlagsAtLeast = 1024,
    /// <summary>Items+ Full House: the direct tiles hold a number 3+ times and another 2+ times.</summary>
    DirectFullHouse = 2048,
    /// <summary>Items+ Monochrome: every revealed tile shows the same number (at least ItemOp.SameNumberMinTiles tiles).</summary>
    RevealedSameNumber = 4096,
    /// <summary>Items+ Clean Sweep: the action revealed the last hidden safe tile of a row or column (hex: a line).</summary>
    CompletesLine = 8192,
    /// <summary>Items+ Centre Mass: a direct tile within ItemOp.CentreRadius of the board centre.</summary>
    DirectNearCentre = 16384,
    /// <summary>Items+ Leader: the acting slot == ItemOp.SlotIs.</summary>
    SlotIs = 32768,
    /// <summary>The item's per-board counter is &gt; 0 (Encore pending, Dune Rider, Gambler's Coin won).</summary>
    Armed = 65536,
    /// <summary>The item's per-board counter is 0.</summary>
    NotArmed = 131072,
    /// <summary>Items+ Three's Company / Snake Eyes / Sharpshooter: a tile count is in [TileCountMin, TileCountMax].</summary>
    TileCount = 262144,
}
