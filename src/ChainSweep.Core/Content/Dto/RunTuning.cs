namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §5 run structure and §11.1 board size / density per ante.</summary>
public sealed class RunTuning
{
    /// <summary>The main run ends with a win after this ante's Boss Field (GAMELOGIC §5: 8).</summary>
    public required int WinAnte { get; init; }
    /// <summary>GAMELOGIC §5: after the win the player may continue into Endless (Ante 9+).</summary>
    public required bool EndlessAfterWin { get; init; }
    /// <summary>Rect side at Ante 1 (9), +rectSizePerAnte per ante, capped at rectSizeMax (16).</summary>
    public required int RectSizeAnte1 { get; init; }
    public required int RectSizePerAnte { get; init; }
    public required int RectSizeMax { get; init; }
    /// <summary>GAMELOGIC §11.1: Small = base size, Big = +1, Boss = +2 (all capped).</summary>
    public required int SizeBonusBig { get; init; }
    public required int SizeBonusBoss { get; init; }
    /// <summary>density(ante) = base + range × (1 − e^(−(ante−1)/anteScale)), capped at densityMax.</summary>
    public required double DensityBase { get; init; }
    public required double DensityRange { get; init; }
    public required double DensityAnteScale { get; init; }
    public required double DensityMax { get; init; }

    // ---- Hex boards (GAMELOGIC §4.1, §11.1, M6) ----
    /// <summary>Small and Big Fields can be hex from this ante (2).</summary>
    public required int HexFromAnte { get; init; }
    /// <summary>Chance that a Small or Big Field from <see cref="HexFromAnte"/> is hex (0.30), rolled on the board's <c>shape</c> stream.</summary>
    public required double HexChance { get; init; }
    /// <summary>Hex radius = hexRadiusAnte1 + floor((ante − 1) × hexRadiusPerAnte) + kind bonus (sizeBonusBig / sizeBonusBoss), capped.</summary>
    public required int HexRadiusAnte1 { get; init; }
    public required double HexRadiusPerAnte { get; init; }
    public required int HexRadiusMax { get; init; }
    /// <summary>Hex boards get this much more density than a rect board of the same ante (+3%), capped at hexDensityMax.</summary>
    public required double HexDensityBonus { get; init; }
    public required double HexDensityMax { get; init; }
}
