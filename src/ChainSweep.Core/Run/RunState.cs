using ChainSweep.Core.Common;

namespace ChainSweep.Core.Run;

/// <summary>
/// Where a run stands (GAMELOGIC §5): ante, which board of the ante, the ante's boss, win / game over, and the stats
/// the game-over screen shows. Owned and mutated by <see cref="BoardSession"/>; read-only to Presentation.
/// </summary>
public sealed class RunState
{
    /// <summary>True between <see cref="BoardSession.StartRun"/> and the next ResetRun. Free boards (NewBoard) leave it false.</summary>
    public bool IsActive { get; internal set; }

    /// <summary>1-based ante. Antes above tuning.run.winAnte are Endless.</summary>
    public int Ante { get; internal set; }

    /// <summary>0 = Small, 1 = Big, 2 = Boss.</summary>
    public int BoardInAnte { get; internal set; }

    public BoardKind Kind => AnteRules.KindAt(BoardInAnte);

    /// <summary>This ante's Boss Field (drawn at the start of the ante), or null if no boss is eligible.</summary>
    public BossDef? Boss { get; internal set; }

    /// <summary>The run is over (out of hearts, or a board fully cleared below its target, GAMELOGIC §5.3).</summary>
    public bool IsOver { get; internal set; }

    /// <summary>The Ante-8 Boss Field was beaten (GAMELOGIC §5: win screen, then the choice to continue).</summary>
    public bool HasWon { get; internal set; }

    /// <summary>True on the cash out that won the run, until the next board starts (Presentation shows the win screen).</summary>
    public bool JustWon { get; internal set; }

    /// <summary>Boards cashed out in this run.</summary>
    public int BoardsWon { get; internal set; }

    /// <summary>Best single action of the run (ARTSTYLE §6 game over: "best action").</summary>
    public BigScore BestAction { get; internal set; }
    /// <summary>Chips × Mult of <see cref="BestAction"/>.</summary>
    public double BestActionChips { get; internal set; }
    public double BestActionMult { get; internal set; }

    /// <summary>Highest combo reached in the run.</summary>
    public int BestCombo { get; internal set; }

    /// <summary>The run's kit (GAMELOGIC §12; Classic by default and on free boards).</summary>
    public KitDef Kit { get; internal set; } = null!;

    /// <summary>The run's stake (GAMELOGIC §11.2; White by default).</summary>
    public StakeDef Stake { get; internal set; } = null!;

    /// <summary>The offered Gentle run (GAMELOGIC §11.2: combo window +2 s, a leaf in run history).</summary>
    public bool Gentle { get; internal set; }

    /// <summary>The seed was typed in: an unscored run (GAMELOGIC §14).</summary>
    public bool Seeded { get; internal set; }

    /// <summary>An Endless Field run (GAMELOGIC §13, M8): one infinite board, no antes, targets or shop.</summary>
    public bool IsField { get; internal set; }

    /// <summary>Hearts lost to mines this run (Glass Heart, GAMELOGIC §8.5). Saved (v6).</summary>
    public int HeartsLost { get; internal set; }

    /// <summary>Survey Map level per number 0..8 (GAMELOGIC §8.7); 1 = not levelled. Saved (v6).</summary>
    internal int[] MapLevels { get; } = new int[Scoring.ActionContext.NumberSlots];

    /// <summary>Survey Map level of <paramref name="number"/> (1 = base).</summary>
    public int MapLevel(int number) => (uint)number < (uint)MapLevels.Length ? MapLevels[number] : 1;

    internal void Reset()
    {
        HeartsLost = 0;
        System.Array.Fill(MapLevels, 1);
        IsActive = false;
        Ante = 1;
        BoardInAnte = 0;
        Boss = null;
        IsOver = false;
        HasWon = false;
        JustWon = false;
        BoardsWon = 0;
        BestAction = BigScore.Zero;
        BestActionChips = BestActionMult = 0;
        BestCombo = 0;
        IsField = false;
    }
}
