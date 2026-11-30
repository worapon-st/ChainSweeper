namespace ChainSweep.Godot.Scripts;

/// <summary>Procedural SFX set (ARTSTYLE §10). Dig and Chord are pitch-shifted per combo step.</summary>
public enum SfxId
{
    Dig,
    Cascade,
    Flag,
    Unflag,
    Chord,
    MineHit,
    DeadClick,
    ComboTier,
    ComboBreak,
    FullClear,
    UiClick,
    ItemTrigger,
    Consumable,
    Buy,
    Sell,
    Reroll,
    CashTick,
    Error,
    // M5 environment events (ARTSTYLE §10 placeholders).
    EventStart,
    SandWarning,
    SandGust,
    FloodRise,
    GoldVein,
    Aftershock,
    // M9 (ARTSTYLE §10): the board score count-up's soft clicks.
    ScoreTick,
}
