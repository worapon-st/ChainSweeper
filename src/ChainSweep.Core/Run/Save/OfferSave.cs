namespace ChainSweep.Core.Run.Save;

/// <summary>One shop card: content id (null = empty card) and whether it was bought. The price comes from the content.</summary>
public sealed class OfferSave
{
    public string? Id { get; set; }
    public bool Sold { get; set; }
}
