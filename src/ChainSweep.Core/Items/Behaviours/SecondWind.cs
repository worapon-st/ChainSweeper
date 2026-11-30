namespace ChainSweep.Core.Items.Behaviours;

/// <summary>
/// GAMELOGIC §8.3: the first mine dig of each board doesn't break the combo. The first mine dig uses it up even
/// when the combo was already 0 (nothing to keep).
/// </summary>
internal sealed class SecondWind : IItemBehaviour
{
    private const int Used = 1;

    public uint Handles => ItemDef.Bit(Trigger.OnBoardStart) | ItemDef.Bit(Trigger.OnMineHit);

    public void OnBoardStart(IItemHost host, int slot) => host.SlotState(slot) = 0;

    public bool KeepComboOnMineHit(IItemHost host, int slot)
    {
        ref int state = ref host.SlotState(slot);
        if (state == Used) return false;
        state = Used;
        return true;
    }
}
