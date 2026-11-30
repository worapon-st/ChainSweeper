using System;
using System.Collections.Generic;
using System.Text.Json;

namespace ChainSweep.Core.Items.Behaviours;

/// <summary>Registry of named behaviours for items.json ("behaviour": "second_wind"). Unknown names fail at load.</summary>
internal static class ItemBehaviours
{
    public static IItemBehaviour Create(string name, JsonElement parameters, Func<string, FormatException> fail)
    {
        var p = Params(name, parameters, fail);
        switch (name)
        {
            case "second_wind": None(name, p, fail); return new SecondWind();
            case "dowsing_rod": return new DowsingRod(Positive(name, p, "glowMs", fail));
            case "count_zeros": None(name, p, fail); return new CountZeros();
            case "count_full_clears": None(name, p, fail); return new CountFullClears();
            case "count_correct_flags": None(name, p, fail); return new CountCorrectFlags();
            case "rolling_stone": None(name, p, fail); return new RollingStone();
            case "snowball": None(name, p, fail); return new Snowball();
            case "mind_reader": None(name, p, fail); return new MindReader();
            case "gold_per_tiles": return new GoldPerTiles((int)Positive(name, p, "tiles", fail), (int)Positive(name, p, "gold", fail));
            case "encore": return new Encore((int)Positive(name, p, "minCombo", fail));
            case "safety_net": return new SafetyNet((int)Positive(name, p, "divisor", fail));
            case "treasure_map": return new TreasureMap((int)Positive(name, p, "gold", fail));
            case "hot_potato": return new HotPotato((int)Positive(name, p, "goldCost", fail));
            case "coin_flip":
            {
                double w = Positive(name, p, "winChance", fail);
                if (w >= 1) throw fail("behaviour 'coin_flip' needs 0 < winChance < 1");
                return new CoinFlip(w);
            }
            case "dune_rider":
            {
                if (!parameters.TryGetProperty("event", out var ev) || string.IsNullOrEmpty(ev.GetString()))
                    throw fail("behaviour 'dune_rider' needs params.event");
                return new DuneRider(ev.GetString()!, (int)Positive(name, p, "actions", fail));
            }
            default:
                throw fail("unknown behaviour '" + name + "'");
        }
    }

    private static Dictionary<string, double> Params(string name, JsonElement parameters, Func<string, FormatException> fail)
    {
        var d = new Dictionary<string, double>(StringComparer.Ordinal);
        if (parameters.ValueKind != JsonValueKind.Object) return d;
        foreach (var p in parameters.EnumerateObject())
        {
            if (p.Value.ValueKind == JsonValueKind.Number) d[p.Name] = p.Value.GetDouble();
            else if (!(name == "dune_rider" && p.Name == "event")) throw fail("behaviour '" + name + "': param '" + p.Name + "' must be a number");
        }
        return d;
    }

    private static void None(string name, Dictionary<string, double> p, Func<string, FormatException> fail)
    {
        if (p.Count > 0) throw fail("behaviour '" + name + "' takes no params");
    }

    private static double Positive(string name, Dictionary<string, double> p, string key, Func<string, FormatException> fail)
    {
        foreach (var k in p.Keys)
            if (!IsKnown(name, k)) throw fail("behaviour '" + name + "': unknown param '" + k + "'");
        if (!p.TryGetValue(key, out double v) || v <= 0) throw fail("behaviour '" + name + "' needs params." + key + " > 0");
        return v;
    }

    private static bool IsKnown(string name, string key) => (name, key) switch
    {
        ("dowsing_rod", "glowMs") => true,
        ("gold_per_tiles", "tiles" or "gold") => true,
        ("encore", "minCombo") => true,
        ("safety_net", "divisor") => true,
        ("treasure_map", "gold") => true,
        ("hot_potato", "goldCost") => true,
        ("coin_flip", "winChance") => true,
        ("dune_rider", "actions") => true,
        _ => false,
    };
}
