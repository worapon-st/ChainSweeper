namespace ChainSweep.Core.Scoring;

/// <summary>Score op types (GAMELOGIC §6.2). Only AddMult vs MulMult order changes results.</summary>
public enum OpKind : byte
{
    AddChips,
    AddMult,
    MulMult,
}