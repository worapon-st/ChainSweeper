using System;
using ChainSweep.Core.Content;
using ChainSweep.Core.Items;
using Xunit;

namespace ChainSweep.Core.Tests.Items;

/// <summary>ARCHITECTURE §15: JSON compile errors fail at load; good JSON compiles to the closed op set.</summary>
public sealed class ItemLoadTests
{
    private static string Item(string triggers) =>
        "{ \"items\": [ { \"id\": \"x\", \"name\": \"X\", \"rarity\": \"Common\", \"price\": 1, \"triggers\": [ " + triggers + " ] } ] }";

    private static string Op(string op) => Item("{ \"on\": \"OnAction\", \"ops\": [ " + op + " ] }");

    [Theory]
    [InlineData("{ \"op\": \"PowMult\", \"value\": 2 }")]                                          // unknown op
    [InlineData("{ \"op\": \"AddChips\" }")]                                                       // no value
    [InlineData("{ \"op\": \"AddChips\", \"value\": \"ten\" }")]                                   // value type
    [InlineData("{ \"op\": \"AddChips\", \"value\": { \"per\": \"mines\", \"amount\": 1 } }")]     // unknown per
    [InlineData("{ \"op\": \"AddChips\", \"value\": { \"per\": \"combo\" } }")]                    // no amount
    [InlineData("{ \"op\": \"AddChips\", \"value\": { \"per\": \"combo\", \"every\": 0, \"amount\": 1 } }")]
    [InlineData("{ \"op\": \"AddChips\", \"value\": { \"per\": \"combo\", \"numberAtLeast\": 3, \"amount\": 1 } }")] // filter on non-tiles
    [InlineData("{ \"op\": \"MulMult\", \"value\": { \"per\": \"combo\", \"amount\": 1 } }")]      // MulMult must be constant
    [InlineData("{ \"op\": \"AddChips\", \"value\": 1, \"if\": { \"event\": \"\" } }")]              // event needs an id
    [InlineData("{ \"op\": \"AddChips\", \"value\": 1, \"if\": { \"action\": \"Teleport\" } }")]
    [InlineData("{ \"op\": \"AddChips\", \"value\": 1, \"if\": { \"boardShape\": \"circle\" } }")]
    [InlineData("{ \"op\": \"AddChips\", \"value\": 1, \"unless\": {} }")]                         // unknown key
    public void BadOps_FailAtLoad(string op) => Assert.Throws<FormatException>(() => ContentDb.ParseItems(Op(op)));

    [Theory]
    [InlineData("{ \"on\": \"OnSneeze\", \"ops\": [] }")]                                          // unknown trigger
    [InlineData("{ \"on\": \"OnFlag\", \"ops\": [ { \"op\": \"AddChips\", \"value\": 1 } ] }")]    // ops only on OnAction so far
    [InlineData("{ \"on\": \"Passive\", \"stats\": { \"luck\": 1 } }")]                            // unknown stat
    [InlineData("{ \"on\": \"Passive\", \"ops\": [] }")]                                           // passive needs stats
    [InlineData("{ \"on\": \"OnAction\", \"stats\": { \"interestCap\": 1 } }")]                    // OnAction needs ops
    [InlineData("{ \"on\": \"OnMineHit\", \"behaviour\": \"lucky_charm\" }")]                      // unknown behaviour
    [InlineData("{ \"on\": \"OnComboBreak\", \"behaviour\": \"second_wind\" }")]                   // behaviour doesn't handle it
    [InlineData("{ \"on\": \"OnComboBreak\", \"behaviour\": \"dowsing_rod\" }")]                   // missing params
    [InlineData("{ \"on\": \"OnComboBreak\", \"behaviour\": \"dowsing_rod\", \"params\": { \"glowMs\": 1, \"x\": 2 } }")]
    [InlineData("{ \"on\": \"OnAction\", \"ops\": [], \"params\": {} }")]                          // params without behaviour
    public void BadTriggers_FailAtLoad(string trigger) => Assert.Throws<FormatException>(() => ContentDb.ParseItems(Item(trigger)));

