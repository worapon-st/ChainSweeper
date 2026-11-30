using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Events;
using ChainSweep.Core.Items;
using ChainSweep.Core.Items.Behaviours;
using ChainSweep.Core.Run;
using ChainSweep.Core.Scoring;

namespace ChainSweep.Core.Content;

/// <summary>
/// Content definitions from data/items.json, consumables.json, bosses.json and events.json. Item JSON is compiled to
/// <see cref="ItemOp"/>s, passive stats and behaviour references once at load; anything unsupported fails at load
/// (ARCHITECTURE.md §15 "JSON compile errors fail at load"). Lists keep the file order (shop determinism).
/// </summary>
public sealed class ContentDb
{
    internal const string EmbeddedItemsName = "ChainSweep.Core.data.items.json";
    internal const string EmbeddedConsumablesName = "ChainSweep.Core.data.consumables.json";
    internal const string EmbeddedBossesName = "ChainSweep.Core.data.bosses.json";
    internal const string EmbeddedEventsName = "ChainSweep.Core.data.events.json";
    internal const string EmbeddedKitsName = "ChainSweep.Core.data.kits.json";
    internal const string EmbeddedStakesName = "ChainSweep.Core.data.stakes.json";

    private static readonly JsonDocumentOptions JsonOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly Dictionary<string, ItemDef> _items;
    private readonly Dictionary<string, ConsumableDef> _consumables;

    private readonly Dictionary<string, BossDef> _bosses;
    private readonly Dictionary<string, EventDef> _events;

    private readonly Dictionary<string, KitDef> _kits = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StakeDef> _stakes = new(StringComparer.Ordinal);

    private ContentDb(List<ItemDef> items, List<ConsumableDef> consumables, List<BossDef> bosses, List<EventDef> events,
        string? kitsJson = null, string? stakesJson = null)
    {
        ItemList = items;
        ConsumableList = consumables;
        BossList = bosses;
        EventList = events;
        _events = new Dictionary<string, EventDef>(StringComparer.Ordinal);
        foreach (var d in events)
            if (!_events.TryAdd(d.Id, d)) throw Fail("events.json", "duplicate event id '" + d.Id + "'");
        _bosses = new Dictionary<string, BossDef>(StringComparer.Ordinal);
        foreach (var d in bosses)
        {
            if (!_bosses.TryAdd(d.Id, d)) throw Fail("bosses.json", "duplicate boss id '" + d.Id + "'");
            if (d.EventId is null) continue;
            // A boss's event must exist; its twist (cooldown / radius) is applied once here.
            if (!_events.TryGetValue(d.EventId, out var ev)) throw Fail("bosses.json", "boss '" + d.Id + "': unknown event '" + d.EventId + "'");
            d.Event = ev.WithOverrides(d.EventCooldownMs, d.EventRadius);
        }
        _items = new Dictionary<string, ItemDef>(StringComparer.Ordinal);
        foreach (var d in items)
        {
            if (!_items.TryAdd(d.Id, d)) throw Fail("items.json", "duplicate item id '" + d.Id + "'");
            if (events.Count == 0) continue;
            foreach (var op in d.OnActionOps)
                if (op.EventId is not null && !_events.ContainsKey(op.EventId))
                    throw Fail("items.json", "item '" + d.Id + "': unknown event '" + op.EventId + "'");
        }
        _consumables = new Dictionary<string, ConsumableDef>(StringComparer.Ordinal);
        foreach (var d in consumables)
            if (!_consumables.TryAdd(d.Id, d)) throw Fail("consumables.json", "duplicate consumable id '" + d.Id + "'");

        // M7: kits and stakes reference items, consumables, events and bosses, so they compile last. Without the files
        // (content built from custom items) there is just Classic on White, which changes no rule.
        KitList = kitsJson is null ? new List<KitDef> { KitDef.Classic() } : CompileKits(kitsJson);
        StakeList = stakesJson is null ? new List<StakeDef> { StakeDef.White() } : CompileStakes(stakesJson);
        if (KitList.Count == 0) throw Fail("kits.json", "needs at least one kit");
        if (StakeList.Count == 0) throw Fail("stakes.json", "needs at least one stake");
        foreach (var k in KitList)
            if (!_kits.TryAdd(k.Id, k)) throw Fail("kits.json", "duplicate kit id '" + k.Id + "'");
        foreach (var st in StakeList)
            if (!_stakes.TryAdd(st.Id, st)) throw Fail("stakes.json", "duplicate stake id '" + st.Id + "'");
        int stakeSlots = 0, kitSlots = 0;
        foreach (var st in StakeList) stakeSlots += Math.Max(0, st.Rules.ItemSlots);
        foreach (var k in KitList) kitSlots = Math.Max(kitSlots, k.Rules.ItemSlots);
        MaxExtraItemSlots = stakeSlots + kitSlots;
    }

    public IReadOnlyDictionary<string, ItemDef> Items => _items;
    public IReadOnlyList<ItemDef> ItemList { get; }
    public IReadOnlyDictionary<string, ConsumableDef> Consumables => _consumables;
    public IReadOnlyList<ConsumableDef> ConsumableList { get; }
    /// <summary>GAMELOGIC §10.5 Boss Fields, in file order (boss draws are deterministic per seed).</summary>
    public IReadOnlyList<BossDef> BossList { get; }
    /// <summary>GAMELOGIC §10.2 environment events, in file order (event rolls are deterministic per seed).</summary>
    public IReadOnlyList<EventDef> EventList { get; }

    /// <summary>GAMELOGIC §12 kits in carousel order; the first is the default (Classic).</summary>
    public IReadOnlyList<KitDef> KitList { get; }
    /// <summary>GAMELOGIC §11.2 stakes, lowest first; index = <see cref="StakeDef.Level"/>. The first is the default (White).</summary>
    public IReadOnlyList<StakeDef> StakeList { get; }
    /// <summary>The most item slots any kit and stake combination adds (sizes the slot buffers once).</summary>
    public int MaxExtraItemSlots { get; }

    public KitDef Kit(string id)
    {
        if (_kits.TryGetValue(id, out var def)) return def;
        throw new KeyNotFoundException("Unknown kit id: " + id);
    }

    public bool TryGetKit(string id, out KitDef def) => _kits.TryGetValue(id, out def!);

    public StakeDef Stake(string id)
    {
        if (_stakes.TryGetValue(id, out var def)) return def;
        throw new KeyNotFoundException("Unknown stake id: " + id);
    }

