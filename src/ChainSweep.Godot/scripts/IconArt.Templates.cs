using System.Collections.Generic;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Items+ icons (ARTSTYLE §13) built from a small set of 16×16 motif templates recoloured per id, so the ~70 new items
/// and consumables each get a readable icon without 70 hand-drawn sheets. In a motif, x / y / z are the id's primary,
/// primary-dark and accent letters (same legend as <see cref="IconArt"/>); Survey Maps add their number as a 3×5 digit.
/// shortcut: motifs shared by several ids; draw a dedicated sheet per item when the M9 art pass revisits icons.
/// </summary>
public static partial class IconArt
{
    private static readonly Dictionary<string, string[]> Motifs = new()
    {
        ["gem"] = new[]
        {
            "................",
            "................",
            ".....kkkkkk.....",
            "....kzzxxxxk....",
            "...kzxxxxxxyk...",
            "..kxxxxxxxxyyk..",
            "..kkkkkkkkkkkk..",
            "...kxxxxxxxyk...",
            "....kxxxxxyk....",
            ".....kxxxyk.....",
            "......kxyk......",
            ".......kk.......",
        },
        ["coin"] = new[]
        {
            "................",
            ".....kkkkkk.....",
            "....kxxxxxxk....",
            "...kxzzxxxxyk...",
            "..kxzxxxxxxxyk..",
            "..kxzxxyyxxxyk..",
            "..kxxxyxxyxxyk..",
            "..kxxxyxxyxxyk..",
            "..kxxxxyyxxxyk..",
            "..kxxxxxxxxxyk..",
            "...kxxxxxxxyk...",
            "....kyyyyyyk....",
            ".....kkkkkk.....",
        },
        ["flag"] = new[]
        {
            "................",
            "...kk...........",
            "...kakkkkkk.....",
            "...kaxxxxxxk....",
            "...kazxxxxxxk...",
            "...kaxxxxxxxxk..",
            "...kaxxxxxxxk...",
            "...kayyyyyyk....",
            "...kakkkkkk.....",
            "...ka...........",
            "...ka...........",
            "...ka...........",
            "..kkakk.........",
            ".kssssssk.......",
            ".kkkkkkkk.......",
        },
        ["clock"] = new[]
        {
            "................",
            ".....kkkkkk.....",
            "....kxxxxxxk....",
            "...kxiiiiiixk...",
            "..kxiiikiiiixk..",
            "..kxiiikiiiixk..",
            "..kxiiikiiiixk..",
            "..kxiiikkkiixk..",
            "..kxiiiiiiiixk..",
            "..kxiiiiiiiixk..",
            "...kxiiiiiixk...",
            "....kyyyyyyk....",
            ".....kkkkkk.....",
        },
        ["scroll"] = new[]
        {
            "................",
            "..kkkkkkkkkkk...",
            ".kyxxxxxxxxxxk..",
            ".kykxxxxxxxxxk..",
            "..kxzzxxxxxxxk..",
            "..kxxxxzzxxxxk..",
            "..kxzxxxxxxxxk..",
            "..kxxzzxxxxxxk..",
            "..kxxxxxxxxxxk..",
            "..kxxxxxxxxxxk..",
            "..kxxxxxxxxxxk..",
            "..kxxxxxxxxxxk..",
            "..kxxxxxxxxxxyk.",
            "...kkkkkkkkkkyk.",
            "............kk..",
        },
        ["bolt"] = new[]
        {
            "................",
            ".........kkk....",
            "........kxxk....",
            ".......kxxk.....",
            "......kxxk......",
            ".....kxxkkkk....",
            "....kxzxxxxk....",
            "....kkkkxxk.....",
            ".......kxxk.....",
            "......kxxk......",
            ".....kxyk.......",
            "....kxyk........",
            "....kyk.........",
            "....kk..........",
        },
        ["eye"] = new[]
        {
            "................",
            "................",
            "................",
            ".....kkkkkk.....",
            "...kkiiiiiikk...",
            "..kiiixxxxiiik..",
            ".kiiixxkkxxiiik.",
            ".kiiixkzkkxiiik.",
            ".kiiixkkkkxiiik.",
            "..kiiixxxxiiik..",
            "...kkiiiiiikk...",
            ".....kkkkkk.....",
        },
        ["star"] = new[]
        {
            "................",
            ".......kk.......",
            "......kxxk......",
            "......kxxk......",
            ".kkkkkxzxxkkkkk.",
            ".kxxxxxzxxxxxyk.",
            "..kxxxxxxxxxyk..",
            "...kxxxxxxxyk...",
            "...kxxxxxxxyk...",
            "..kxxxykkxxxyk..",
            "..kxxyk..kxxyk..",
            ".kxyk......kxyk.",
            ".kkk........kkk.",
        },
        ["pick"] = new[]
        {
            "................",
            "...kkkkkkkk.....",
            "..kxxxxxxxxk....",
            ".kxzkkkkkkxxk...",
            ".kxk..kak..kxk..",
            ".kk...kak...kk..",
            "......kak.......",
            "......kak.......",
            "......kak.......",
            "......kak.......",
            "......kak.......",
            "......kak.......",
            ".....kSaSk......",
            ".....kkkkk......",
        },
        ["heart"] = new[]
        {
            "................",
            "................",
            "...kkk....kkk...",
            "..kxxxk..kxxxk..",
            ".kxzzxxkkxxxxyk.",
            ".kxzxxxxxxxxxyk.",
            ".kxxxxxxxxxxxyk.",
            "..kxxxxxxxxxyk..",
            "...kxxxxxxxyk...",
            "....kxxxxxyk....",
            ".....kxxxyk.....",
            "......kxyk......",
            ".......kk.......",
        },
        ["bomb"] = new[]
        {
            "................",
            "...........g....",
            "..........gk....",
            ".........kk.....",
            "......kkkkk.....",
            "....kkxxxxxkk...",
            "...kxzzxxxxxyk..",
            "..kxzxxxxxxxxyk.",
            "..kxxxxxxxxxxyk.",
            "..kxxxxxxxxxxyk.",
            "..kxxxxxxxxxxyk.",
            "...kxxxxxxxxyk..",
            "....kkyyyyykk...",
            "......kkkkk.....",
        },
        ["mirror"] = new[]
        {
            "................",
            ".....kkkkkk.....",
            "....kyyyyyyk....",
            "...kyxxxxxxyk...",
            "...kyxzixxxyk...",
            "...kyxixxxxyk...",
            "...kyxxxxxxyk...",
            "...kyxxxxxxyk...",
            "...kyxxxxxxyk...",
            "...kyxxxxxxyk...",
            "....kyyyyyyk....",
            ".....kkkkkk.....",
            ".......ka.......",
            ".....kkaakk.....",
            ".....kkkkkk.....",
        },
        ["arrow"] = new[]
        {
            "................",
            ".........kkk....",
            ".........kxxk...",
            "..........kxxk..",
            ".kkkkkkkkkkzxxk.",
            ".kaaaaaaaaaxxxxk",
            ".kkkkkkkkkkxxyk.",
            "..........kxyk..",
            ".........kxyk...",
            ".........kkk....",
        },
        ["die"] = new[]
        {
            "................",
            "..kkkkkkkkkkkk..",
            ".kxxxxxxxxxxxxk.",
            ".kxiixxxxxxiixk.",
            ".kxiixxxxxxiixk.",
            ".kxxxxxxxxxxxxk.",
            ".kxxxxxiixxxxxk.",
            ".kxxxxxiixxxxxk.",
            ".kxxxxxxxxxxxxk.",
            ".kxiixxxxxxiixk.",
            ".kxiixxxxxxiixk.",
            ".kyyyyyyyyyyyyk.",
            "..kkkkkkkkkkkk..",
        },
        ["dial"] = new[]
        {
            "................",
            ".....kkkkkk.....",
            "....kxxxxxxk....",
            "...kxiiiiiixk...",
            "..kxiiiiiirixk..",
            "..kxiiiiirriik..",
            "..kxiiikrriixk..",
            "..kxiiikkiiixk..",
            "..kxiiaakiiixk..",
            "..kxiaaiiiiixk..",
            "...kxiiiiiixk...",
            "....kyyyyyyk....",
            ".....kkkkkk.....",
        },
        ["wave"] = new[]
        {
            "................",
            "................",
            "................",
            "...kkk....kkk...",
            "..kxzxk..kxxxk..",
            ".kxxkxxkkxxkxxk.",
            "kxyk.kxxxxk.kxyk",
            "kyk...kyyk...kyk",
            "kk.....kk.....kk",
            "...kkk....kkk...",
            "..kxxxk..kxxxk..",
            ".kxxkxxkkxxkxxk.",
            "kxyk.kxxxxk.kxyk",
            "kyk...kyyk...kyk",
            "kk.....kk.....kk",
        },
    };

