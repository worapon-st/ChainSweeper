using System.Collections.Generic;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §13 icons. A PNG in res://assets/icons/ (ASSETBUILD.md pipeline) wins when one ships for the id and size;
/// otherwise the pixel-string fallback below: 16×16 item and consumable icons (keyed by their
/// JSON id) that <see cref="Get"/> pre-scales ×2 at build time into the 32×32 icon (ARTSTYLE §7), plus the 1× HUD
/// heart, coin and the 16×16 mouse cursor (ARTSTYLE §11). Letters are palette roles, so a colour-blind preset
/// recolours Chips / Mult ink too. Legend: k outline, i Ivory, a Ash, s/S/l Stone / dark / light, p Paper, b/B Chips,
/// r/R Mult, g/G Gold, v/V Violet, m Mint, h Heart, d/D Sand, w/W water light / water.
/// </summary>
public static partial class IconArt
{
    private static readonly Dictionary<(string, int, int), ImageTexture> Cache = new();

    public static bool Has(string id) => Art.ContainsKey(id) || HasTemplate(id);

    /// <summary>The icon at an integer pre-scale (1 or 2), drawn 1:1 afterwards; null for an unknown id.</summary>
    public static ImageTexture? Get(string id, int scale = 1)
    {
        var key = (id, scale, Palette.Version);
        if (Cache.TryGetValue(key, out var t)) return t;
        var img = Image(id, scale);
        if (img is null) return null;
        t = ImageTexture.CreateFromImage(img);
        Cache[key] = t;
        return t;
    }

