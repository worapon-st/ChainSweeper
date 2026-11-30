namespace ChainSweep.Godot.Scripts;

/// <summary>ARTSTYLE §12 remappable keyboard actions (Esc and F11 stay fixed; the mouse has its own left-handed swap).</summary>
public enum KeyAction
{
    Consumable1,
    Consumable2,
    Consumable3,
    Ledger,
    NewRun,
    CashOut,
    /// <summary>Items+: the fourth consumable slot (appended, so the existing indices stay put).</summary>
    Consumable4,
}
