using System;
using System.Collections.Generic;
using ChainSweep.Core.Common;
using ChainSweep.Core.Content;
using ChainSweep.Core.Run;

namespace ChainSweep.Core.Meta;

/// <summary>
/// Meta progression rules (GAMELOGIC §11.2, §12, §14): kit and stake unlocks, the collection, run history and the
/// Gentle seed offer. Reads a <see cref="BoardSession"/> and updates a <see cref="Profile"/>; the host calls it at
/// board start, after shop actions, after a cash out and at run end — never per action. Pure: no clock, no file IO
/// (the caller passes the date and stores the profile).
/// </summary>
public sealed class ProfileRules
{
    private readonly Tuning _tuning;
    private readonly ContentDb _content;

    public ProfileRules(Tuning tuning, ContentDb content)
    {
        _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        _content = content ?? throw new ArgumentNullException(nameof(content));
    }

    // ---- Unlocks --------------------------------------------------------------------------------------

    public bool IsKitUnlocked(Profile p, string kitId) =>
        _content.TryGetKit(kitId, out var kit) && (kit.Unlock.Kind == UnlockKind.Always || p.UnlockedKits.Contains(kitId));

    /// <summary>
    /// Highest stake level won: with that kit (⚑ meta.stakeUnlocksPerKit) or with any kit. −1 = none.
    /// </summary>
    public int HighestStakeWon(Profile p, string kitId)
    {
        if (_tuning.Meta.StakeUnlocksPerKit) return p.StakeWins.TryGetValue(kitId, out int w) ? w : -1;
        int best = -1;
        foreach (var kv in p.StakeWins) best = Math.Max(best, kv.Value);
        return best;
    }

    /// <summary>GAMELOGIC §11.2: a stake is unlocked by winning on the previous one (White always is).</summary>
    public bool IsStakeUnlocked(Profile p, string kitId, int level) =>
        level <= 0 || (level < _content.StakeList.Count && HighestStakeWon(p, kitId) >= level - 1);

    /// <summary>Locked stake hint ("Win on Red").</summary>
    public string StakeUnlockText(int level) =>
        level <= 0 || level > _content.StakeList.Count ? "" : "Win on " + _content.StakeList[level - 1].Name;

    /// <summary>Unlocks every kit whose condition the profile now meets. Also the dev hook after editing stats.</summary>
    public ProfileUpdate RefreshUnlocks(Profile p)
    {
        var u = new ProfileUpdate();
        RefreshUnlocks(p, u);
        return u;
    }

    private void RefreshUnlocks(Profile p, ProfileUpdate u)
    {
        foreach (var kit in _content.KitList)
        {
            if (kit.Unlock.Kind == UnlockKind.Always || p.UnlockedKits.Contains(kit.Id) || !Meets(p, kit.Unlock)) continue;
            p.UnlockedKits.Add(kit.Id);
            u.UnlockedKits.Add(kit.Id);
        }
    }

    private static bool Meets(Profile p, UnlockCondition c) => c.Kind switch
    {
        UnlockKind.Always => true,
        UnlockKind.ReachAnte => p.Stats.BestAnte >= c.Value,
        UnlockKind.ReachCombo => p.Stats.BestCombo >= c.Value,
        UnlockKind.BeatBoss => c.Id is not null && p.BossesBeaten.Contains(c.Id),
        UnlockKind.WinRun => p.Stats.Wins > 0 || p.StakeWins.Count > 0,
        _ => false,
    };

    /// <summary>
    /// A run counts toward unlocks unless its seed was typed in (⚑ meta.seededRunsCountForUnlocks) or it is a Gentle
    /// run (⚑ meta.gentleRunsCountForUnlocks).
    /// </summary>
    public bool CountsForUnlocks(BoardSession s) =>
        (!s.Run.Seeded || _tuning.Meta.SeededRunsCountForUnlocks) && (!s.Run.Gentle || _tuning.Meta.GentleRunsCountForUnlocks);

