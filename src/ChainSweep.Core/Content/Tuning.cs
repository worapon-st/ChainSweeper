using System;
using System.IO;
using System.Text.Json;
using ChainSweep.Core.Content.Dto;

namespace ChainSweep.Core.Content;

/// <summary>
/// Every rule value (CLAUDE.md hard rule 2). Source file: <c>data/tuning.json</c>, which is also embedded in
/// the Core assembly, so <see cref="LoadDefault"/> works in any host without file paths.
/// Unknown or missing keys fail at load.
/// </summary>
public sealed class Tuning
{
    internal const string EmbeddedName = "ChainSweep.Core.data.tuning.json";

    public required GenerationTuning Generation { get; init; }
    public required SolverTuning Solver { get; init; }
    public required ScoringTuning Scoring { get; init; }
    public required ComboTuning Combo { get; init; }
    public required HeartsTuning Hearts { get; init; }
    public required BoardTuning Board { get; init; }
    public required ChordTuning Chord { get; init; }
    public required ItemsTuning Items { get; init; }
    public required ConsumablesTuning Consumables { get; init; }
    public required EconomyTuning Economy { get; init; }
    public required ShopTuning Shop { get; init; }
    public required DisplayTuning Display { get; init; }
    public required RunTuning Run { get; init; }
    public required TargetsTuning Targets { get; init; }
    public required EventsTuning Events { get; init; }
    public required BossesTuning Bosses { get; init; }
    public required MetaTuning Meta { get; init; }
    public required EndlessTuning Endless { get; init; }
    public required LeaderboardTuning Leaderboard { get; init; }
    public required SurveyMapsTuning SurveyMaps { get; init; }

    /// <summary>The copy of data/tuning.json embedded at build time.</summary>
    public static Tuning LoadDefault() => Parse(EmbeddedData.ReadText(EmbeddedName));

    /// <summary>Loads a tuning file from disk (dev hot-reload, tests, tools).</summary>
    public static Tuning Load(string path) => Parse(File.ReadAllText(path));

    public static Tuning Parse(string json)
    {
        Tuning? t;
        try
        {
            t = JsonSerializer.Deserialize(json, CoreJsonContext.Default.Tuning);
        }
        catch (JsonException e)
        {
            throw new FormatException("Invalid tuning.json: " + e.Message, e);
        }
        if (t is null) throw new FormatException("Invalid tuning.json: empty document.");
        t.Validate();
        return t;
    }