    public bool TryGetStake(string id, out StakeDef def) => _stakes.TryGetValue(id, out def!);

    public EventDef Event(string id)
    {
        if (_events.TryGetValue(id, out var def)) return def;
        throw new KeyNotFoundException("Unknown event id: " + id);
    }

    public bool TryGetEvent(string id, out EventDef def) => _events.TryGetValue(id, out def!);

    public BossDef Boss(string id)
    {
        if (_bosses.TryGetValue(id, out var def)) return def;
        throw new KeyNotFoundException("Unknown boss id: " + id);
    }

    public ItemDef Item(string id)
    {
        if (_items.TryGetValue(id, out var def)) return def;
        throw new KeyNotFoundException("Unknown item id: " + id);
    }

    public ConsumableDef Consumable(string id)
    {
        if (_consumables.TryGetValue(id, out var def)) return def;
        throw new KeyNotFoundException("Unknown consumable id: " + id);
    }

    /// <summary>The copies of data/*.json embedded at build time.</summary>
    public static ContentDb LoadDefault() =>
        Parse(EmbeddedData.ReadText(EmbeddedItemsName), EmbeddedData.ReadText(EmbeddedConsumablesName),
              EmbeddedData.ReadText(EmbeddedBossesName), EmbeddedData.ReadText(EmbeddedEventsName));

    /// <summary>Loads from a data directory containing items.json, consumables.json, bosses.json and events.json.</summary>
    public static ContentDb Load(string dataDirectory) =>
        Parse(File.ReadAllText(Path.Combine(dataDirectory, "items.json")),
              File.ReadAllText(Path.Combine(dataDirectory, "consumables.json")),
              File.ReadAllText(Path.Combine(dataDirectory, "bosses.json")),
              File.ReadAllText(Path.Combine(dataDirectory, "events.json")),
              File.ReadAllText(Path.Combine(dataDirectory, "kits.json")),
              File.ReadAllText(Path.Combine(dataDirectory, "stakes.json")));

    /// <summary>Items only (no consumables, bosses or events): tests and tools.</summary>
    public static ContentDb ParseItems(string itemsJson) =>
        new(CompileItems(itemsJson), new List<ConsumableDef>(), new List<BossDef>(), new List<EventDef>());

    /// <summary>Items and consumables with the embedded events, no bosses (boss boards then play as plain boards).</summary>
    public static ContentDb Parse(string itemsJson, string consumablesJson) =>
        new(CompileItems(itemsJson), CompileConsumables(consumablesJson), new List<BossDef>(),
            CompileEvents(EmbeddedData.ReadText(EmbeddedEventsName)));

    /// <summary>With the embedded events.</summary>
    public static ContentDb Parse(string itemsJson, string consumablesJson, string bossesJson) =>
        Parse(itemsJson, consumablesJson, bossesJson, EmbeddedData.ReadText(EmbeddedEventsName));

    /// <summary>With the embedded kits and stakes.</summary>
    public static ContentDb Parse(string itemsJson, string consumablesJson, string bossesJson, string eventsJson) =>
        Parse(itemsJson, consumablesJson, bossesJson, eventsJson,
              EmbeddedData.ReadText(EmbeddedKitsName), EmbeddedData.ReadText(EmbeddedStakesName));

    public static ContentDb Parse(string itemsJson, string consumablesJson, string bossesJson, string eventsJson,
        string kitsJson, string stakesJson) =>
        new(CompileItems(itemsJson), CompileConsumables(consumablesJson), CompileBosses(bossesJson), CompileEvents(eventsJson),
            kitsJson, stakesJson);

    // ---- items.json ------------------------------------------------------------------------------------