    // ---- During a run ---------------------------------------------------------------------------------

    /// <summary>
    /// Records what the run shows now: the kit, held items and consumables, shop offers, the board's event, the Boss
    /// Field's boss (collection), and the ante and combo bests (unlocks). Idempotent; call after a board starts, after
    /// shop actions and on load.
    /// </summary>
    public ProfileUpdate Observe(Profile p, BoardSession s)
    {
        var u = new ProfileUpdate();
        Observe(p, s, u);
        RefreshUnlocks(p, u);
        return u;
    }

    private void Observe(Profile p, BoardSession s, ProfileUpdate u)
    {
        if (!s.Run.IsActive) return;
        var c = p.Collection;
        Add(c.Kits, DiscoveryKind.Kit, s.Run.Kit.Id, u);
        var slots = s.Slots;
        for (int i = 0; i < slots.Capacity; i++)
            if (slots[i] is { } item) Add(c.Items, DiscoveryKind.Item, item.Id, u);
        var cons = s.Consumables;
        for (int i = 0; i < cons.Capacity; i++)
            if (cons[i] is { } cd) Add(c.Consumables, DiscoveryKind.Consumable, cd.Id, u);
        if (s.Shop.IsOpen)
        {
            foreach (var o in s.Shop.ItemOffers)
                if (o.Item is { } it) Add(c.Items, DiscoveryKind.Item, it.Id, u);
            foreach (var o in s.Shop.ConsumableOffers)
                if (o.Consumable is { } co) Add(c.Consumables, DiscoveryKind.Consumable, co.Id, u);
        }
        if (s.HasBoard && s.IsBoardActive)
        {
            if (s.ActiveEvent is { } ev) Add(c.Events, DiscoveryKind.Event, ev.Id, u);
            if (s.Boss is { } boss) Add(c.Bosses, DiscoveryKind.Boss, boss.Id, u);
        }
        if (!CountsForUnlocks(s)) return;
        if (s.Run.Ante > p.Stats.BestAnte) p.Stats.BestAnte = s.Run.Ante;
        if (s.Run.BestCombo > p.Stats.BestCombo) p.Stats.BestCombo = s.Run.BestCombo;
    }

    private static void Add(List<string> list, DiscoveryKind kind, string id, ProfileUpdate u)
    {
        if (list.Contains(id)) return;
        list.Add(id);
        u.Discovered.Add(new Discovery(kind, id));
    }

    /// <summary>
    /// Call right after <see cref="BoardSession.CashOut"/>: a beaten Boss Field counts for kit unlocks, and the cash
    /// out that wins the run (GAMELOGIC §5) records the stake win at once (§11.2), even if the player goes on into Endless.
    /// </summary>
    public ProfileUpdate RecordBoardWon(Profile p, BoardSession s)
    {
        var u = new ProfileUpdate();
        Observe(p, s, u);
        if (s.Run.IsActive && CountsForUnlocks(s))
        {
            if (s.BoardKind == BoardKind.Boss && s.Run.Boss is { } boss && !p.BossesBeaten.Contains(boss.Id))
                p.BossesBeaten.Add(boss.Id);
            if (s.Run.HasWon) RecordStakeWin(p, s, u);
        }
        RefreshUnlocks(p, u);
        return u;
    }

    private void RecordStakeWin(Profile p, BoardSession s, ProfileUpdate u)
    {
        string kit = s.Run.Kit.Id;
        int level = s.Run.Stake.Level;
        int before = HighestStakeWon(p, kit);
        int own = p.StakeWins.TryGetValue(kit, out int w) ? w : -1;
        if (level > own) p.StakeWins[kit] = level;
        int after = HighestStakeWon(p, kit);
        for (int next = before + 2; next <= after + 1 && next < _content.StakeList.Count; next++)
            u.UnlockedStakes.Add(new StakeUnlock(_tuning.Meta.StakeUnlocksPerKit ? kit : null, _content.StakeList[next].Id));
    }

