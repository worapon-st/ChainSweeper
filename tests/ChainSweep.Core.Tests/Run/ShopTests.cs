using System.Collections.Generic;
using ChainSweep.Core.Items;
using ChainSweep.Core.Run;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Run;

/// <summary>GAMELOGIC §9 shop: deterministic offers per seed, buy, sell, reroll pricing, rarity weights.</summary>
public sealed class ShopTests
{
    /// <summary>A 2×1 board cleared by one dig, cashed out, then gold set to <paramref name="gold"/>.</summary>
    private static BoardSession InShop(ulong runSeed, int gold = 100)
    {
        var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        s.ResetRun(runSeed);
        s.NewBoardWithMines(2, 1, new[] { 0 });
        s.Dig(1, 0);
        s.CashOut();
        s.SetGold(gold);
        return s;
    }

    private static string Ids(BoardSession s)
    {
        var parts = new List<string>();
        foreach (var o in s.Shop.ItemOffers) parts.Add(o.Id);
        foreach (var o in s.Shop.ConsumableOffers) parts.Add(o.Id);
        return string.Join(",", parts);
    }

    [Fact]
    public void Stock_TwoItemsAndTwoConsumables()
    {
        var s = InShop(1);
        Assert.Equal(2, s.Shop.ItemOffers.Length);
        Assert.Equal(2, s.Shop.ConsumableOffers.Length);
        foreach (var o in s.Shop.ItemOffers) Assert.NotNull(o.Item);
        foreach (var o in s.Shop.ConsumableOffers) Assert.NotNull(o.Consumable);
    }

    [Fact]
    public void Offers_AreDeterministicPerSeed_AndIndependentOfTheBoard()
    {
        Assert.Equal(Ids(InShop(42)), Ids(InShop(42)));

        // Same run seed, a different board played before the shop: same offers (shop stream only).
        var other = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        other.ResetRun(42);
        other.NewBoardWithMines(3, 1, new[] { 0 });
        other.Dig(2, 0);
        other.CashOut();
        Assert.Equal(Ids(InShop(42)), Ids(other));

        var seen = new HashSet<string>();
        for (ulong seed = 0; seed < 20; seed++) seen.Add(Ids(InShop(seed)));
        Assert.True(seen.Count > 10);
    }

    [Fact]
    public void Rerolls_AreDeterministicToo()
    {
        var a = InShop(7);
        var b = InShop(7);
        a.Reroll(); b.Reroll();
        Assert.Equal(Ids(a), Ids(b));
    }

