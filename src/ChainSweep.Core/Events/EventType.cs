namespace ChainSweep.Core.Events;

/// <summary>GAMELOGIC §10.2 "Type" column. Only debuffs get the slow start after a replacement (§10.1.3).</summary>
public enum EventType : byte
{
    Debuff,
    Buff,
    Mixed,
}
