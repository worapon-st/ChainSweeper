namespace ChainSweep.Core.Run;

/// <summary>A kit's unlock rule: <see cref="Value"/> is the ante or combo, <see cref="Id"/> the boss id.</summary>
public readonly record struct UnlockCondition(UnlockKind Kind, int Value = 0, string? Id = null)
{
    public static UnlockCondition Always => new(UnlockKind.Always);
}
