namespace ChainSweep.Core.Meta;

/// <summary>Which collection list a discovery belongs to.</summary>
public enum DiscoveryKind : byte
{
    Item,
    Consumable,
    Event,
    Boss,
    Kit,
}