    private static List<ItemDef> CompileItems(string json)
    {
        const string file = "items.json";
        var items = new List<ItemDef>();
        using var doc = JsonDocument.Parse(json, JsonOptions);
        foreach (var e in Required(doc.RootElement, "items", "root", file).EnumerateArray())
        {
            string id = Required(e, "id", "item", file).GetString() ?? throw Fail(file, "item id is null");
            string ctx = "item '" + id + "'";
            FormatException F(string m) => Fail(file, ctx + ": " + m);
            string name = Required(e, "name", ctx, file).GetString() ?? id;
            string text = e.TryGetProperty("text", out var tx) ? tx.GetString() ?? "" : "";
            var rarityText = Required(e, "rarity", ctx, file).GetString();
            if (!Enum.TryParse(rarityText, ignoreCase: false, out Rarity rarity) || !Enum.IsDefined(rarity))
                throw F("unknown rarity '" + rarityText + "'");
            int price = Required(e, "price", ctx, file).GetInt32();
            if (price < 0) throw F("price must be >= 0");
            foreach (var p in e.EnumerateObject())
            {
                if (p.Name is not ("id" or "name" or "rarity" or "price" or "text" or "triggers" or "onPurchase" or "sellPrice"
                    or "copies" or "cashOut" or "sellGrowthPerBoard"))
                    throw F("unknown key '" + p.Name + "'");
            }
            // GAMELOGIC §8.3 Spare Heart: "+1 heart on purchase (item then sells for $0)"; §8.5 Loan Shark: +gold.
            int purchaseHearts = 0, purchaseGold = 0;
            if (e.TryGetProperty("onPurchase", out var buy))
            {
                if (buy.ValueKind != JsonValueKind.Object) throw F("'onPurchase' must be an object");
                foreach (var p in buy.EnumerateObject())
                {
                    if (p.Name == "hearts")
                    {
                        purchaseHearts = p.Value.GetInt32();
                        if (purchaseHearts < 0) throw F("onPurchase.hearts must be >= 0");
                    }
                    else if (p.Name == "gold")
                    {
                        purchaseGold = p.Value.GetInt32();
                        if (purchaseGold < 0) throw F("onPurchase.gold must be >= 0");
                    }
                    else throw F("unknown onPurchase key '" + p.Name + "'");
                }
            }
            // GAMELOGIC §8.6 Mirror / Twin Engines.
            var copy = ItemCopy.None;
            if (e.TryGetProperty("copies", out var cp))
            {
                copy = (cp.GetString() ?? "") switch
                {
                    "right" => ItemCopy.Right,
                    "neighbours" => ItemCopy.Neighbours,
                    var s => throw F("unknown copies '" + s + "'"),
                };
            }
            int sellGrowth = e.TryGetProperty("sellGrowthPerBoard", out var sg) ? sg.GetInt32() : 0;
            if (sellGrowth < 0) throw F("sellGrowthPerBoard must be >= 0");
            var cashOut = e.TryGetProperty("cashOut", out var co) ? CompileCashOut(co, F) : default;
            int sellPrice = -1;
            if (e.TryGetProperty("sellPrice", out var sp))
            {
                sellPrice = sp.GetInt32();
                if (sellPrice < 0) throw F("sellPrice must be >= 0");
            }

            var ops = new List<ItemOp>();
            PassiveStats passive = default;
            uint mask = 0;
            IItemBehaviour? behaviour = null;
            string? behaviourName = null;
            foreach (var trig in Required(e, "triggers", ctx, file).EnumerateArray())
            {
                string on = Required(trig, "on", ctx, file).GetString() ?? "";
                if (!Enum.TryParse(on, ignoreCase: false, out Trigger trigger) || !Enum.IsDefined(trigger))
                    throw F("unknown trigger '" + on + "'");
                mask |= ItemDef.Bit(trigger);
                bool hasOps = trig.TryGetProperty("ops", out var opsEl);
                bool hasStats = trig.TryGetProperty("stats", out var statsEl);
                bool hasBehaviour = trig.TryGetProperty("behaviour", out var behEl);
                foreach (var p in trig.EnumerateObject())
                {
                    if (p.Name is not ("on" or "ops" or "stats" or "behaviour" or "params")) throw F("unknown trigger key '" + p.Name + "'");
                }

                if (hasBehaviour)
                {
                    if (hasOps || hasStats) throw F("a trigger has either a behaviour or ops/stats");
                    string bn = behEl.GetString() ?? "";
                    if (behaviourName is null)
                    {
                        behaviour = ItemBehaviours.Create(bn, trig.TryGetProperty("params", out var pe) ? pe : default, F);
                        behaviourName = bn;
                    }
                    else if (bn != behaviourName)
                    {
                        throw F("one behaviour per item");
                    }
                    if ((behaviour!.Handles & ItemDef.Bit(trigger)) == 0) throw F("behaviour '" + bn + "' doesn't handle " + on);
                    continue;
                }
                if (trig.TryGetProperty("params", out _)) throw F("'params' needs a behaviour");

                switch (trigger)
                {
                    case Trigger.OnAction:
                        if (!hasOps || hasStats) throw F("OnAction needs 'ops'");
                        foreach (var op in opsEl.EnumerateArray()) ops.Add(CompileOp(op, F));
                        break;
                    case Trigger.Passive:
                        if (!hasStats || hasOps) throw F("Passive needs 'stats'");
                        passive = passive.Plus(CompileStats(statsEl, F));
                        break;
                    default:
                        // Data-driven ops on other triggers arrive when an item needs them (ARCHITECTURE §8).
                        throw F("trigger '" + on + "' supports only a behaviour so far");
                }
            }
            if (copy != ItemCopy.None && ops.Count > 0) throw F("a 'copies' item has no ops of its own");
            items.Add(new ItemDef(id, name, text, rarity, price, ops.ToArray(), passive, mask, behaviour, purchaseHearts, sellPrice)
            {
                PurchaseGold = purchaseGold,
                SellGrowthPerBoard = sellGrowth,
                CashOut = cashOut,
                Copy = copy,
            });
        }
        return items;
    }

    /// <summary>GAMELOGIC §8.5 cash-out effects: goldPerCorrectFlag, gold (+ maxComboAtLeast or boards), scorePerCorrectFlag.</summary>
    private static ItemCashOut CompileCashOut(JsonElement co, Func<string, FormatException> fail)
    {
        if (co.ValueKind != JsonValueKind.Object) throw fail("'cashOut' must be an object");
        int perFlag = 0, gold = 0, maxCombo = 0, boards = 0;
        double score = 0;
        foreach (var p in co.EnumerateObject())
        {
            switch (p.Name)
            {
                case "goldPerCorrectFlag": perFlag = p.Value.GetInt32(); break;
                case "gold": gold = p.Value.GetInt32(); break;
                case "maxComboAtLeast": maxCombo = p.Value.GetInt32(); break;
                case "boards": boards = p.Value.GetInt32(); break;
                case "scorePerCorrectFlag": score = p.Value.GetDouble(); break;
                default: throw fail("unknown cashOut key '" + p.Name + "'");
            }
        }
        if (maxCombo < 0 || boards < 0 || score < 0) throw fail("cashOut values must be >= 0");
        return new ItemCashOut(perFlag, gold, maxCombo, boards, score);
    }

    private static PassiveStats CompileStats(JsonElement stats, Func<string, FormatException> fail)
    {
        if (stats.ValueKind != JsonValueKind.Object) throw fail("'stats' must be an object");
        double window = 0, multPerCombo = 0, perCombo = 0, perComboMax = 0, tempoMs = 0, flagRefill = 0, eclipse = 0,
            seismo = 0, blind = 0;
        int interestCap = 0, extraHearts = 0, fogRadius = 0, sandDirect = 0, tempoExtra = 0, freeRerolls = 0, seeSand = 0,
            drain = 0, moon = 0, noFlags = 0;
        foreach (var p in stats.EnumerateObject())
        {
            switch (p.Name)
            {
                case "comboWindowMs": window = p.Value.GetDouble(); break;
                case "interestCap": interestCap = p.Value.GetInt32(); break;
                case "extraHeartsPerMineHit": extraHearts = p.Value.GetInt32(); break;
                case "fogRadius": fogRadius = p.Value.GetInt32(); break;
                case "sandRedigAsDirect": sandDirect = p.Value.GetInt32(); break;
                case "multPerComboBonus": multPerCombo = p.Value.GetDouble(); break;
                case "windowMsPerCombo": perCombo = p.Value.GetDouble(); break;
                case "windowMsPerComboMax": perComboMax = p.Value.GetDouble(); break;
                case "tempoWithinMs": tempoMs = p.Value.GetDouble(); break;
                case "tempoExtraCombo": tempoExtra = p.Value.GetInt32(); break;
                case "flagRefillMs": flagRefill = p.Value.GetDouble(); break;
                case "freeRerollsPerShop": freeRerolls = p.Value.GetInt32(); break;
                case "seeSandNumbers": seeSand = p.Value.GetInt32(); break;
                case "floodDrainRows": drain = p.Value.GetInt32(); break;
                case "eclipseFadeMs": eclipse = p.Value.GetDouble(); break;
                case "ignoreEventWindowPenalty": moon = p.Value.GetInt32(); break;
                case "seismographMs": seismo = p.Value.GetDouble(); break;
                case "blindfoldMs": blind = p.Value.GetDouble(); break;
                case "noFlags": noFlags = p.Value.GetInt32(); break;
                default: throw fail("unknown stat '" + p.Name + "'");
            }
        }
        return new PassiveStats(window, interestCap, extraHearts, fogRadius, sandDirect)
        {
            MultPerComboBonus = multPerCombo,
            WindowMsPerCombo = perCombo,
            WindowMsPerComboMax = perComboMax,
            TempoWithinMs = tempoMs,
            TempoExtraCombo = tempoExtra,
            FlagRefillMs = flagRefill,
            FreeRerollsPerShop = freeRerolls,
            SeeSandNumbers = seeSand,
            FloodDrainRows = drain,
            EclipseFadeMs = eclipse,
            IgnoreEventWindowPenalty = moon,
            SeismographMs = seismo,
            BlindfoldMs = blind,
            NoFlags = noFlags,
        };
    }