    [Fact]
    public void Offers_NeverRepeatOrDuplicateOwnedItems()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            var s = InShop(seed);
            s.SetItem(0, "shovel");
            s.SetItem(1, "metronome");
            s.SetItem(2, "hot_streak");
            s.Reroll();
            var offers = s.Shop.ItemOffers;
            Assert.NotSame(offers[0].Item, offers[1].Item);
            foreach (var o in offers) Assert.False(s.Slots.Contains(o.Item!));
        }
    }

    [Fact]
    public void RarityWeights_Common70_Uncommon25_Rare4p5_NoLegendary()
    {
        int n = 4000;
        var counts = new int[4];
        for (ulong seed = 0; seed < (ulong)n; seed++) counts[(int)InShop(seed).Shop.ItemOffers[0].Item!.Rarity]++;
        Assert.InRange(counts[(int)Rarity.Common] / (double)n, 0.66, 0.74);
        Assert.InRange(counts[(int)Rarity.Uncommon] / (double)n, 0.21, 0.29);
        Assert.InRange(counts[(int)Rarity.Rare] / (double)n, 0.025, 0.065);
        Assert.Equal(0, counts[(int)Rarity.Legendary]);
    }

    [Fact]
    public void Reroll_Costs5ThenPlus1_ResetsNextShop()
    {
        var s = InShop(3, gold: 20);
        Assert.Equal(5, s.Shop.RerollCost);
        Assert.Equal(ShopResult.Ok, s.Reroll());
        Assert.Equal(15, s.Gold);
        Assert.Equal(6, s.Shop.RerollCost);
        Assert.Equal(ShopResult.Ok, s.Reroll());
        Assert.Equal(9, s.Gold);
        Assert.Equal(7, s.Shop.RerollCost);
        Assert.Equal(ShopResult.Ok, s.Reroll());
        Assert.Equal(2, s.Gold);
        Assert.Equal(ShopResult.NotEnoughGold, s.Reroll());
        Assert.Equal(2, s.Gold);

        s.NewBoardWithMines(2, 1, new[] { 0 });
        s.Dig(1, 0);
        s.CashOut();
        Assert.Equal(5, s.Shop.RerollCost);
    }

    [Fact]
    public void BuyItem_PaysPrice_FillsLeftmostEmptySlot_MarksSold()
    {
        var s = InShop(5, gold: 20);
        s.SetItem(0, "shovel");
        var offer = s.Shop.ItemOffers[1];
        Assert.Equal(ShopResult.Ok, s.BuyItem(1));
        Assert.Equal(20 - offer.Price, s.Gold);
        Assert.Same(offer.Item, s.Slots[1]);
        Assert.True(s.Shop.ItemOffers[1].Sold);
        Assert.Equal(ShopResult.SoldOut, s.BuyItem(1));
        Assert.Equal(ShopResult.InvalidIndex, s.BuyItem(2));
    }

    [Fact]
    public void BuyItem_Refusals_ChangeNothing()
    {
        var poor = InShop(5, gold: 0);
        Assert.Equal(ShopResult.NotEnoughGold, poor.BuyItem(0));
        Assert.Null(poor.Slots[0]);

        var full = InShop(5, gold: 100);
        string[] ten = { "shovel", "metronome", "hot_streak", "pair_up", "landslide",
            "prospector", "odd_one", "even_keel", "first_blood", "ledger" };
        Assert.Equal(ten.Length, full.Slots.Capacity);
        for (int i = 0; i < ten.Length; i++) full.SetItem(i, ten[i]);
        Assert.Equal(ShopResult.NoFreeSlot, full.BuyItem(0));
        Assert.Equal(100, full.Gold);

        var closed = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        Assert.Equal(ShopResult.ShopClosed, closed.BuyItem(0));
        Assert.Equal(ShopResult.ShopClosed, closed.Reroll());
    }

    [Fact]
    public void BuyConsumable_AndSellBoth()
    {
        var s = InShop(8, gold: 10);
        var c = s.Shop.ConsumableOffers[0];
        Assert.Equal(ShopResult.Ok, s.BuyConsumable(0));
        Assert.Equal(10 - c.Price, s.Gold);
        Assert.Same(c.Consumable, s.Consumables[0]);

        int g = s.Gold;
        Assert.Equal(ShopResult.Ok, s.SellConsumable(0));
        Assert.Equal(g + c.Price / 2, s.Gold);
        Assert.Null(s.Consumables[0]);
        Assert.Equal(ShopResult.EmptySlot, s.SellConsumable(0));

        s.SetItem(3, "glass_cannon"); // $8 → sells for $4
        g = s.Gold;
        Assert.Equal(4, s.ItemSellPrice(3));
        Assert.Equal(ShopResult.Ok, s.SellItem(3));
        Assert.Equal(g + 4, s.Gold);
        Assert.Null(s.Slots[3]);
        Assert.Equal(0, s.Slots.Passive.ExtraHeartsPerMineHit);
        Assert.Equal(ShopResult.EmptySlot, s.SellItem(3));
    }

    [Fact]
    public void SellItem_WorksDuringABoard()
    {
        var s = Session("*..");
        s.SetItem(0, "shovel");
        int g = s.Gold;
        Assert.Equal(ShopResult.Ok, s.SellItem(0));
        Assert.Equal(g + 2, s.Gold);
    }

    [Fact]
    public void ResetRun_ClearsGoldSlotsAndShop()
    {
        var s = InShop(2, gold: 50);
        s.BuyItem(0);
        s.BuyConsumable(0);
        s.ResetRun(3);
        Assert.Equal(Tuning.Economy.StartingGold, s.Gold);
        Assert.Equal(0, s.Slots.Count);
        Assert.Null(s.Consumables[0]);
        Assert.False(s.Shop.IsOpen);
        Assert.Equal(-1, s.Shop.Visit);
        Assert.Equal(3ul, s.RunSeed);
    }
}
