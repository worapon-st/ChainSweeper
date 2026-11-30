namespace ChainSweep.Core.Events;

/// <summary>
/// GAMELOGIC §10.2 Blood Moon (mixed): combo window −1 s (<c>comboWindowMs</c>, still clamped to [1.5 s, 8 s]) and the
/// final mult ×2 (<c>finalMult</c>), applied after every item and consumable (§6.2) as the last ledger row.
/// </summary>
internal sealed class BloodMoon : IFieldEvent
{
    public BloodMoon(EventDef def)
    {
        Def = def;
    }

    public EventDef Def { get; }
    public double ComboWindowModifierMs => Def.ComboWindowMs;
    public double FinalMult => Def.FinalMult;
}