    [Fact]
    public void BadRarityOrDuplicate_FailAtLoad()
    {
        Assert.Throws<FormatException>(() => ContentDb.ParseItems(Item("").Replace("Common", "Mythic")));
        string one = "{ \"id\": \"x\", \"name\": \"X\", \"rarity\": \"Common\", \"price\": 1, \"triggers\": [] }";
        Assert.Throws<FormatException>(() => ContentDb.ParseItems("{ \"items\": [ " + one + ", " + one + " ] }"));
    }

    [Fact]
    public void BadConsumables_FailAtLoad()
    {
        string items = "{ \"items\": [] }";
        Assert.Throws<FormatException>(() => ContentDb.Parse(items, "{ \"consumables\": [ { \"id\": \"a\", \"name\": \"A\", \"price\": 1, \"effect\": \"Teleport\" } ] }"));
        Assert.Throws<FormatException>(() => ContentDb.Parse(items, "{ \"consumables\": [ { \"id\": \"a\", \"name\": \"A\", \"price\": 1, \"effect\": \"Scan\", \"radius\": 2 } ] }"));
        Assert.Throws<FormatException>(() => ContentDb.Parse(items, "{ \"consumables\": [ { \"id\": \"a\", \"name\": \"A\", \"price\": 1, \"effect\": \"Freeze\" } ] }"));
        Assert.Throws<FormatException>(() => ContentDb.Parse(items, "{ \"consumables\": [ { \"id\": \"a\", \"name\": \"A\", \"price\": 1, \"effect\": \"Freeze\", \"durationMs\": 5, \"mult\": 2 } ] }"));
    }

    [Fact]
    public void GoodJson_CompilesEveryExpression()
    {
        var db = ContentDb.ParseItems(Item(
            "{ \"on\": \"OnAction\", \"ops\": [ " +
            "{ \"op\": \"AddChips\", \"value\": { \"per\": \"directTiles\", \"numberEquals\": 7, \"amount\": 7 }, \"if\": { \"boardShape\": \"rect\", \"action\": \"Chord\", \"directOnEdge\": true, \"directHasPair\": true, \"comboAtLeast\": 3 } }, " +
            "{ \"op\": \"AddMult\", \"value\": { \"per\": \"correctFlags\", \"every\": 2, \"amount\": 1 } } ] }, " +
            "{ \"on\": \"Passive\", \"stats\": { \"comboWindowMs\": 500, \"interestCap\": 2, \"extraHeartsPerMineHit\": 1 } }, " +
            "{ \"on\": \"OnComboBreak\", \"behaviour\": \"dowsing_rod\", \"params\": { \"glowMs\": 100 } }"));
        var x = db.Item("x");
        Assert.Equal(2, x.OnActionOps.Length);
        var a = x.OnActionOps[0];
        Assert.Equal(OpValueKind.PerDirectTile, a.ValueKind);
        Assert.Equal((7, 7), (a.MinNumber, a.MaxNumber));
        Assert.Equal(OpConditions.BoardShapeRect | OpConditions.ActionIs | OpConditions.DirectOnEdge | OpConditions.DirectHasPair | OpConditions.ComboAtLeast, a.Conditions);
        Assert.Equal(2, x.OnActionOps[1].Every);
        Assert.Equal(new PassiveStats(500, 2, 1), x.Passive);
        Assert.True(x.Has(Trigger.OnComboBreak) && x.Has(Trigger.Passive) && x.Has(Trigger.OnAction));
    }

    [Fact]
    public void ShippedContent_LoadsInFileOrder()
    {
        var list = TestUtil.Content.ItemList;
        Assert.Equal("shovel", list[0].Id);
        Assert.Equal(70, list.Count); // M8: + Chain Reactor; Items+: + 50
        Assert.Equal("scan", TestUtil.Content.ConsumableList[0].Id);
    }
}
