namespace ChainSweep.Core.Run;

/// <summary>Outcome of a shop or sell call. Anything but <see cref="Ok"/> changed nothing.</summary>
public enum ShopResult : byte
{
    Ok,
    ShopClosed,
    InvalidIndex,
    EmptyOffer,
    SoldOut,
    NotEnoughGold,
    NoFreeSlot,
    EmptySlot,
    CannotSell,
}