    private static ItemOp CompileOp(JsonElement op, Func<string, FormatException> fail)
    {
        string kindText = op.TryGetProperty("op", out var k) ? k.GetString() ?? "" : throw fail("op missing 'op'");
        if (!Enum.TryParse(kindText, ignoreCase: false, out OpKind kind) || !Enum.IsDefined(kind)) throw fail("unknown op '" + kindText + "'");
        foreach (var p in op.EnumerateObject())
            if (p.Name is not ("op" or "value" or "if")) throw fail("unknown op key '" + p.Name + "'");

        if (!op.TryGetProperty("value", out var value)) throw fail("op missing 'value'");
        OpValueKind valueKind;
        double amount, valueBase = 0;
        int every = 1, minNumber = 0, maxNumber = int.MaxValue, cap = 0;
        var parity = NumberParity.Any;
        if (value.ValueKind == JsonValueKind.Number)
        {
            valueKind = OpValueKind.Constant;
            amount = value.GetDouble();
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            string per = value.TryGetProperty("per", out var pe) ? pe.GetString() ?? "" : throw fail("value missing 'per'");
            valueKind = per switch
            {
                "combo" => OpValueKind.PerCombo,
                "directTiles" => OpValueKind.PerDirectTile,
                "cascadeTiles" => OpValueKind.PerCascadeTile,
                "revealedTiles" => OpValueKind.PerRevealedTile,
                "correctFlags" => OpValueKind.PerCorrectFlag,
                "chordBonus" => OpValueKind.PerChordBonus,
                "clickDistance" => OpValueKind.PerClickDistance,
                "flagsAroundTarget" => OpValueKind.PerFlagAroundTarget,
                "flags" => OpValueKind.PerFlag,
                "comboMsLeft" => OpValueKind.PerComboMsLeft,
                "heartsLost" => OpValueKind.PerHeartLost,
                "emptySlots" => OpValueKind.PerEmptySlot,
                "slotCounter" => OpValueKind.PerSlotCounter,
                "boardCounter" => OpValueKind.PerBoardCounter,
                "fogEdgeChips" => OpValueKind.PerFogEdgeChips,
                _ => throw fail("unsupported per '" + per + "'"),
            };
            amount = double.NaN;
            bool tiles = valueKind is OpValueKind.PerDirectTile or OpValueKind.PerCascadeTile or OpValueKind.PerRevealedTile;
            foreach (var p in value.EnumerateObject())
            {
                switch (p.Name)
                {
                    case "per": break;
                    case "amount": amount = p.Value.GetDouble(); break;
                    case "base": valueBase = p.Value.GetDouble(); break; // value = base + floor(count / every) × amount
                    case "every":
                        every = p.Value.GetInt32();
                        if (every < 1) throw fail("'every' must be >= 1");
                        break;
                    case "cap":
                        cap = p.Value.GetInt32();
                        if (cap < 1) throw fail("'cap' must be >= 1");
                        break;
                    case "numberAtLeast" when tiles: minNumber = p.Value.GetInt32(); break;
                    case "numberEquals" when tiles: minNumber = maxNumber = p.Value.GetInt32(); break;
                    case "parity" when tiles: parity = ParseParity(p.Value.GetString(), fail); break;
                    default: throw fail("unsupported value key '" + p.Name + "' for per '" + per + "'");
                }
            }
            if (double.IsNaN(amount)) throw fail("value missing 'amount'");
        }
        else
        {
            throw fail("op value must be a number or an object");
        }
        // A per-count multiplier of 0 would zero the score, so MulMult needs a constant, or a base >= 1 that only grows
        // (Chain Reactor: x(1 + 0.1 x combo)).
        if (kind == OpKind.MulMult && valueKind != OpValueKind.Constant && (valueBase < 1 || amount < 0))
            throw fail("MulMult takes a constant value, or a per-value with base >= 1 and amount >= 0");

        var conditions = OpConditions.None;
        int comboAtLeast = 0, cascadeAtLeast = 0, flagsAtLeast = 0, sameMin = 0, centreRadius = 0, slotIs = 0;
        int tileMin = 0, tileMax = ActionContext.NumberSlots - 1, countMin = 0, countMax = int.MaxValue;
        var tileSet = TileSet.Revealed;
        var action = ActionKind.Dig;
        string? eventId = null;
        if (op.TryGetProperty("if", out var cond))
        {
            if (cond.ValueKind != JsonValueKind.Object) throw fail("'if' must be an object");
            foreach (var p in cond.EnumerateObject())
            {
                switch (p.Name)
                {
                    case "comboAtLeast":
                        conditions |= OpConditions.ComboAtLeast;
                        comboAtLeast = p.Value.GetInt32();
                        break;
                    case "directHasPair":
                        if (p.Value.GetBoolean()) conditions |= OpConditions.DirectHasPair;
                        break;
                    case "directOnEdge":
                        if (p.Value.GetBoolean()) conditions |= OpConditions.DirectOnEdge;
                        break;
                    case "action":
                    {
                        string a = p.Value.GetString() ?? "";
                        if (!Enum.TryParse(a, ignoreCase: false, out action) || !Enum.IsDefined(action)) throw fail("unknown action '" + a + "'");
                        conditions |= OpConditions.ActionIs;
                        break;
                    }
                    case "boardShape":
                        conditions |= (p.Value.GetString() ?? "") switch
                        {
                            "rect" => OpConditions.BoardShapeRect,
                            "hex" => OpConditions.BoardShapeHex,
                            var s => throw fail("unknown boardShape '" + s + "'"),
                        };
                        break;
                    case "event":
                        // GAMELOGIC §8.2 Fog Lamp: "during Fog". The id is checked against events.json by the constructor.
                        eventId = p.Value.GetString();
                        if (string.IsNullOrEmpty(eventId)) throw fail("'event' needs an event id");
                        conditions |= OpConditions.EventIs;
                        break;
                    case "cascadeAtLeast":
                        conditions |= OpConditions.CascadeAtLeast;
                        cascadeAtLeast = p.Value.GetInt32();
                        break;
                    case "firstAction":
                        if (p.Value.GetBoolean()) conditions |= OpConditions.FirstAction;
                        break;
                    case "flagsAllCorrect":
                        if (p.Value.GetBoolean()) conditions |= OpConditions.FlagsAllCorrect;
                        break;
                    case "flagsAtLeast":
                        conditions |= OpConditions.FlagsAtLeast;
                        flagsAtLeast = p.Value.GetInt32();
                        break;
                    case "directFullHouse":
                        if (p.Value.GetBoolean()) conditions |= OpConditions.DirectFullHouse;
                        break;
                    case "revealedSameNumberMinTiles":
                        conditions |= OpConditions.RevealedSameNumber;
                        sameMin = p.Value.GetInt32();
                        break;
                    case "completesLine":
                        if (p.Value.GetBoolean()) conditions |= OpConditions.CompletesLine;
                        break;
                    case "directNearCentre":
                        conditions |= OpConditions.DirectNearCentre;
                        centreRadius = p.Value.GetInt32();
                        if (centreRadius < 0) throw fail("'directNearCentre' must be >= 0");
                        break;
                    case "slot":
                        // 1-based, as GAMELOGIC names slots ("slot 1"), or "last".
                        conditions |= OpConditions.SlotIs;
                        if (p.Value.ValueKind == JsonValueKind.String)
                        {
                            if (p.Value.GetString() != "last") throw fail("'slot' is a 1-based number or \"last\"");
                            slotIs = -1;
                        }
                        else
                        {
                            slotIs = p.Value.GetInt32() - 1;
                            if (slotIs < 0) throw fail("'slot' is 1-based");
                        }
                        break;
                    case "armed":
                        conditions |= p.Value.GetBoolean() ? OpConditions.Armed : OpConditions.NotArmed;
                        break;
                    case "tiles":
                    {
                        // { "of": revealed|direct, "numberEquals"/"numberAtLeast", "countAtLeast", "countEquals" }
                        conditions |= OpConditions.TileCount;
                        foreach (var t in p.Value.EnumerateObject())
                        {
                            switch (t.Name)
                            {
                                case "of":
                                    tileSet = (t.Value.GetString() ?? "") switch
                                    {
                                        "revealed" => TileSet.Revealed,
                                        "direct" => TileSet.Direct,
                                        var s => throw fail("unknown tiles.of '" + s + "'"),
                                    };
                                    break;
                                case "numberEquals": tileMin = tileMax = t.Value.GetInt32(); break;
                                case "numberAtLeast": tileMin = t.Value.GetInt32(); break;
                                case "countAtLeast": countMin = t.Value.GetInt32(); break;
                                case "countEquals": countMin = countMax = t.Value.GetInt32(); break;
                                default: throw fail("unknown tiles key '" + t.Name + "'");
                            }
                        }
                        break;
                    }
                    default:
                        throw fail("unsupported condition '" + p.Name + "'");
                }
            }
        }

        return new ItemOp
        {
            Kind = kind,
            ValueKind = valueKind,
            Amount = amount,
            Base = valueBase,
            Every = every,
            Cap = cap,
            MinNumber = minNumber,
            MaxNumber = maxNumber,
            Parity = parity,
            Conditions = conditions,
            ComboAtLeast = comboAtLeast,
            Action = action,
            EventId = eventId,
            CascadeAtLeast = cascadeAtLeast,
            FlagsAtLeast = flagsAtLeast,
            SameNumberMinTiles = sameMin,
            CentreRadius = centreRadius,
            SlotIs = slotIs,
            TileSet = tileSet,
            TileMinNumber = tileMin,
            TileMaxNumber = tileMax,
            TileCountMin = countMin,
            TileCountMax = countMax,
        };
    }