    /// <summary>id → (motif, primary, primary dark, accent).</summary>
    private static readonly Dictionary<string, (string motif, char x, char y, char z)> Templates = new()
    {
        // Chips
        ["prospector"] = ("pick", 'g', 'G', 'i'),
        ["odd_one"] = ("die", 'b', 'B', 'i'),
        ["even_keel"] = ("die", 'm', 'B', 'i'),
        ["long_shot"] = ("arrow", 'b', 'B', 'i'),
        ["clean_sweep"] = ("star", 'b', 'B', 'i'),
        // +Mult
        ["first_blood"] = ("star", 'r', 'R', 'i'),
        ["perfect_read"] = ("eye", 'r', 'R', 'i'),
        ["sharpshooter"] = ("arrow", 'r', 'R', 'i'),
        ["full_house"] = ("die", 'r', 'R', 'i'),
        ["centre_stage"] = ("dial", 'r', 'R', 'i'),
        ["steady_hand"] = ("clock", 'r', 'R', 'i'),
        // xMult
        ["monochrome"] = ("gem", 'a', 'S', 'i'),
        ["glass_heart"] = ("heart", 'w', 'W', 'i'),
        ["big_bang"] = ("bomb", 'r', 'R', 'i'),
        // Scaling
        ["fossil"] = ("pick", 'd', 'D', 'i'),
        ["pickaxe_collection"] = ("pick", 's', 'S', 'l'),
        ["bounty_hunter"] = ("flag", 'g', 'G', 'i'),
        ["rolling_stone"] = ("coin", 's', 'S', 'l'),
        ["snowball"] = ("coin", 'i', 'a', 'p'),
        ["ledger"] = ("scroll", 'p', 'a', 'k'),
        // Combo and time
        ["overclock"] = ("bolt", 'r', 'R', 'i'),
        ["tuning_fork"] = ("clock", 'b', 'B', 'i'),
        ["tempo_lock"] = ("bolt", 'b', 'B', 'i'),
        ["encore"] = ("star", 'v', 'V', 'i'),
        ["safety_net"] = ("heart", 'm', 'B', 'i'),
        // Flags
        ["calm_mind"] = ("flag", 'm', 'B', 'i'),
        ["mind_reader"] = ("eye", 'v', 'V', 'i'),
        // Economy
        ["flag_bearer"] = ("flag", 'r', 'R', 'i'),
        ["tip_jar"] = ("coin", 'g', 'G', 'i'),
        ["loan_shark"] = ("coin", 'r', 'R', 'i'),
        ["coupon"] = ("scroll", 'g', 'G', 'k'),
        ["golden_shovel"] = ("pick", 'g', 'G', 'i'),
        ["treasure_map"] = ("scroll", 'd', 'D', 'r'),
        ["planted_charges"] = ("bomb", 'g', 'G', 'i'),
        // Event synergy
        ["goggles"] = ("eye", 'd', 'D', 'i'),
        ["dune_rider"] = ("wave", 'd', 'D', 'i'),
        ["night_vision"] = ("eye", 'm', 'B', 'i'),
        ["life_jacket"] = ("wave", 'w', 'W', 'i'),
        ["photographic_memory"] = ("eye", 'a', 'S', 'i'),
        ["moon_pact"] = ("star", 'h', 'R', 'i'),
        ["seismograph"] = ("wave", 's', 'S', 'l'),
        // Position and copy
        ["mirror"] = ("mirror", 'w', 'W', 'i'),
        ["twin_engines"] = ("bolt", 'g', 'G', 'i'),
        ["leader"] = ("arrow", 'g', 'G', 'i'),
        ["anchor"] = ("arrow", 's', 'S', 'l'),
        ["minimalist"] = ("mirror", 'a', 'S', 'i'),
        // Risk
        ["blindfold"] = ("eye", 'S', 'k', 'a'),
        ["daredevil"] = ("flag", 'V', 'k', 'v'),
        ["hot_potato"] = ("bomb", 'd', 'G', 'i'),
        ["gamblers_coin"] = ("coin", 'v', 'V', 'i'),
        // Tile Charms
        ["charm_gold"] = ("gem", 'g', 'G', 'i'),
        ["charm_glass"] = ("gem", 'w', 'W', 'i'),
        ["charm_echo"] = ("gem", 'b', 'B', 'i'),
        ["charm_lucky"] = ("gem", 'm', 'B', 'i'),
        ["charm_steel"] = ("gem", 's', 'S', 'l'),
        // Tools
        ["metal_detector"] = ("dial", 's', 'S', 'i'),
        ["dynamite"] = ("bomb", 'r', 'R', 'i'),
        ["compass"] = ("dial", 'g', 'G', 'i'),
        ["time_stop"] = ("clock", 'v', 'V', 'i'),
        ["mulligan"] = ("heart", 'i', 'a', 'p'),
    };

