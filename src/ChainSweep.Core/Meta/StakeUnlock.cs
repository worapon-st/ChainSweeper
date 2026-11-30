namespace ChainSweep.Core.Meta;

/// <summary>A stake became available: for one kit, or for every kit when <see cref="KitId"/> is null (meta.stakeUnlocksPerKit false).</summary>
public readonly record struct StakeUnlock(string? KitId, string StakeId);