    private static NumberParity ParseParity(string? s, Func<string, FormatException> fail) => s switch
    {
        "odd" => NumberParity.Odd,
        "even" => NumberParity.EvenNonZero,
        _ => throw fail("unknown parity '" + s + "' (odd|even)"),
    };

    // ---- consumables.json ------------------------------------------------------------------------------

    private static List<ConsumableDef> CompileConsumables(string json)
    {
        const string file = "consumables.json";
        var list = new List<ConsumableDef>();
        using var doc = JsonDocument.Parse(json, JsonOptions);
        foreach (var e in Required(doc.RootElement, "consumables", "root", file).EnumerateArray())
        {
            string id = Required(e, "id", "consumable", file).GetString() ?? throw Fail(file, "consumable id is null");
            string ctx = "consumable '" + id + "'";
            string name = Required(e, "name", ctx, file).GetString() ?? id;
            string text = e.TryGetProperty("text", out var tx) ? tx.GetString() ?? "" : "";
            int price = Required(e, "price", ctx, file).GetInt32();
            string effectText = Required(e, "effect", ctx, file).GetString() ?? "";
            if (!Enum.TryParse(effectText, ignoreCase: false, out ConsumableEffect effect) || !Enum.IsDefined(effect))
                throw Fail(file, ctx + ": unknown effect '" + effectText + "'");
            // Each effect takes exactly these keys (§8.4, §8.7–8.9); a charm's keys depend on its type.
            CharmKind charm = CharmKind.None;
            if (effect == ConsumableEffect.Charm)
            {
                string ck = Required(e, "charm", ctx, file).GetString() ?? "";
                if (!Enum.TryParse(ck, ignoreCase: false, out charm) || charm == CharmKind.None || !Enum.IsDefined(charm))
                    throw Fail(file, ctx + ": unknown charm '" + ck + "'");
            }
            string[] needs = effect switch
            {
                ConsumableEffect.Scan => new[] { "radius" },
                ConsumableEffect.Freeze => new[] { "durationMs" },
                ConsumableEffect.DoubleDown => new[] { "mult" },
                ConsumableEffect.SurveyMap => new[] { "number" },
                ConsumableEffect.MetalDetector or ConsumableEffect.Dynamite => new[] { "radius" },
                ConsumableEffect.Compass or ConsumableEffect.TimeStop => new[] { "durationMs" },
                ConsumableEffect.Charm => charm switch
                {
                    CharmKind.Gold => new[] { "charm", "tiles", "gold" },
                    CharmKind.Glass => new[] { "charm", "tiles", "mult", "chance" },
                    CharmKind.Lucky => new[] { "charm", "tiles", "mult", "chance" },
                    CharmKind.Steel => new[] { "charm", "tiles", "mult" },
                    _ => new[] { "charm", "tiles" }, // Echo
                },
                _ => Array.Empty<string>(), // RerollWeather, Mulligan: no parameter
            };
            foreach (var p in e.EnumerateObject())
            {
                if (p.Name is "id" or "name" or "text" or "price" or "effect" or "weight") continue;
                if (Array.IndexOf(needs, p.Name) < 0) throw Fail(file, ctx + ": unknown key '" + p.Name + "' for effect " + effect);
            }
            int radius = 0, number = 0, tiles = 0, gold = 0;
            double duration = 0, mult = 0, chance = 0;
            foreach (var key in needs)
            {
                var v = Required(e, key, ctx, file);
                switch (key)
                {
                    case "radius":
                        radius = v.GetInt32();
                        // Scan: radius 1 = the target plus its neighbours (3×3 rect / radius-1 hex).
                        if (effect == ConsumableEffect.Scan && radius != 1) throw Fail(file, ctx + ": only radius 1 is supported");
                        if (radius < 1) throw Fail(file, ctx + ": radius must be >= 1");
                        break;
                    case "durationMs":
                        duration = v.GetDouble();
                        if (duration <= 0) throw Fail(file, ctx + ": durationMs must be > 0");
                        break;
                    case "mult":
                        mult = v.GetDouble();
                        if (mult <= 0) throw Fail(file, ctx + ": mult must be > 0");
                        break;
                    case "number":
                        number = v.GetInt32();
                        if (number < 0 || number >= ActionContext.NumberSlots) throw Fail(file, ctx + ": number must be 0..8");
                        break;
                    case "tiles":
                        tiles = v.GetInt32();
                        if (tiles < 1) throw Fail(file, ctx + ": tiles must be >= 1");
                        break;
                    case "gold": gold = v.GetInt32(); break;
                    case "chance":
                        chance = v.GetDouble();
                        if (chance < 0 || chance > 1) throw Fail(file, ctx + ": chance must be in [0, 1]");
                        break;
                }
            }
            list.Add(new ConsumableDef(id, name, text, price, effect, radius, duration, mult)
            {
                Number = number,
                Charm = charm,
                Tiles = tiles,
                Gold = gold,
                Chance = chance,
                Weight = e.TryGetProperty("weight", out var we) ? we.GetDouble() is var w && w >= 0 ? w
                    : throw Fail(file, ctx + ": weight must be >= 0") : 1,
            });
        }
        return list;
    }

