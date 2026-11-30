namespace ChainSweep.Core.Meta;

/// <summary>How a run counts: it beat the Ante-8 boss (even if it then died in Endless), it was lost, or it was abandoned.</summary>
public enum RunResult : byte
{
    Win,
    Loss,
    Abandoned,
}
