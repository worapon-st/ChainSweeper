using ChainSweep.Core.Run;
using Xunit;
using static ChainSweep.Core.Tests.Meta.MetaTestUtil;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Meta;

/// <summary>GAMELOGIC §11.2: each stake's effect, and stakes stack downward.</summary>
public sealed class StakeTests
{
    [Fact]
    public void Content_HasTheEightStakes_InOrder()
    {
        string[] ids = { "white", "red", "green", "black", "blue", "purple", "orange", "gold" };
        Assert.Equal(ids.Length, Db.StakeList.Count);
        for (int i = 0; i < ids.Length; i++)
        {
            Assert.Equal(ids[i], Db.StakeList[i].Id);
            Assert.Equal(i, Db.StakeList[i].Level);
        }
    }

    [Fact]
    public void Red_MinusOneHeart()
    {
        Assert.Equal(Tuning.Hearts.StartingHearts - 1, Start("classic", "red").Hearts);
    }

    [Fact]
    public void Green_TargetsTimes1Point2_AndIncludesRed()
    {
        var s = Start("classic", "green");
        Assert.Equal(1200, s.Target);
        Assert.Equal(1200 * 1.5, s.TargetFor(1, BoardKind.Big));
        // The multiplier applies before rounding, so the result is within 1 of white × 1.2.
        Assert.InRange(s.TargetFor(8, BoardKind.Small), AnteRules.Target(Tuning, 8, BoardKind.Small) * 1.2 - 1,
            AnteRules.Target(Tuning, 8, BoardKind.Small) * 1.2 + 1);
        Assert.Equal(Tuning.Hearts.StartingHearts - 1, s.Hearts);
    }

    [Fact]
    public void Black_MirageCanBeRolledOnSmallAndBigFields()
    {
        int mirageBlack = 0, mirageWhite = 0;
        for (ulong seed = 0; seed < 60; seed++)
        {
            foreach (string stake in new[] { "white", "black" })
            {
                var s = Start("classic", stake, seed);
                for (int b = 0; b < 8; b++) // through Ante 3 Big
                {
                    if (s.BoardKind != BoardKind.Boss && s.ActiveEvent?.Id == "mirage")
                    {
                        if (stake == "black") mirageBlack++;
                        else mirageWhite++;
                    }
                    WinTrivialBoard(s);
                    s.CashOut();
                    s.StartNextBoard();
                }
            }
        }
        Assert.Equal(0, mirageWhite);
        Assert.True(mirageBlack > 0);
    }

    [Fact]
    public void Blue_WindowMinusHalfASecond_PlusTheLowerStakes()
    {
        var s = Start("classic", "blue");
        Assert.Equal(-500, s.ComboWindowModifierMs);
        Assert.Equal(1200, s.Target);
        Assert.Equal(Tuning.Hearts.StartingHearts - 1, s.Hearts);
        Assert.True(s.Rules.ExtraEventWeights.ContainsKey("mirage"));
    }

    [Fact]
    public void Purple_ShopPricesPlusOne()
    {
        var s = Start("classic", "purple");
        WinTrivialBoard(s);
        s.CashOut();
        foreach (var o in s.Shop.ItemOffers) if (o.Item is { } d) Assert.Equal(d.Price + 1, o.Price);
        foreach (var o in s.Shop.ConsumableOffers) if (o.Consumable is { } c) Assert.Equal(c.Price + 1, o.Price);
        Assert.Equal(Tuning.Shop.RerollBaseCost, s.Shop.RerollCost - s.Shop.FreeRerolls * 0); // ⚑ rerolls unchanged
        // Selling still pays half the list price.
        s.SetGold(100);
        int offer = -1;
        for (int i = 0; i < s.Shop.ItemOffers.Length; i++) if (!s.Shop.ItemOffers[i].IsEmpty) offer = i;
        var item = s.Shop.ItemOffers[offer].Item!;
        Assert.Equal(ShopResult.Ok, s.BuyItem(offer));
        Assert.Equal(100 - item.Price - 1, s.Gold);
        int slot = -1;
        for (int i = 0; i < s.Slots.Capacity; i++) if (s.Slots[i]?.Id == item.Id) slot = i;
        int listSell = item.SellPriceOverride >= 0 ? item.SellPriceOverride : Economy.SellPrice(item.Price, Tuning.Items.SellPriceDivisor);
        Assert.Equal(listSell, s.ItemSellPrice(slot));
    }

    [Fact]
    public void Orange_RerollWeatherCostsEight()
    {
        var orange = Start("classic", "orange").Rules;
        Assert.Equal(8, orange.PriceOf(Db.Consumable("reroll_weather"))); // ⚑ the override is the final price
        Assert.Equal(Db.Consumable("scan").Price + 1, orange.PriceOf(Db.Consumable("scan")));
        Assert.Equal(Db.Consumable("reroll_weather").Price + 1, Start("classic", "purple").Rules.PriceOf(Db.Consumable("reroll_weather")));
    }

    [Fact]
    public void Gold_TargetsTimes1Point5OnTopOfGreen_InterestCapThree()
    {
        var s = Start("classic", "gold");
        Assert.Equal(1800, s.Target); // 1.2 × 1.5
        Assert.Equal(3, s.Rules.InterestCap);
        s.SetGold(100);
        WinTrivialBoard(s);
        Assert.Equal(3, s.CashOut().Interest);
        var white = Start("classic");
        white.SetGold(100);
        WinTrivialBoard(white);
        Assert.Equal(Tuning.Economy.InterestCap, white.CashOut().Interest);
    }

    [Fact]
    public void Gold_IncludesEveryLowerStake()
    {
        var r = Start("classic", "gold").Rules;
        Assert.Equal(Tuning.Hearts.StartingHearts - 1, r.StartingHearts);
        Assert.Equal(1.8, r.TargetMult, 9);
        Assert.Equal(-500, r.ComboWindowMs);
        Assert.Equal(1, r.ShopPriceDelta);
        Assert.Equal(8, r.PriceOf(Db.Consumable("reroll_weather")));
        Assert.True(r.ExtraEventWeights.ContainsKey("mirage"));
    }

    [Fact]
    public void KitAndStakeStack_SpeedKitOnRed_HasOneHeart_AndBothWindows()
    {
        var s = Start("speed_kit", "blue");
        Assert.Equal(1, s.Hearts); // 2 - 1, never below meta.minStartingHearts
        Assert.Equal(500, s.ComboWindowModifierMs); // +1000 - 500
    }
}