    // ---- bosses.json -----------------------------------------------------------------------------------

    private static List<BossDef> CompileBosses(string json)
    {
        const string file = "bosses.json";
        var list = new List<BossDef>();
        using var doc = JsonDocument.Parse(json, JsonOptions);
        foreach (var e in Required(doc.RootElement, "bosses", "root", file).EnumerateArray())
        {
            string id = Required(e, "id", "boss", file).GetString() ?? throw Fail(file, "boss id is null");
            string ctx = "boss '" + id + "'";
            string name = Required(e, "name", ctx, file).GetString() ?? id;
            string text = "", shape = "rect";
            string? eventId = null;
            double window = 0, density = 0, eventCooldown = 0;
            int eventRadius = -1;
            foreach (var p in e.EnumerateObject())
            {
                switch (p.Name)
                {
                    case "id": case "name": break;
                    case "text": text = p.Value.GetString() ?? ""; break;
                    case "event": eventId = p.Value.GetString(); break;
                    case "shape": shape = p.Value.GetString() ?? ""; break;
                    case "comboWindowMs": window = p.Value.GetDouble(); break;
                    case "densityBonus": density = p.Value.GetDouble(); break;
                    case "eventCooldownMs": eventCooldown = p.Value.GetDouble(); break;
                    case "eventRadius": eventRadius = p.Value.GetInt32(); break;
                    default: throw Fail(file, ctx + ": unknown key '" + p.Name + "'");
                }
            }
            if (shape is not ("rect" or "hex")) throw Fail(file, ctx + ": unknown shape '" + shape + "'");
            if (density < 0 || density >= 1) throw Fail(file, ctx + ": densityBonus must be in [0, 1)");
            if ((eventCooldown != 0 || eventRadius != -1) && eventId is null) throw Fail(file, ctx + ": event twists need an 'event'");
            if (eventCooldown < 0 || eventRadius < -1) throw Fail(file, ctx + ": eventCooldownMs must be > 0 and eventRadius >= 0");
            list.Add(new BossDef(id, name, text, eventId, shape == "hex", window, density, eventCooldown, eventRadius));
        }
        return list;
    }

    // ---- events.json -----------------------------------------------------------------------------------

    /// <summary>Parameters each event id needs (all required, nothing else allowed). New ids need code (ARCHITECTURE §9).</summary>
    private static string[] EventParams(string id) => id switch
    {
        EventDef.SandstormId => new[] { "cooldownMs", "warningMs", "tilesMin", "tilesMax", "cursorSafeRadius" },
        EventDef.FogId => new[] { "radius" },
        EventDef.FloodId => new[] { "cooldownActions", "rowsPerRise", "recedeWhenNoDryTile", "hexRisesByRow" },
        EventDef.EclipseId => new[] { "fadeMs" },
        EventDef.GoldRushId => new[] { "veins", "goldPerVein", "paysOnCascade" },
        EventDef.BloodMoonId => new[] { "comboWindowMs", "finalMult" },
        EventDef.AftershockId => new[] { "cooldownMs", "flashMs", "cursorSafeRadius", "attempts", "canMoveFlaggedMines" },
        EventDef.MirageId => new[] { "liars", "offset", "attemptsPerAction" },
        _ => throw Fail("events.json", "unknown event id '" + id + "' (each event needs code)"),
    };

