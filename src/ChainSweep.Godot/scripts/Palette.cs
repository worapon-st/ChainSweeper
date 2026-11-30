using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §3. Colour = meaning: Chips blue, Mult red, Gold money, Violet rare/boss.
/// ARTSTYLE §12: a colour-blind preset remaps Chips, Mult and the number colours (<see cref="Apply"/>); everything
/// else stays. <see cref="Version"/> changes on every remap so pre-drawn sprites (tiles, cards) rebuild.
/// </summary>
public static class Palette
{
    public static readonly Color FeltDark = new("#14211F");
    public static readonly Color FeltLight = new("#1F3430");
    public static readonly Color FeltGlow = new("#2A4A43");
    public static readonly Color Panel = new("#1A1F24");
    public static readonly Color PanelEdge = new("#2E363E");
    public static readonly Color PanelShadow = new("#0F1215");
    public static readonly Color Stone = new("#4A5560");
    public static readonly Color StoneDark = new("#333C45");
    public static readonly Color StoneLight = new("#5E6B77");
    public static readonly Color Paper = new("#DCD6C8");
    public static readonly Color PaperAlt = new("#D3CDBE");
    public static readonly Color Ivory = new("#F4F1EA");
    public static readonly Color Ash = new("#8C949C");
    public static readonly Color Gold = new("#F5B143");
    public static readonly Color GoldDark = new("#B07A1E");
    public static readonly Color Mint = new("#5FD39A");
    public static readonly Color Heart = new("#FF4D6D");
    public static readonly Color Violet = new("#8E6BD8");     // rare / boss (ARTSTYLE §3)
    public static readonly Color VioletDark = new("#5B3F9E");
    public static readonly Color MineBody = new("#1A1F24");
    public static readonly Color MineDefused = new("#6C737A");
    // Environment events (ARTSTYLE §4.2).
    public static readonly Color Sand = new("#C9A66B");
    public static readonly Color SandDark = new("#9E7F45");
    public static readonly Color Water = new("#2F6FA8");
    public static readonly Color WaterLight = new("#6FB0E8");
    public static readonly Color BloodMoon = new("#3A1418");
    // ARTSTYLE §12 high-contrast tiles: hidden solid dark, revealed solid white, numbers with a black outline.
    public static readonly Color ContrastHidden = new("#0B0D10");
    public static readonly Color ContrastHiddenHover = new("#2A3038");
    public static readonly Color ContrastRevealed = new("#FFFFFF");
    public static readonly Color ContrastGap = new("#8C949C");
    public static readonly Color Black = new("#000000");

    /// <summary>ARTSTYLE §12 colour-blind presets (Settings index).</summary>
    public enum ColorBlindMode { Off, Deuteranopia, Protanopia, Tritanopia }

    public static readonly string[] ColorBlindNames = { "Off", "Deuteranopia", "Protanopia", "Tritanopia" };

    private static readonly Color[][] NumberSets =
    {
        // ARTSTYLE §3 default.
        new Color[] { new("#000000"), new("#1F6FD1"), new("#2E9B4F"), new("#D7263D"), new("#5B3F9E"), new("#8C2F1B"), new("#16857F"), new("#1A1F24"), new("#6C737A") },
        // Deuteranopia / protanopia: no red-green pairs (blue, orange, vermillion, purple, brown, sky).
        new Color[] { new("#000000"), new("#0057B8"), new("#B86E00"), new("#C0392B"), new("#5B3F9E"), new("#6B4423"), new("#2C8FBF"), new("#1A1F24"), new("#6C737A") },
        new Color[] { new("#000000"), new("#0057B8"), new("#A86400"), new("#B8005C"), new("#5B3F9E"), new("#5E4A1E"), new("#2C8FBF"), new("#1A1F24"), new("#6C737A") },
        // Tritanopia: no blue-green / yellow-violet pairs (red, teal, magenta, black).
        new Color[] { new("#000000"), new("#D7263D"), new("#00897B"), new("#AD1457"), new("#3E2723"), new("#E65100"), new("#455A64"), new("#1A1F24"), new("#6C737A") },
    };

    // Chips / dark, Mult / dark per preset (chips and mult also differ by position and the "×" sign).
    private static readonly Color[] ChipSet = { new("#009DFF"), new("#3DA5FF"), new("#3DA5FF"), new("#00B5AD") };
    private static readonly Color[] ChipDarkSet = { new("#0067A8"), new("#1B66B0"), new("#1B66B0"), new("#007A73") };
    private static readonly Color[] MultSet = { new("#FE5F55"), new("#E8731A"), new("#F07D1E"), new("#FF4F8B") };
    private static readonly Color[] MultDarkSet = { new("#B23A33"), new("#A34F0E"), new("#A85612"), new("#B02A5C") };

    public static Color Chip { get; private set; } = ChipSet[0];
    public static Color ChipDark { get; private set; } = ChipDarkSet[0];
    public static Color Mult { get; private set; } = MultSet[0];
    public static Color MultDark { get; private set; } = MultDarkSet[0];

    // ARTSTYLE §3 defaults, which hand-drawn PNGs are authored in (IconArt remaps them to the live preset).
    public static Color DefaultChip => ChipSet[0];
    public static Color DefaultChipDark => ChipDarkSet[0];
    public static Color DefaultMult => MultSet[0];
    public static Color DefaultMultDark => MultDarkSet[0];

    /// <summary>Index = number (0 unused).</summary>
    public static Color[] Numbers { get; private set; } = NumberSets[0];

    public static ColorBlindMode Mode { get; private set; }
    public static bool HighContrast { get; private set; }

    /// <summary>Bumped on every change; caches of pre-drawn sprites key on it.</summary>
    public static int Version { get; private set; }

    public static void Apply(ColorBlindMode mode, bool highContrast)
    {
        int i = Mathf.Clamp((int)mode, 0, NumberSets.Length - 1);
        if ((int)Mode == i && HighContrast == highContrast && Version > 0) return;
        Mode = (ColorBlindMode)i;
        HighContrast = highContrast;
        Chip = ChipSet[i];
        ChipDark = ChipDarkSet[i];
        Mult = MultSet[i];
        MultDark = MultDarkSet[i];
        Numbers = NumberSets[i];
        Version++;
    }

    /// <summary>Combo tier colours by tier index (ARTSTYLE §3): Ash, Mint, Chips, Mult, Gold; extra tiers repeat Gold.</summary>
    public static Color Tier(int index) => index switch
    {
        <= 0 => Ash,
        1 => Mint,
        2 => Chip,
        3 => Mult,
        _ => Gold,
    };
}
