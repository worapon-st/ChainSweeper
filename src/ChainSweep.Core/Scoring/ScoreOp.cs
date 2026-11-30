namespace ChainSweep.Core.Scoring;

/// <summary>One applied scoring step; <see cref="Source"/> is a constant id ("combo", "chord_bonus", an item id…).</summary>
public readonly record struct ScoreOp(OpKind Kind, double Value, string Source);