    private static List<EventDef> CompileEvents(string json)
    {
        const string file = "events.json";
        var list = new List<EventDef>();
        using var doc = JsonDocument.Parse(json, JsonOptions);
        foreach (var e in Required(doc.RootElement, "events", "root", file).EnumerateArray())
        {
            string id = Required(e, "id", "event", file).GetString() ?? throw Fail(file, "event id is null");
            string ctx = "event '" + id + "'";
            string[] need = EventParams(id);
            string typeText = Required(e, "type", ctx, file).GetString() ?? "";
            var type = typeText switch
            {
                "debuff" => EventType.Debuff,
                "buff" => EventType.Buff,
                "mixed" => EventType.Mixed,
                _ => throw Fail(file, ctx + ": unknown type '" + typeText + "'"),
            };
            foreach (var p in e.EnumerateObject())
            {
                if (p.Name is "id" or "name" or "type" or "weight" or "bossOnly" or "text") continue;
                if (Array.IndexOf(need, p.Name) < 0) throw Fail(file, ctx + ": unknown key '" + p.Name + "'");
            }
            JsonElement P(string key) => Required(e, key, ctx, file);
            bool Has(string key) => Array.IndexOf(need, key) >= 0;
            double D(string key) => Has(key) ? P(key).GetDouble() : 0;
            int I(string key) => Has(key) ? P(key).GetInt32() : 0;
            bool B(string key) => Has(key) && P(key).GetBoolean();
            var def = new EventDef
            {
                Id = id,
                Name = Required(e, "name", ctx, file).GetString() ?? id,
                Text = e.TryGetProperty("text", out var tx) ? tx.GetString() ?? "" : "",
                Type = type,
                Weight = Required(e, "weight", ctx, file).GetDouble(),
                BossOnly = e.TryGetProperty("bossOnly", out var bo) && bo.GetBoolean(),
                CooldownMs = D("cooldownMs"),
                CooldownActions = I("cooldownActions"),
                WarningMs = D("warningMs"),
                TilesMin = I("tilesMin"),
                TilesMax = I("tilesMax"),
                CursorSafeRadius = I("cursorSafeRadius"),
                Radius = I("radius"),
                RowsPerRise = I("rowsPerRise"),
                RecedeWhenNoDryTile = B("recedeWhenNoDryTile"),
                HexRisesByRow = B("hexRisesByRow"),
                FadeMs = D("fadeMs"),
                Veins = I("veins"),
                GoldPerVein = I("goldPerVein"),
                PaysOnCascade = B("paysOnCascade"),
                ComboWindowMs = D("comboWindowMs"),
                FinalMult = Has("finalMult") ? P("finalMult").GetDouble() : 1,
                FlashMs = D("flashMs"),
                Attempts = I("attempts"),
                CanMoveFlaggedMines = B("canMoveFlaggedMines"),
                Liars = I("liars"),
                Offset = I("offset"),
                AttemptsPerAction = I("attemptsPerAction"),
            };
            foreach (string k in need) P(k); // every parameter of this id is required
            if (def.Weight < 0) throw Fail(file, ctx + ": weight must be >= 0");
            if (Has("cooldownMs") && def.CooldownMs <= 0) throw Fail(file, ctx + ": cooldownMs must be > 0");
            if (Has("cooldownActions") && def.CooldownActions < 1) throw Fail(file, ctx + ": cooldownActions must be >= 1");
            if (Has("warningMs") && (def.WarningMs < 0 || def.WarningMs >= def.CooldownMs)) throw Fail(file, ctx + ": warningMs must be in [0, cooldownMs)");
            if (Has("tilesMin") && (def.TilesMin < 1 || def.TilesMax < def.TilesMin)) throw Fail(file, ctx + ": need 1 <= tilesMin <= tilesMax");
            if (Has("cursorSafeRadius") && def.CursorSafeRadius < 0) throw Fail(file, ctx + ": cursorSafeRadius must be >= 0");
            if (Has("radius") && def.Radius < 0) throw Fail(file, ctx + ": radius must be >= 0");
            if (Has("rowsPerRise") && def.RowsPerRise < 1) throw Fail(file, ctx + ": rowsPerRise must be >= 1");
            if (Has("fadeMs") && def.FadeMs <= 0) throw Fail(file, ctx + ": fadeMs must be > 0");
            if (Has("veins") && (def.Veins < 0 || def.GoldPerVein < 0)) throw Fail(file, ctx + ": veins and goldPerVein must be >= 0");
            if (Has("finalMult") && def.FinalMult <= 0) throw Fail(file, ctx + ": finalMult must be > 0");
            if (Has("attempts") && def.Attempts < 1) throw Fail(file, ctx + ": attempts must be >= 1");
            if (Has("liars") && (def.Liars < 0 || def.Offset < 1 || def.AttemptsPerAction < 1))
                throw Fail(file, ctx + ": need liars >= 0, offset >= 1, attemptsPerAction >= 1");
            list.Add(def);
        }
        return list;
    }

    // ---- kits.json / stakes.json (M7) -------------------------------------------------------------------

    private List<KitDef> CompileKits(string json)
    {
        const string file = "kits.json";
        var list = new List<KitDef>();
        using var doc = JsonDocument.Parse(json, JsonOptions);
        foreach (var e in Required(doc.RootElement, "kits", "root", file).EnumerateArray())
        {
            string id = Required(e, "id", "kit", file).GetString() ?? throw Fail(file, "kit id is null");
            string ctx = "kit '" + id + "'";
            FormatException F(string m) => Fail(file, ctx + ": " + m);
            foreach (var p in e.EnumerateObject())
                if (p.Name is not ("id" or "name" or "text" or "unlock" or "unlockText" or "rules")) throw F("unknown key '" + p.Name + "'");
            string name = Required(e, "name", ctx, file).GetString() ?? id;
            string text = e.TryGetProperty("text", out var tx) ? tx.GetString() ?? "" : "";
            string unlockText = e.TryGetProperty("unlockText", out var ut) ? ut.GetString() ?? "" : "";
            var unlock = CompileUnlock(Required(e, "unlock", ctx, file), F);
            if (unlock.Kind != UnlockKind.Always && unlockText.Length == 0) throw F("a locked kit needs 'unlockText'");
            var rules = CompileRules(Required(e, "rules", ctx, file), F);
            list.Add(new KitDef(id, name, text, unlockText, unlock, rules));
        }
        return list;
    }

