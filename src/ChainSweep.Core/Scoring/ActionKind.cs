namespace ChainSweep.Core.Scoring;

/// <summary>What kind of scoring action is being resolved.</summary>
public enum ActionKind : byte
{
    Dig,
    Chord,
    /// <summary>The Scan consumable's reveal (GAMELOGIC §8.4): scores as one action, no chord bonus.</summary>
    Scan,
    /// <summary>Re-digging a sand tile (GAMELOGIC §10.2 Sandstorm): a valid action that scores as a cascade tile (Sand Sifter: direct).</summary>
    SandRedig,
    /// <summary>The Dynamite tool's blast (GAMELOGIC §8.9): scores as one action, no chord bonus.</summary>
    Dynamite,
}
