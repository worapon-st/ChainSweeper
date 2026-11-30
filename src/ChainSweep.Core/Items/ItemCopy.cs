namespace ChainSweep.Core.Items;

/// <summary>GAMELOGIC §8.6 position items that repeat other items' scoring ops (flat slot order).</summary>
public enum ItemCopy : byte
{
    None,
    /// <summary>Mirror: runs the OnAction ops of the item in the next slot as its own.</summary>
    Right,
    /// <summary>Twin Engines: the items in the slots before and after it run their OnAction ops twice.</summary>
    Neighbours,
}