    /// <summary>The icon as an image at an integer pre-scale (card frames blend it in).</summary>
    public static Image? Image(string id, int scale)
    {
        var png = PngImage(id, scale);
        if (png is not null) return png;
        if (!Art.TryGetValue(id, out var rows) && !TryTemplate(id, out rows)) return null;
        int w = rows[0].Length, h = rows.Length;
        var img = global::Godot.Image.CreateEmpty(w * scale, h * scale, false, global::Godot.Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!TryColor(rows[y][x], out var c)) continue;
                img.FillRect(new Rect2I(x * scale, y * scale, scale, scale), c);
            }
        return img;
    }

    // ASSETBUILD.md: hand-made icons from the pixel-filter pipeline. <id>.png is the 32×32 cut (scale 2),
    // <id>_16.png the 16×16 cut (scale 1); each size is its own drawing, never a rescale (ARTSTYLE §4.1).
    private const string IconDir = "res://assets/icons/";
    private static readonly Dictionary<string, Image?> PngSource = new();

    /// <summary>The PNG icon for this id and scale, recoloured to the live colour-blind preset; null if none ships.</summary>
    private static Image? PngImage(string id, int scale)
    {
        string path = scale == 2 ? $"{IconDir}{id}.png" : scale == 1 ? $"{IconDir}{id}_16.png" : "";
        if (path.Length == 0) return null;
        if (!PngSource.TryGetValue(path, out var src))
        {
            src = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path)?.GetImage() : null;
            if (src is not null && src.GetFormat() != global::Godot.Image.Format.Rgba8) src.Convert(global::Godot.Image.Format.Rgba8);
            PngSource[path] = src;
        }
        if (src is null) return null;
        var img = (Image)src.Duplicate();
        RemapMeaningColours(img);
        return img;
    }

    /// <summary>
    /// The PNGs are authored in the default ARTSTYLE §3 palette, so a colour-blind preset (ARTSTYLE §12) swaps the
    /// exact default Chips / Mult pixels for the preset's, the same as the letter-coded icons get.
    /// </summary>
    private static void RemapMeaningColours(Image img)
    {
        if (Palette.Mode == Palette.ColorBlindMode.Off) return;
        uint chip = Palette.DefaultChip.ToRgba32(), chipDark = Palette.DefaultChipDark.ToRgba32();
        uint mult = Palette.DefaultMult.ToRgba32(), multDark = Palette.DefaultMultDark.ToRgba32();
        int w = img.GetWidth(), h = img.GetHeight();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                uint c = img.GetPixel(x, y).ToRgba32();
                if (c == chip) img.SetPixel(x, y, Palette.Chip);
                else if (c == chipDark) img.SetPixel(x, y, Palette.ChipDark);
                else if (c == mult) img.SetPixel(x, y, Palette.Mult);
                else if (c == multDark) img.SetPixel(x, y, Palette.MultDark);
            }
    }

    private static bool TryColor(char ch, out Color c)
    {
        c = ch switch
        {
            'k' => Palette.PanelShadow,
            'i' => Palette.Ivory,
            'a' => Palette.Ash,
            's' => Palette.Stone,
            'S' => Palette.StoneDark,
            'l' => Palette.StoneLight,
            'p' => Palette.Paper,
            'b' => Palette.Chip,
            'B' => Palette.ChipDark,
            'r' => Palette.Mult,
            'R' => Palette.MultDark,
            'g' => Palette.Gold,
            'G' => Palette.GoldDark,
            'v' => Palette.Violet,
            'V' => Palette.VioletDark,
            'm' => Palette.Mint,
            'h' => Palette.Heart,
            'd' => Palette.Sand,
            'D' => Palette.SandDark,
            'w' => Palette.WaterLight,
            'W' => Palette.Water,
            _ => new Color(0, 0, 0, 0),
        };
        return ch != '.';
    }

    private static readonly Dictionary<string, string[]> Art = new()
    {
        ["shovel"] = new[]
        {
            "................",
            "............kk..",
            "...........kGGk.",
            "..........kGgGk.",
            ".........kGgGk..",
            "........kGgGk...",
            ".......kGgGk....",
            "..kk..kGgGk.....",
            ".kllkkGgGk......",
            "klllllkGk.......",
            "kllillllk.......",
            "klillllk........",
            ".klllllk........",
            "..klllk.........",
            "...kkk..........",
            "................",
        },
        ["big_numbers"] = new[]
        {
            "................",
            ".kkkkkkkkkkkkkk.",
            ".kppppppppppppk.",
            ".kppkkkkkkkkppk.",
            ".kppkbbbbbbkppk.",
            ".kppkbkkkkbkppk.",
            ".kppkbkppkbkppk.",
            ".kppkbbbbbbkppk.",
            ".kppkbkkkkbkppk.",
            ".kppkbkppkbkppk.",
            ".kppkbbbbbbkppk.",
            ".kppkkkkkkkkppk.",
            ".kppppppppppppk.",
            ".kaaaaaaaaaaaak.",
            ".kkkkkkkkkkkkkk.",
            "................",
        },
        ["landslide"] = new[]
        {
            "...........kkk..",
            "..........klssk.",
            "..........kssSk.",
            "...........kkk..",
            ".....kkkk.......",
            "....klsssk......",
            "....kssssk......",
            "....kSssSk......",
            ".....kkkk.......",
            ".kkkk......kkkk.",
            "klsssk....klsssk",
            "ksssssk..kssssSk",
            "kSsssSk..kSsssSk",
            ".kkkkk....kkkkk.",
            "dddddddddddddddd",
            "DDDDDDDDDDDDDDDD",
        },
        ["chord_master"] = new[]
        {
            "................",
            ".kkkk.kkkk.kkkk.",
            ".kppk.kppk.kppk.",
            ".kppk.kppk.kppk.",
            ".kkkk.kkkk.kkkk.",
            "................",
            ".kkkk.kkkk.kkkk.",
            ".kppk.kbbk.kppk.",
            ".kppk.kbbk.kppk.",
            ".kkkk.kkkk.kkkk.",
            "................",
            ".kkkk.kkkk.kkkk.",
            ".kppk.kppk.kppk.",
            ".kppk.kppk.kppk.",
            ".kkkk.kkkk.kkkk.",
            "................",
        },
        ["hex_key"] = new[]
        {
            "................",
            ".....kkkk.......",
            "....kggggk......",
            "...kggkkggk.....",
            "...kgk..kgk.....",
            "...kggkkggk.....",
            "....kggggk......",
            ".....kggk.......",
            ".....kggk.......",
            ".....kgggkk.....",
            ".....kggggk.....",
            ".....kggkk......",
            ".....kgggk......",
            ".....kggk.......",
            "......kk........",
            "................",
        },
        ["corner_store"] = new[]
        {
            "iiiiiiiiiiiiii..",
            "ikkkkkkkkkkkki..",
            "ikggggkkssssk...",
            "ikgkgGkksssSk...",
            "ikggkgkkssssk...",
            "ikGkggkksssSk...",
            "ikggggkkkkkkk...",
            "ikkkkkkkssssk...",
            "ikssssksssssk...",
            "iksssSksssSSk...",
            "ikssssksssssk...",
            "iksssSksssSSk...",
            "ikkkkkkkkkkkk...",
            "ii..............",
            "................",
            "................",
        },
        ["sand_sifter"] = new[]
        {
            "................",
            "...d...d..d.....",
            ".....d....d..d..",
            ".kkkkkkkkkkkkkk.",
            ".kGGGGGGGGGGGGk.",
            "..kGkGkGkGkGkk..",
            "...kGGGGGGGGk...",
            "....kkkkkkkk....",
            "......d..d......",
            ".......d.d......",
            "......d...d.....",
            ".......d........",
            "....dddddddd....",
            "...dDDDDDDDDd...",
            "..dDDDDDDDDDDd..",
            "................",
        },
        ["metronome"] = new[]
        {
            "................",
            ".......kk.......",
            "......kGGk......",
            "......kGGk..k...",
            ".....kGGGGkkik..",
            ".....kGGGkkik...",
            "....kGGGGkik....",
            "....kGGGkikk....",
            "...kGGGGkiGGk...",
            "...kGGGkiGGGk...",
            "..kGGGGkGGGGGk..",
            "..kGGGGGGGGGGk..",
            ".kGGGGGGGGGGGGk.",
            ".kkkkkkkkkkkkkk.",
            ".kGGGGGGGGGGGGk.",
            ".kkkkkkkkkkkkkk.",
        },
        ["pair_up"] = new[]
        {
            "................",
            "................",
            ".kkkkkk.kkkkkk..",
            ".kppppk.kppppk..",
            ".kpbbpk.kpbbpk..",
            ".kppbpk.kppbpk..",
            ".kpbppk.kpbppk..",
            ".kpbbpk.kpbbpk..",
            ".kppppk.kppppk..",
            ".kkkkkk.kkkkkk..",
            "................",
            "...rr.....rr....",
            "..r..r...r..r...",
            "..r..rrrrr..r...",
            "...rr.....rr....",
            "................",
        },
        ["lucky_seven"] = new[]
        {
            "................",
            ".kkkkkkkkkkkkkk.",
            ".kppppppppppppk.",
            ".kprrrrrrrrrppk.",
            ".kprrrrrrrrrppk.",
            ".kppppppprrrppk.",
            ".kpppppprrrpppk.",
            ".kppppprrrppppk.",
            ".kpppprrrpppppk.",
            ".kpppprrrpppppk.",
            ".kppprrrppppppk.",
            ".kppprrrppppppk.",
            ".kppppppppppppk.",
            ".kaaaaaaaaaaaak.",
            ".kkkkkkkkkkkkkk.",
            "................",
        },
        ["fog_lamp"] = new[]
        {
            ".......kk.......",
            "......k..k......",
            ".....kkkkkk.....",
            "....kGGGGGGk....",
            "....kkkkkkkk....",
            "....kiggggik....",
            "...akggiiggka...",
            "..a.kgiiiigk.a..",
            "....kgiiiigk....",
            "..a.kggiiggk.a..",
            "...akiggggika...",
            "....kkkkkkkk....",
            "....kGGGGGGk....",
            ".....kkkkkk.....",
            "................",
            "................",
        },
        ["hot_streak"] = new[]
        {
            ".......r........",
            ".......rr.......",
            "......rrr.......",
            "......rrrr...r..",
            ".....rrrrr..rr..",
            "..r..rrgrrr.rr..",
            "..rr.rrggrrrrr..",
            "..rrrrrggrrrrr..",
            ".rrrrrgggrrrrrr.",
            ".rrrrggggggrrrr.",
            ".rrrgggiiggggrr.",
            ".rrggiiiiiiggrr.",
            "..rggiiiiiiggr..",
            "..rrgggiigggrr..",
            "...rrrggggrrr...",
            ".....rrrrrr.....",
        },
        ["defusers_calm"] = new[]
        {
            "................",
            ".......k........",
            "......kak.......",
            "..k...kak...k...",
            "...kkkkkkkkk....",
            "...kSSSSSSSk....",
            "..kSSlSSSSSSk...",
            ".kkSlSSmmSSSkk..",
            "..kSSSSmmSSSk...",
            "..kSSSmmmmSSk...",
            "..kSSmmSSmmSk...",
            "...kSSSSSSSk....",
            "...kkkkkkkkk....",
            "..k...kkk...k...",
            ".......k........",
            "................",
        },
        ["glass_cannon"] = new[]
        {
            "................",
            "................",
            "..........kkkk..",
            "........kkwwwwk.",
            "......kkwwiwwwk.",
            "....kkwwwiwwwwk.",
            "...kwwwwiwwwwk..",
            "..kwwwiwwwwwk...",
            "..kwwiwwwwkk....",
            "..kwwwwwkk......",
            "...kkkkk........",
            "...kGGk.........",
            "..kGGGGk........",
            "..kGkkGk........",
            "...k..k.........",
            "................",
        },
        ["hourglass"] = new[]
        {
            ".kkkkkkkkkkkkkk.",
            ".kGGGGGGGGGGGGk.",
            ".kkkkkkkkkkkkkk.",
            "..kddddddddddk..",
            "...kddddddddk...",
            "....kddddddk....",
            ".....kddddk.....",
            "......kddk......",
            "......kidk......",
            ".....kiiidk.....",
            "....kiiiidik....",
            "...kiiiddddik...",
            "..kiidddddddik..",
            ".kkkkkkkkkkkkkk.",
            ".kGGGGGGGGGGGGk.",
            ".kkkkkkkkkkkkkk.",
        },
        ["second_wind"] = new[]
        {
            "................",
            "..mmmmmm........",
            ".m......m.......",
            "........m.......",
            "...mmmmm........",
            "................",
            ".mmmmmmmmm......",
            "..........m.....",
            ".......kk..kk...",
            "......khhkkhhk..",
            "......khhhhhhk..",
            "......khihhhhk..",
            ".......khhhhk...",
            "........khhk....",
            ".........kk.....",
            "................",
        },
        ["spare_heart"] = new[]
        {
            "................",
            "..kkk...kkk.....",
            ".khhhk.khhhk....",
            "khhihhkhhhhhk...",
            "khihhhhhhhhhk...",
            "khhhhhhhhhhhk...",
            ".khhhhhhhhhk....",
            "..khhhhhhhk.....",
            "...khhhhhk..kk..",
            "....khhhk..kmmk.",
            ".....khk..kkmmkk",
            "......k...kmmmmk",
            "..........kkmmkk",
            "...........kmmk.",
            "............kk..",
            "................",
        },
        ["piggy_bank"] = new[]
        {
            "................",
            ".......kkkk.....",
            "......kGggGk....",
            ".......kkkk.....",
            "...kkkkkkkkkk...",
            "..khhhhhhhhhhk..",
            ".khhhkkkkhhhhkk.",
            ".khhhhhhhhhhhhhk",
            "khhhhhhhhhhkhhhk",
            "khhihhhhhhhhhhhk",
            ".khhhhhhhhhhhhk.",
            ".khhhhhhhhhhhk..",
            "..khhhhhhhhhhk..",
            "..khhk...khhk...",
            "..kkkk...kkkk...",
            "................",
        },
        ["dowsing_rod"] = new[]
        {
            "................",
            ".kk.........kk..",
            ".kGk.......kGk..",
            "..kGk.....kGk...",
            "...kGk...kGk....",
            "....kGk.kGk.....",
            ".....kGkGk......",
            "......kGGk......",
            "......kGGk......",
            "......kGGk......",
            "......kGGk......",
            "......kGGk......",
            "....m.kGGk.m....",
            "...m..kkkk..m...",
            "....mm....mm....",
            "......mmmm......",
        },
        ["chain_reactor"] = new[]
        {
            "................",
            "..kkkk..........",
            ".kggggk.........",
            "kggkkggk........",
            "kgk..kgkk.......",
            "kggkkkvvvk......",
            ".kgggkvkkvk.....",
            "..kkkvk..vk.....",
            ".....vkkkggk....",
            ".....kvvkkkgk...",
            "......kkkgk.kgk.",
            ".........kgkkgk.",
            "..........kgggk.",
            "...........kkk..",
            "................",
            "................",
        },
        ["scan"] = new[]
        {
            "................",
            "...kkkkk........",
            "..kwwwwwk.......",
            ".kwiwwwwwk......",
            ".kwwwmwwwk......",
            ".kwwmmmwwk......",
            ".kwwwmwwwk......",
            ".kwwwwwwwk......",
            "..kwwwwwk.......",
            "...kkkkkkk......",
            "........kGk.....",
            ".........kGk....",
            "..........kGk...",
            "...........kGk..",
            "............kk..",
            "................",
        },
        ["freeze"] = new[]
        {
            ".......ii.......",
            "....i..ii..i....",
            ".....i.ii.i.....",
            "......iiii......",
            ".i....iwwi....i.",
            "..i...iwwi...i..",
            "...iiiiwwiiii...",
            "iiiiwwwwwwwwiiii",
            "iiiiwwwwwwwwiiii",
            "...iiiiwwiiii...",
            "..i...iwwi...i..",
            ".i....iwwi....i.",
            "......iiii......",
            ".....i.ii.i.....",
            "....i..ii..i....",
            ".......ii.......",
        },
        ["double_down"] = new[]
        {
            "................",
            ".kkkkkkkkkkkkkk.",
            ".kRRRRRRRRRRRRk.",
            ".kRrrrrrrrrrrRk.",
            ".kRrirrriiiirRk.",
            ".kRrrirrrrirrRk.",
            ".kRrrrirriirrRk.",
            ".kRrrirrirrrrRk.",
            ".kRrirrriiiirRk.",
            ".kRrrrrrrrrrrRk.",
            ".kRRRRRRRRRRRRk.",
            ".kkkkkkkkkkkkkk.",
            "................",
            "................",
            "................",
            "................",
        },
        ["reroll_weather"] = new[]
        {
            "................",
            ".....kkkk.......",
            "....kiiiik.kk...",
            "..kkiiiiiikiik..",
            ".kiiiiiiiiiiiik.",
            "kiiiiiiiiiiiiiik",
            "kaiiiiiiiiiiiiak",
            ".kaaaaaaaaaaaak.",
            "..kkkkkkkkkkkk..",
            "................",
            "....vvvv........",
            "...v....v..v....",
            "...v.....vvv....",
            "...v.......v....",
            "....vvvvvv......",
            "................",
        },
        ["heart"] = new[]
        {
            ".kkk...kkk..",
            "khhhk.khhhk.",
            "khihhkhhhhhk",
            "khhhhhhhhhhk",
            ".khhhhhhhhk.",
            "..khhhhhhk..",
            "...khhhhk...",
            "....khhk....",
            ".....kk.....",
        },
        ["heart_empty"] = new[]
        {
            ".kkk...kkk..",
            "kSSSk.kSSSk.",
            "kSSSSkSSSSSk",
            "kSSSSSSSSSSk",
            ".kSSSSSSSSk.",
            "..kSSSSSSk..",
            "...kSSSSk...",
            "....kSSk....",
            ".....kk.....",
        },
        ["coin"] = new[]
        {
            "...kkkkk...",
            "..kgggggk..",
            ".kggGGGggk.",
            "kggGgggGggk",
            "kggGgggggGk",
            "kgggGGGgggk",
            "kgggggggGgk",
            "kggGgggGggk",
            ".kggGGGggk.",
            "..kgggggk..",
            "...kkkkk...",
        },
        ["cursor"] = new[]
        {
            "......kkk.......",
            "......kik.......",
            "......kik.......",
            "......kik.......",
            "......kik.......",
            "......kkk.......",
            "kkkkkk...kkkkkk.",
            "kiiiik.i.kiiiik.",
            "kkkkkk...kkkkkk.",
            "......kkk.......",
            "......kik.......",
            "......kik.......",
            "......kik.......",
            "......kik.......",
            "......kkk.......",
            "................",
        },
    };
}