    private void Validate()
    {
        var tiers = Combo.Tiers;
        if (tiers.Length == 0 || tiers[0].MinCombo != 0)
            throw new FormatException("tuning.combo.tiers must start with minCombo 0.");
        for (int i = 1; i < tiers.Length; i++)
        {
            if (tiers[i].MinCombo <= tiers[i - 1].MinCombo)
                throw new FormatException("tuning.combo.tiers must be strictly ascending by minCombo.");
        }
        if (Combo.WindowMinMs > Combo.WindowMaxMs)
            throw new FormatException("tuning.combo.windowMinMs must be <= windowMaxMs.");
        if (Generation.MaxAttempts < 1) throw new FormatException("tuning.generation.maxAttempts must be >= 1.");
        if (Generation.DensityStepOnFail <= 0) throw new FormatException("tuning.generation.densityStepOnFail must be > 0.");
        if (Items.SlotCount < 1) throw new FormatException("tuning.items.slotCount must be >= 1.");
        if (Items.SellPriceDivisor < 1 || Consumables.SellPriceDivisor < 1)
            throw new FormatException("tuning sellPriceDivisor must be >= 1.");
        if (Consumables.SlotCount < 1) throw new FormatException("tuning.consumables.slotCount must be >= 1.");
        if (Economy.InterestStep < 1 || Economy.MaxComboStep < 1 || Economy.OverflowStepOfTarget <= 0)
            throw new FormatException("tuning.economy steps must be > 0.");
        var w = Shop.RarityWeights;
        if (w.Common < 0 || w.Uncommon < 0 || w.Rare < 0 || w.Legendary < 0 || w.Common + w.Uncommon + w.Rare + w.Legendary <= 0)
            throw new FormatException("tuning.shop.rarityWeights must be >= 0 with a positive sum.");
        if (Hearts.StartingHearts < 1) throw new FormatException("tuning.hearts.startingHearts must be >= 1.");
        if (Hearts.MaxHearts != 0 && Hearts.MaxHearts < Hearts.StartingHearts)
            throw new FormatException("tuning.hearts.maxHearts must be 0 (no cap) or >= startingHearts.");
        if (Run.WinAnte < 1 || Run.RectSizeAnte1 < 4 || Run.RectSizeMax < Run.RectSizeAnte1 || Run.DensityAnteScale <= 0)
            throw new FormatException("tuning.run values out of range.");
        if (Run.DensityBase < 0 || Run.DensityMax >= 1 || Run.DensityBase > Run.DensityMax)
            throw new FormatException("tuning.run density must satisfy 0 <= densityBase <= densityMax < 1.");
        if (Run.HexFromAnte < 1 || Run.HexChance < 0 || Run.HexChance > 1 || Run.HexRadiusAnte1 < 1 ||
            Run.HexRadiusPerAnte < 0 || Run.HexRadiusMax < Run.HexRadiusAnte1)
            throw new FormatException("tuning.run hex values out of range.");
        if (Run.HexDensityBonus < 0 || Run.HexDensityMax >= 1 || Run.HexDensityMax < Run.DensityBase)
            throw new FormatException("tuning.run hex density must satisfy hexDensityBonus >= 0 and densityBase <= hexDensityMax < 1.");
        if (Targets.BaseSmall <= 0 || Targets.BaseBig <= 0 || Targets.BaseBoss <= 0 || Targets.Growth <= 0 ||
            Targets.EndlessGrowth <= 0 || Targets.GrowthUntilAnte < 1)
            throw new FormatException("tuning.targets values must be > 0.");
        if (Display.TargetSignificantFigures < 1) throw new FormatException("tuning.display.targetSignificantFigures must be >= 1.");
        if (Bosses.TagFreeRerolls < 0) throw new FormatException("tuning.bosses.tagFreeRerolls must be >= 0.");
        foreach (double c in Events.ChanceByAnte)
            if (c < 0 || c > 1) throw new FormatException("tuning.events.chanceByAnte values must be in [0, 1].");
        if (Events.ChanceMax < 0 || Events.ChanceMax > 1 || Events.ChanceFirstAfterTable < 0 || Events.ChanceStepAfterTable < 0)
            throw new FormatException("tuning.events chances must be in [0, 1].");
        if (Meta.MinStartingHearts < 1 || Meta.GentleLossStreak < 1 || Meta.GentleMaxAnte < 1 || Meta.HistoryMax < 1)
            throw new FormatException("tuning.meta: minStartingHearts, gentleLossStreak, gentleMaxAnte and historyMax must be >= 1.");
        if (Events.ReplacedFirstCooldownFactor <= 0) throw new FormatException("tuning.events.replacedFirstCooldownFactor must be > 0.");
        var e = Endless;
        if (e.ChunkSize < 8 || e.ChunkSize > 64) throw new FormatException("tuning.endless.chunkSize must be in [8, 64].");
        // The fixed frame is frontierBand + 1 rings deep on every side; an interior must be left to re-roll.
        if (e.FrontierBand < 1 || 2 * (e.FrontierBand + 1) > e.ChunkSize - 4)
            throw new FormatException("tuning.endless.frontierBand must be >= 1 and leave a 4-tile interior (2 x (band + 1) <= chunkSize - 4).");
        if (e.DensityBase < 0 || e.DensityPerChunk < 0 || e.DensityMax >= 1 || e.DensityBase > e.DensityMax)
            throw new FormatException("tuning.endless density must satisfy 0 <= densityBase <= densityMax < 1.");
        if (e.StartingHearts < 1 || e.GenerateRadius < 1 || e.MaxAttempts < 1 || e.CacheChunkSpacing < 1 || e.CacheOffers < 1 ||
            e.CompactDistance < e.GenerateRadius + 1 || e.MaxChunkDistance < 1 || e.PrefetchRadius < 0)
            throw new FormatException("tuning.endless values out of range.");
        if (e.EntrySidesRequired < 0 || e.EntrySidesRequired > 4) throw new FormatException("tuning.endless.entrySidesRequired must be in [0, 4].");
        // Commands store world tiles in 15 bits per axis (FieldGrid.Pack).
        if ((long)(e.MaxChunkDistance + 1) * e.ChunkSize >= 16384) throw new FormatException("tuning.endless.maxChunkDistance x chunkSize must stay below 16384 tiles.");
        if (SurveyMaps.Levels.Length < 1) throw new FormatException("tuning.surveyMaps.levels needs at least one level.");
        if (Leaderboard.MaxEntries < 1 || Leaderboard.MaxReplayCommands < 1 || Leaderboard.MaxReplayBytes < 1024)
            throw new FormatException("tuning.leaderboard values out of range.");
    }
}
