namespace ChainSweep.Core.Run.Save;

/// <summary>
/// A saved run (ARCHITECTURE §14): plain data, JSON via <see cref="SaveCodec"/>. Written after each board (in the
/// shop) and on quit. Exactly one of <see cref="Shop"/> (between boards) or <see cref="Board"/> (mid-board) is set.
/// Mid-board, every field here is the state when the board started; loading rebuilds the board from the run seed
/// (Hash64(seed, "board", ante, boardInAnte)) and replays <see cref="BoardSave.Commands"/>.
/// </summary>
public sealed class RunSave
{
    public int SaveVersion { get; set; }
    /// <summary>A run (antes) or an Endless Field run (v5, M8). v4 saves are runs.</summary>
    public RunMode Mode { get; set; }
    public ulong RunSeed { get; set; }
    public int Ante { get; set; }
    public int BoardInAnte { get; set; }
    /// <summary>This ante's Boss Field id (v2). Drawn again from the run seed if missing or unknown.</summary>
    public string? Boss { get; set; }
    public bool HasWon { get; set; }
    public int BoardsWon { get; set; }
    public int Hearts { get; set; }
    public int Gold { get; set; }
    /// <summary>BigScore text (BigScore.ToString / Parse).</summary>
    public string TotalScore { get; set; } = "0";
    public string BestAction { get; set; } = "0";
    public double BestActionChips { get; set; }
    public double BestActionMult { get; set; }
    public int BestCombo { get; set; }
    /// <summary>The kit id (v4, M7). v3 saves load as Classic.</summary>
    public string Kit { get; set; } = "classic";
    /// <summary>The stake id (v4). v3 saves load as White.</summary>
    public string Stake { get; set; } = "white";
    /// <summary>The Gentle seed run (v4).</summary>
    public bool Gentle { get; set; }
    /// <summary>The seed was typed in (v4): unscored.</summary>
    public bool Seeded { get; set; }
    /// <summary>Item ids per slot (null = empty), in slot order.</summary>
    public string?[] Items { get; set; } = System.Array.Empty<string?>();
    /// <summary>Per-slot behaviour state (Second Wind "used").</summary>
    public int[] ItemStates { get; set; } = System.Array.Empty<int>();
    public string?[] Consumables { get; set; } = System.Array.Empty<string?>();
    /// <summary>A pending Double Down (consumable id) or null.</summary>
    public string? PendingMult { get; set; }
    /// <summary>Index of the last shop visit (-1 before the first).</summary>
    public int ShopVisit { get; set; }
    /// <summary>Game time (BoardSession.NowMs) at save time, or at board start for a mid-board save.</summary>
    public double ClockMs { get; set; }
    /// <summary>Survey Map level per number 0..8 (v6, GAMELOGIC §8.7); 1 = base.</summary>
    public int[] MapLevels { get; set; } = System.Array.Empty<int>();
    /// <summary>Hearts lost this run (v6; Glass Heart reads it).</summary>
    public int HeartsLost { get; set; }
    public ShopSave? Shop { get; set; }
    public BoardSave? Board { get; set; }
}
