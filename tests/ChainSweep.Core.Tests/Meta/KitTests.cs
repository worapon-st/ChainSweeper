using System;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Run;
using Xunit;
using static ChainSweep.Core.Tests.Meta.MetaTestUtil;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Meta;

/// <summary>GAMELOGIC §12: each kit's starting loadout and rule.</summary>
public sealed class KitTests
{
    [Fact]
    public void Content_HasTheSixKits_InOrder_ClassicFirst()
    {
        string[] ids = { "classic", "hex_kit", "speed_kit", "gambler_kit", "desert_kit", "lantern_kit" };
        Assert.Equal(ids.Length, Db.KitList.Count);
        for (int i = 0; i < ids.Length; i++) Assert.Equal(ids[i], Db.KitList[i].Id);
        Assert.Equal(UnlockKind.Always, Db.KitList[0].Unlock.Kind);
        foreach (var k in Db.KitList)
            Assert.True(k.Unlock.Kind == UnlockKind.Always || k.UnlockText.Length > 0, k.Id);
    }

    [Fact]
    public void Classic_ChangesNothing()
    {
        var s = Start("classic");
        Assert.Equal(Tuning.Hearts.StartingHearts, s.Hearts);
        Assert.Equal(Tuning.Items.SlotCount, s.Slots.Capacity);
        Assert.Equal(0, s.ComboWindowModifierMs);
        Assert.Equal(1000, s.Target);
        Assert.Equal(0, s.Slots.Count);
        Assert.True(s.Rules.NoGuess);
        Assert.Equal("classic", s.Run.Kit.Id);
        Assert.Equal("white", s.Run.Stake.Id);
    }

    [Fact]
    public void DefaultStartRun_IsClassicOnWhite()
    {
        var s = new BoardSession(Tuning, Db);
        s.StartRun(3);
        Assert.Equal("classic", s.Rules.Kit.Id);
        Assert.Equal("white", s.Rules.Stake.Id);
    }

    [Fact]
    public void HexKit_ElevenSlots_AndEveryBoardIsHex()
    {
        var s = Start("hex_kit");
        Assert.Equal(11, s.Slots.Capacity); // Items+: items.slotCount 10, + 1
        s.SetItem(10, "shovel");
        Assert.Equal("shovel", s.Slots[10]!.Id);
        for (int i = 0; i < 3; i++) // Ante 1 Small, Big, Boss: all hex (normally Ante 1 is rect only)
        {
            Assert.Equal(GridShape.Hex, s.BoardShape);
            Assert.Equal(AnteRules.HexRadius(Tuning, 1, s.BoardKind), s.BoardSize);
            WinTrivialBoard(s);
            s.CashOut();
            s.StartNextBoard();
        }
        Assert.Equal(GridShape.Hex, s.BoardShape);
    }

    [Fact]
    public void SpeedKit_WindowPlusOneSecond_TwoHearts()
    {
        var s = Start("speed_kit");
        Assert.Equal(2, s.Hearts);
        Assert.Equal(1000, s.ComboWindowModifierMs);
        Assert.Equal(Tuning.Combo.Tiers[0].WindowMs + 1000, s.ComboWindowMs);
        WinTrivialBoard(s);
        s.CashOut();
        s.StartNextBoard(); // every board, not only the first
        Assert.Equal(1000, s.ComboWindowModifierMs);
    }

    [Fact]
    public void GamblerKit_TurnsNoGuessOff()
    {
        // With no-guess on, some 16×16 20% boards need retries; with it off every board takes the first layout.
        int retriedClassic = 0;
        for (ulong seed = 0; seed < 20; seed++)
        {
            var g = Start("gambler_kit", seed: seed);
            g.Dig(g.Grid.CentreCell, 1);
            Assert.Equal(1, g.LastGeneration.Attempts);
            var c = new BoardSession(Tuning, Db);
            c.NewBoard(16, 16, 0.2, seed);
            c.Dig(8 * 16 + 8, 1);
            if (c.LastGeneration.Attempts > 1) retriedClassic++;
        }
        Assert.True(retriedClassic > 0, "classic generation retries some layouts (otherwise this test proves nothing)");
    }