    private UnlockCondition CompileUnlock(JsonElement u, Func<string, FormatException> fail)
    {
        if (u.ValueKind != JsonValueKind.Object) throw fail("'unlock' must be an object");
        string type = u.TryGetProperty("type", out var t) ? t.GetString() ?? "" : throw fail("unlock missing 'type'");
        UnlockKind kind;
        string? param;
        switch (type)
        {
            case "always": kind = UnlockKind.Always; param = null; break;
            case "reachAnte": kind = UnlockKind.ReachAnte; param = "ante"; break;
            case "reachCombo": kind = UnlockKind.ReachCombo; param = "combo"; break;
            case "beatBoss": kind = UnlockKind.BeatBoss; param = "boss"; break;
            case "winRun": kind = UnlockKind.WinRun; param = null; break;
            default: throw fail("unknown unlock type '" + type + "'");
        }
        foreach (var p in u.EnumerateObject())
            if (p.Name != "type" && p.Name != param) throw fail("unknown unlock key '" + p.Name + "'");
        if (param is null) return new UnlockCondition(kind);
        if (!u.TryGetProperty(param, out var v)) throw fail("unlock '" + type + "' needs '" + param + "'");
        if (kind == UnlockKind.BeatBoss)
        {
            string boss = v.GetString() ?? "";
            if (BossList.Count > 0 && !_bosses.ContainsKey(boss)) throw fail("unknown boss '" + boss + "'");
            return new UnlockCondition(kind, 0, boss);
        }
        int n = v.GetInt32();
        if (n < 1) throw fail("'" + param + "' must be >= 1");
        return new UnlockCondition(kind, n);
    }

    private List<StakeDef> CompileStakes(string json)
    {
        const string file = "stakes.json";
        var list = new List<StakeDef>();
        using var doc = JsonDocument.Parse(json, JsonOptions);
        foreach (var e in Required(doc.RootElement, "stakes", "root", file).EnumerateArray())
        {
            string id = Required(e, "id", "stake", file).GetString() ?? throw Fail(file, "stake id is null");
            string ctx = "stake '" + id + "'";
            FormatException F(string m) => Fail(file, ctx + ": " + m);
            foreach (var p in e.EnumerateObject())
                if (p.Name is not ("id" or "name" or "text" or "rules")) throw F("unknown key '" + p.Name + "'");
            string name = Required(e, "name", ctx, file).GetString() ?? id;
            string text = e.TryGetProperty("text", out var tx) ? tx.GetString() ?? "" : "";
            list.Add(new StakeDef(id, name, text, list.Count, CompileRules(Required(e, "rules", ctx, file), F)));
        }
        return list;
    }

    /// <summary>The rule-modifier keys shared by kits and stakes (documented at the top of stakes.json).</summary>
    private RuleModifiers CompileRules(JsonElement r, Func<string, FormatException> fail)
    {
        if (r.ValueKind != JsonValueKind.Object) throw fail("'rules' must be an object");
        int? hearts = null, interestCap = null;
        int heartsDelta = 0, priceDelta = 0, slots = 0;
        double window = 0, targetMult = 1, guessMult = 1;
        bool noGuess = true;
        Grid.GridShape? shape = null;
        string? forcedEvent = null;
        var prices = new Dictionary<string, int>(StringComparer.Ordinal);
        var weights = new Dictionary<string, double>(StringComparer.Ordinal);
        var startItems = new List<string>();
        foreach (var p in r.EnumerateObject())
        {
            var v = p.Value;
            switch (p.Name)
            {
                case "startingHearts":
                    hearts = v.GetInt32();
                    if (hearts < 1) throw fail("startingHearts must be >= 1");
                    break;
                case "heartsDelta": heartsDelta = v.GetInt32(); break;
                case "comboWindowMs": window = v.GetDouble(); break;
                case "targetMult":
                    targetMult = v.GetDouble();
                    if (targetMult <= 0) throw fail("targetMult must be > 0");
                    break;
                case "shopPriceDelta": priceDelta = v.GetInt32(); break;
                case "consumablePrices":
                    foreach (var c in v.EnumerateObject())
                    {
                        if (!_consumables.ContainsKey(c.Name)) throw fail("unknown consumable '" + c.Name + "'");
                        int price = c.Value.GetInt32();
                        if (price < 0) throw fail("consumable prices must be >= 0");
                        prices[c.Name] = price;
                    }
                    break;
                case "interestCap":
                    interestCap = v.GetInt32();
                    if (interestCap < 0) throw fail("interestCap must be >= 0");
                    break;
                case "itemSlots": slots = v.GetInt32(); break;
                case "boardShape":
                    string shapeText = v.GetString() ?? "";
                    if (shapeText == "rect") shape = Grid.GridShape.Rect;
                    else if (shapeText == "hex") shape = Grid.GridShape.Hex;
                    else throw fail("unknown boardShape '" + shapeText + "'");
                    break;
                case "forcedEvent":
                    forcedEvent = v.GetString() ?? "";
                    if (!_events.TryGetValue(forcedEvent, out var fe)) throw fail("unknown event '" + forcedEvent + "'");
                    if (fe.BossOnly) throw fail("a boss-only event can't be forced");
                    break;
                case "noGuess": noGuess = v.GetBoolean(); break;
                case "guessRewardMult":
                    guessMult = v.GetDouble();
                    if (guessMult <= 0) throw fail("guessRewardMult must be > 0");
                    break;
                case "startingItems":
                    foreach (var i in v.EnumerateArray())
                    {
                        string item = i.GetString() ?? "";
                        if (!_items.ContainsKey(item)) throw fail("unknown item '" + item + "'");
                        startItems.Add(item);
                    }
                    break;
                case "extraEventWeights":
                    foreach (var w in v.EnumerateObject())
                    {
                        if (!_events.ContainsKey(w.Name)) throw fail("unknown event '" + w.Name + "'");
                        double weight = w.Value.GetDouble();
                        if (weight < 0) throw fail("event weights must be >= 0");
                        weights[w.Name] = weight;
                    }
                    break;
                default: throw fail("unknown rule '" + p.Name + "'");
            }
        }
        return new RuleModifiers
        {
            StartingHearts = hearts,
            HeartsDelta = heartsDelta,
            ComboWindowMs = window,
            TargetMult = targetMult,
            ShopPriceDelta = priceDelta,
            ConsumablePrices = prices,
            InterestCap = interestCap,
            ItemSlots = slots,
            BoardShape = shape,
            ForcedEvent = forcedEvent,
            NoGuess = noGuess,
            GuessRewardMult = guessMult,
            StartingItems = startItems,
            ExtraEventWeights = weights,
        };
    }

    // ---- helpers ---------------------------------------------------------------------------------------

    private static JsonElement Required(JsonElement e, string name, string ctx, string file)
    {
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v)) return v;
        throw Fail(file, ctx + ": missing '" + name + "'");
    }

    private static FormatException Fail(string file, string message) => new("Invalid " + file + ": " + message);
}
