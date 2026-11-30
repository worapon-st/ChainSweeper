using System;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Content;
using ChainSweep.Core.Grid;

namespace ChainSweep.Core.Run;

/// <summary>
/// Run structure rules (GAMELOGIC §5, §11.1, §10.5): which board comes next, its target, size, density and boss.
/// Pure functions of tuning, content and the run seed; not hot paths.
/// </summary>
public static class AnteRules
{
    /// <summary>Boards per ante: Small, Big, Boss (GAMELOGIC §2).</summary>
    public const int BoardsPerAnte = 3;

    public static BoardKind KindAt(int boardInAnte) => boardInAnte switch
    {
        0 => BoardKind.Small,
        1 => BoardKind.Big,
        _ => BoardKind.Boss,
    };

    /// <summary>
    /// GAMELOGIC §5.1: base × growth^(ante − 1) for antes up to growthUntilAnte, then × endlessGrowth per ante,
    /// rounded to the nearest point (Ante 8 Small: 26,843.5 → 26,844).
    /// </summary>
    /// <param name="targetMult">The run's stake multiplier (GAMELOGIC §11.2 Green ×1.2, Gold ×1.5), applied before rounding.</param>
    public static double Target(Tuning tuning, int ante, BoardKind kind, double targetMult = 1)
    {
        var t = tuning.Targets;
        double b = kind switch { BoardKind.Big => t.BaseBig, BoardKind.Boss => t.BaseBoss, _ => t.BaseSmall };
        int a = Math.Max(1, ante);
        int main = Math.Min(a, t.GrowthUntilAnte);
        int endless = a - main;
        double v = b * Math.Pow(t.Growth, main - 1) * Math.Pow(t.EndlessGrowth, endless) * targetMult;
        return Math.Round(v, MidpointRounding.AwayFromZero);
    }

    /// <summary>GAMELOGIC §5.1 display: rounded to N significant figures (26,844 → 26,800).</summary>
    public static double DisplayTarget(double target, int significantFigures)
    {
        if (target <= 0 || double.IsInfinity(target)) return target;
        int digits = (int)Math.Floor(Math.Log10(target)) + 1;
        int drop = digits - significantFigures;
        if (drop <= 0) return target;
        double scale = Math.Pow(10, drop);
        return Math.Round(target / scale, MidpointRounding.AwayFromZero) * scale;
    }

    /// <summary>GAMELOGIC §11.1: rect side = ante-1 size + per-ante growth + kind bonus (Big +1, Boss +2), capped.</summary>
    public static int RectSize(Tuning tuning, int ante, BoardKind kind)
    {
        var r = tuning.Run;
        int bonus = kind switch { BoardKind.Big => r.SizeBonusBig, BoardKind.Boss => r.SizeBonusBoss, _ => 0 };
        long size = r.RectSizeAnte1 + (long)r.RectSizePerAnte * (Math.Max(1, ante) - 1) + bonus;
        return (int)Math.Min(size, r.RectSizeMax);
    }

    /// <summary>GAMELOGIC §11.1: density(ante) = 0.12 + 0.08 × (1 − e^(−(ante−1)/4)), capped at 20%.</summary>
    public static double Density(Tuning tuning, int ante)
    {
        var r = tuning.Run;
        double d = r.DensityBase + r.DensityRange * (1 - Math.Exp(-(Math.Max(1, ante) - 1) / r.DensityAnteScale));
        return Math.Min(d, r.DensityMax);
    }

    /// <summary>
    /// Boss twists may add density (The Hive); the cap still applies. Hex boards then add run.hexDensityBonus (+3%,
    /// GAMELOGIC §4.1), capped at run.hexDensityMax: Ante 8 is 18% rect, 21% hex; The Hive is capped at 23%.
    /// </summary>
    public static double BoardDensity(Tuning tuning, int ante, BossDef? boss, GridShape shape = GridShape.Rect)
    {
        var r = tuning.Run;
        double d = Math.Min(Density(tuning, ante) + (boss?.DensityBonus ?? 0), r.DensityMax);
        return shape == GridShape.Hex ? Math.Min(d + r.HexDensityBonus, r.HexDensityMax) : d;
    }

    /// <summary>
    /// GAMELOGIC §11.1 hex radius: Ante 4 → 6, Ante 8 → 8 (radius 5 + ½ per ante, rounded down), Big +1, Boss +2,
    /// capped at 8.
    /// </summary>
    public static int HexRadius(Tuning tuning, int ante, BoardKind kind)
    {
        var r = tuning.Run;
        int bonus = kind switch { BoardKind.Big => r.SizeBonusBig, BoardKind.Boss => r.SizeBonusBoss, _ => 0 };
        long radius = r.HexRadiusAnte1 + (long)Math.Floor((Math.Max(1, ante) - 1) * r.HexRadiusPerAnte) + bonus;
        return (int)Math.Min(radius, r.HexRadiusMax);
    }

    /// <summary>The board's size parameter: rect side or hex radius.</summary>
    public static int BoardSize(Tuning tuning, int ante, BoardKind kind, GridShape shape) =>
        shape == GridShape.Hex ? HexRadius(tuning, ante, kind) : RectSize(tuning, ante, kind);

    /// <summary>
    /// GAMELOGIC §11.1 / §10.5: a Boss Field is hex when its boss is (The Hive). A Small or Big Field from
    /// run.hexFromAnte (2) is hex with run.hexChance (30%), rolled on Hash64(runSeed, "shape", ante, boardIndex).
    /// </summary>
    public static GridShape BoardShape(Tuning tuning, ulong runSeed, int ante, int boardInAnte, BossDef? boss)
    {
        if (KindAt(boardInAnte) == BoardKind.Boss) return boss is { IsHex: true } ? GridShape.Hex : GridShape.Rect;
        var r = tuning.Run;
        if (ante < r.HexFromAnte || r.HexChance <= 0) return GridShape.Rect;
        double roll = RngStreams.Create(runSeed, RngStreams.Shape, ante, boardInAnte).NextDouble();
        return roll < r.HexChance ? GridShape.Hex : GridShape.Rect;
    }

    public static bool IsEligible(Tuning tuning, BossDef boss, int ante = int.MaxValue) =>
        (boss.EventId is null || tuning.Bosses.EventBossesEnabled) &&
        (!boss.IsHex || (tuning.Bosses.HexBossesEnabled &&
                         (!tuning.Bosses.HexBossesFromHexAnte || ante >= tuning.Run.HexFromAnte)));

    /// <summary>
    /// The ante's Boss Field: uniform over eligible bosses from Hash64(runSeed, "bosses", ante), so the boss is known
    /// in advance and never depends on shop rolls. Null when no boss is eligible (the board then plays plain).
    /// </summary>
    public static BossDef? PickBoss(Tuning tuning, ContentDb content, ulong runSeed, int ante)
    {
        var list = content.BossList;
        int n = 0;
        for (int i = 0; i < list.Count; i++) if (IsEligible(tuning, list[i], ante)) n++;
        if (n == 0) return null;
        int pick = RngStreams.Create(runSeed, RngStreams.Bosses, ante).NextInt(n);
        for (int i = 0; i < list.Count; i++)
        {
            if (!IsEligible(tuning, list[i], ante)) continue;
            if (pick-- == 0) return list[i];
        }
        return null;
    }
}