    [Fact]
    public void GamblerKit_ForcedGuessDugSafely_NextActionGetsX2()
    {
        var s = Start("gambler_kit");
        // A placed layout with nothing open: every dig is a guess.
        var (w, h, mines) = Parse("...", ".*.", "...");
        s.NewBoardWithMines(w, h, mines);
        var first = ToList(s.Dig(0, 10));
        Assert.Contains(first, e => e.Kind == DomainEventKind.GuessRewarded);
        Assert.True(s.GuessRewardPending);
        Assert.DoesNotContain(s.LastLedger.Entries.ToArray(), r => r.Op.Source == "gambler_kit"); // this action: no bonus

        // (0,0) = 1 → the far corner is provably safe by the mine count: not a guess, but it gets the pending x2.
        var second = ToList(s.Dig(8, 20));
        Assert.DoesNotContain(second, e => e.Kind == DomainEventKind.GuessRewarded);
        Assert.False(s.GuessRewardPending);
        var rows = s.LastLedger.Entries;
        var last = rows[rows.Length - 1];
        Assert.Equal("gambler_kit", last.Op.Source);
        Assert.Equal(2, last.Op.Value);
    }

    [Fact]
    public void Classic_SameGuess_GetsNoReward()
    {
        var s = Start("classic");
        var (w, h, mines) = Parse("...", ".*.", "...");
        s.NewBoardWithMines(w, h, mines);
        Assert.DoesNotContain(ToList(s.Dig(0, 10)), e => e.Kind == DomainEventKind.GuessRewarded);
        Assert.False(s.GuessRewardPending);
    }

    [Theory]
    [InlineData("desert_kit", "sand_sifter", "sandstorm")]
    [InlineData("lantern_kit", "fog_lamp", "fog")]
    public void EventKits_StartWithTheirItem_AndForceTheirEventOnEveryBoard(string kit, string item, string ev)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var s = Start(kit, seed: seed);
            Assert.Equal(item, s.Slots[0]!.Id);
            Assert.Equal(1, s.Slots.Count);
            for (int board = 0; board < 6; board++)
            {
                var boss = s.Boss;
                if (boss?.Event is { } bossEvent) Assert.Equal(bossEvent.Id, s.ActiveEvent!.Id); // a boss keeps its event (⚑)
                else
                {
                    Assert.Equal(ev, s.ActiveEvent!.Id);
                    Assert.True(s.EventSlot.Replaced); // §10.1.3: a kit's event counts as replaced
                }
                WinTrivialBoard(s);
                s.CashOut();
                s.StartNextBoard();
            }
        }
    }

    [Fact]
    public void EventKit_ReplacedDebuff_WaitsOneAndAHalfCooldowns()
    {
        var s = Start("desert_kit");
        s.Dig(s.Grid.CentreCell, 0);
        double cooldown = Db.Event("sandstorm").CooldownMs, warn = Db.Event("sandstorm").WarningMs;
        Assert.Equal(cooldown * Tuning.Events.ReplacedFirstCooldownFactor - warn, s.EventNextDueMs, 6);
    }

    [Fact]
    public void ShopNeverOffersTheKitsStartingItem()
    {
        var s = Start("desert_kit");
        for (int visit = 0; visit < 6; visit++)
        {
            WinTrivialBoard(s);
            s.CashOut();
            foreach (var o in s.Shop.ItemOffers) Assert.NotEqual("sand_sifter", o.Id);
            s.StartNextBoard();
        }
    }

    [Fact]
    public void UnknownKitOrStake_Throws()
    {
        var s = new BoardSession(Tuning, Db);
        Assert.Throws<ArgumentException>(() => s.StartRun(1, new RunSetup("nope")));
        Assert.Throws<ArgumentException>(() => s.StartRun(1, new RunSetup("classic", "nope")));
    }

    [Fact]
    public void BadKitJson_FailsAtLoad()
    {
        string dir = System.IO.Path.Combine(AppContext.BaseDirectory, "data");
        string Read(string f) => System.IO.File.ReadAllText(System.IO.Path.Combine(dir, f));
        string kits = Read("kits.json"), stakes = Read("stakes.json");
        Core.Content.ContentDb Load(string k, string st) =>
            Core.Content.ContentDb.Parse(Read("items.json"), Read("consumables.json"), Read("bosses.json"), Read("events.json"), k, st);
        Assert.Equal(6, Load(kits, stakes).KitList.Count);
        Assert.Throws<FormatException>(() => Load(kits.Replace("\"sand_sifter\"]", "\"sand_shifter\"]"), stakes));
        Assert.Throws<FormatException>(() => Load(kits.Replace("\"forcedEvent\": \"fog\"", "\"forcedEvent\": \"mirage\""), stakes));
        Assert.Throws<FormatException>(() => Load(kits.Replace("\"the_hive\"", "\"the_hivee\""), stakes));
        Assert.Throws<FormatException>(() => Load(kits.Replace("\"itemSlots\"", "\"itemSlotz\""), stakes));
        Assert.Throws<FormatException>(() => Load(kits, stakes.Replace("\"reroll_weather\"", "\"reroll_weathr\"")));
        Assert.Throws<FormatException>(() => Load(kits, stakes.Replace("\"targetMult\": 1.2", "\"targetMult\": 0")));
    }
}
