namespace ChainSweep.Core.Grid;

/// <summary>Typed wrapper for a dense cell index (ARCHITECTURE.md §4). Core APIs take plain ints for speed.</summary>
public readonly record struct CellId(int Index)
{
    public static implicit operator int(CellId id) => id.Index;
    public static implicit operator CellId(int index) => new(index);
}
