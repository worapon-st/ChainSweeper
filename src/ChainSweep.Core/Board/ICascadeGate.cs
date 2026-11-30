namespace ChainSweep.Core.Board;

/// <summary>
/// Lets a flood fill pause at a 0 whose neighbours are not all loaded yet (Endless Field chunk borders, ARCHITECTURE
/// §11). Ordinary boards pass none.
/// </summary>
public interface ICascadeGate
{
    bool CanExpand(int cell);
}
