namespace ChainSweep.Core.Content.Dto;

/// <summary>
/// GAMELOGIC §5.1: target = base × growth^(ante − 1) up to growthUntilAnte, then × endlessGrowth per ante,
/// rounded to the nearest whole point.
/// </summary>
public sealed class TargetsTuning
{
    public required double BaseSmall { get; init; }
    public required double BaseBig { get; init; }
    public required double BaseBoss { get; init; }
    public required double Growth { get; init; }
    /// <summary>Last ante that uses <see cref="Growth"/> (8); later antes multiply by <see cref="EndlessGrowth"/>.</summary>
    public required int GrowthUntilAnte { get; init; }
    public required double EndlessGrowth { get; init; }
}
