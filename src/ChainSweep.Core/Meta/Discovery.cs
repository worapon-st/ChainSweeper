namespace ChainSweep.Core.Meta;

/// <summary>Something entered the collection for the first time ("NEW: Fog Lamp").</summary>
public readonly record struct Discovery(DiscoveryKind Kind, string Id);