    // 3×5 digits for the Survey Map icons.
    private static readonly string[] Digits =
    {
        "###,#.#,#.#,#.#,###", "..#,.##,..#,..#,..#", "###,..#,###,#..,###", "###,..#,.##,..#,###", "#.#,#.#,###,..#,..#",
        "###,#..,###,..#,###", "###,#..,###,#.#,###", "###,..#,..#,.#.,.#.", "###,#.#,###,#.#,###",
    };

    private static readonly Dictionary<string, string[]> Built = new();

    private static bool HasTemplate(string id) => Templates.ContainsKey(id) || MapNumber(id) >= 0;

    private static int MapNumber(string id) =>
        id.Length == 5 && id.StartsWith("map_", System.StringComparison.Ordinal) && id[4] is >= '0' and <= '8' ? id[4] - '0' : -1;

    private static bool TryTemplate(string id, out string[] rows)
    {
        if (Built.TryGetValue(id, out rows!)) return true;
        int map = MapNumber(id);
        (string motif, char x, char y, char z) t;
        if (map >= 0) t = ("scroll", 'p', 'a', 'G');
        else if (!Templates.TryGetValue(id, out t)) { rows = null!; return false; }
        var src = Motifs[t.motif];
        var grid = new char[16][];
        for (int r = 0; r < 16; r++)
        {
            grid[r] = new char[16];
            string line = r < src.Length ? src[r] : "";
            for (int c = 0; c < 16; c++)
            {
                char ch = c < line.Length ? line[c] : '.';
                grid[r][c] = ch switch { 'x' => t.x, 'y' => t.y, 'z' => t.z, _ => ch };
            }
        }
        if (map >= 0)
        {
            // The number, Ivory on a dark plate, bottom right of the scroll.
            var d = Digits[map].Split(',');
            for (int r = 0; r < 7; r++)
                for (int c = 0; c < 5; c++) grid[7 + r][8 + c] = 'k';
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 3; c++)
                    if (d[r][c] == '#') grid[8 + r][9 + c] = 'i';
        }
        rows = new string[16];
        for (int r = 0; r < 16; r++) rows[r] = new string(grid[r]);
        Built[id] = rows;
        return true;
    }
}