    // ---- Run end --------------------------------------------------------------------------------------

    /// <summary>
    /// Once per run, when it ends: lost (Run.IsOver), stopped after the win, or <paramref name="abandoned"/> (a new run
    /// replaces it). Adds the history entry (most recent first, capped), updates stats, stake wins and unlocks, and the
    /// Gentle streak (GAMELOGIC §11.2: 3 losses in a row in Ante 1–2 → offer). <paramref name="date"/> comes from the
    /// caller; Core never reads the clock.
    /// </summary>
    public ProfileUpdate RecordRunEnd(Profile p, BoardSession s, bool abandoned, string date)
    {
        if (!s.Run.IsActive) throw new InvalidOperationException("RecordRunEnd needs a run.");
        var u = new ProfileUpdate();
        Observe(p, s, u);
        var run = s.Run;
        RunResult result = run.HasWon ? RunResult.Win : abandoned ? RunResult.Abandoned : RunResult.Loss;
        RunEndCause cause = abandoned ? (run.HasWon ? RunEndCause.Retired : RunEndCause.Abandoned)
            : run.IsOver ? (s.EndReason == BoardEndReason.OutOfHearts ? RunEndCause.OutOfHearts : RunEndCause.BelowTarget)
            : RunEndCause.Retired;

        var st = p.Stats;
        st.Runs++;
        if (result == RunResult.Win) st.Wins++;
        else if (result == RunResult.Loss) st.Losses++;
        else st.Abandons++;
        if (run.Gentle) st.GentleRuns++;
        if (s.TotalScore > BigScore.Parse(st.BestScore)) st.BestScore = s.TotalScore.ToString();
        if (run.HasWon && CountsForUnlocks(s)) RecordStakeWin(p, s, u);

        var m = _tuning.Meta;
        if (!run.Seeded || m.SeededRunsCountForUnlocks)
        {
            bool early = run.Ante <= m.GentleMaxAnte;
            if (result == RunResult.Loss || (result == RunResult.Abandoned && m.GentleAbandonCountsAsLoss))
                p.GentleStreak = early ? p.GentleStreak + 1 : 0;
            else if (result == RunResult.Win)
                p.GentleStreak = 0;
            // An abandoned run that doesn't count leaves the streak as it is.
        }

        var entry = new RunHistoryEntry
        {
            Date = date ?? "",
            Seed = s.RunSeed,
            Seeded = run.Seeded,
            Kit = run.Kit.Id,
            Stake = run.Stake.Id,
            Gentle = run.Gentle,
            Result = result,
            Cause = cause,
            Ante = run.Ante,
            BoardInAnte = run.BoardInAnte,
            BoardsWon = run.BoardsWon,
            Score = s.TotalScore.ToString(),
            BestAction = run.BestAction.ToString(),
            BestActionChips = run.BestActionChips,
            BestActionMult = run.BestActionMult,
            MaxCombo = run.BestCombo,
        };
        p.History.Insert(0, entry);
        if (p.History.Count > m.HistoryMax) p.History.RemoveRange(m.HistoryMax, p.History.Count - m.HistoryMax);
        u.Entry = entry;
        RefreshUnlocks(p, u);
        u.GentleOffered = IsGentleOffered(p);
        return u;
    }

    // ---- Gentle seed (GAMELOGIC §11.2) ----------------------------------------------------------------

    /// <summary>After 3 losses in a row in Ante 1–2, the next run may be Gentle (offered, never forced).</summary>
    public bool IsGentleOffered(Profile p) => p.GentleStreak >= _tuning.Meta.GentleLossStreak;

    /// <summary>
    /// The player answered the offer at run start: either way the streak starts over (the offer is for one run).
    /// Returns whether the new run is Gentle (pass it in <see cref="RunSetup.Gentle"/>).
    /// </summary>
    public bool AnswerGentleOffer(Profile p, bool accepted)
    {
        if (!IsGentleOffered(p)) return false;
        p.GentleStreak = 0;
        return accepted;
    }
}
