using System.Collections.Generic;

namespace ChainSweep.Core.Meta;

/// <summary>
/// GAMELOGIC §14 collection: ids seen, in discovery order. Items and consumables count once offered in a shop or held;
/// events once a board started with them; bosses once their Boss Field started; kits once played.
/// </summary>
public sealed class CollectionData
{
    public List<string> Items { get; set; } = new();
    public List<string> Consumables { get; set; } = new();
    public List<string> Events { get; set; } = new();
    public List<string> Bosses { get; set; } = new();
    public List<string> Kits { get; set; } = new();
}
