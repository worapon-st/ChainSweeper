using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §7 UI components built from code: flat rounded panels with a 2 px Panel-edge border, buttons with a
/// 2 px bottom edge (press removes it), primary buttons in Gold with dark text, secondary in Panel-edge grey.
/// Text uses the ARTSTYLE §8 pixel fonts (<see cref="PixelFont"/>): the 16 px label cut by default, the 32 px title cut
/// for titles, the 11 px body cut wherever a control asks for a small size (<see cref="SetFontSize"/>). Style boxes are
/// drawn without anti-aliasing so corners stay whole pixels.
/// </summary>
public static class UiTheme
{
    public const string PrimaryButton = "PrimaryButton";
    public const string TitleLabel = "TitleLabel";
    public const string DimLabel = "DimLabel";
    public const int LabelSize = 16;   // ARTSTYLE §8 labels/buttons
    public const int TitleSize = 48;   // ARTSTYLE §8 big text
    public const int BodySize = 11;    // ARTSTYLE §8 body

    private static Theme? _theme;

    public static Theme Get() => _theme ??= Build();

    private static Theme Build()
    {
        var t = new Theme { DefaultFont = PixelFont.Label, DefaultFontSize = LabelSize };

        var panel = Box(Palette.Panel, 6);
        panel.BorderColor = Palette.PanelEdge;
        panel.SetBorderWidthAll(2);
        panel.ShadowColor = Palette.PanelShadow;
        panel.ShadowSize = 1;
        panel.ShadowOffset = new Vector2(0, 3);
        panel.SetContentMarginAll(20);
        t.SetStylebox("panel", "PanelContainer", panel);

        SetButton(t, "Button", Palette.PanelEdge, Palette.StoneLight, Palette.StoneDark, Palette.Ivory);
        t.SetTypeVariation(PrimaryButton, "Button");
        SetButton(t, PrimaryButton, Palette.Gold, new Color("#FFC867"), Palette.GoldDark, Palette.Panel);
        SetButton(t, "OptionButton", Palette.PanelEdge, Palette.StoneLight, Palette.StoneDark, Palette.Ivory);

        t.SetColor("font_color", "Label", Palette.Ivory);
        t.SetTypeVariation(TitleLabel, "Label");
        t.SetFontSize("font_size", TitleLabel, TitleSize);
        t.SetFont("font", TitleLabel, PixelFont.Title);
        t.SetColor("font_color", TitleLabel, Palette.Ivory);
        t.SetTypeVariation(DimLabel, "Label");
        t.SetColor("font_color", DimLabel, Palette.Ash);

        t.SetColor("font_color", "CheckButton", Palette.Ivory);
        t.SetColor("font_hover_color", "CheckButton", Palette.Ivory);
        t.SetColor("font_pressed_color", "CheckButton", Palette.Ivory);

        var track = Box(Palette.StoneDark, 3);
        track.SetContentMarginAll(3);
        t.SetStylebox("slider", "HSlider", track);
        var fill = Box(Palette.Ivory, 3);
        fill.SetContentMarginAll(3);
        t.SetStylebox("grabber_area", "HSlider", fill);
        t.SetStylebox("grabber_area_highlight", "HSlider", fill);
        return t;
    }

    private static StyleBoxFlat Box(Color bg, int radius)
    {
        var b = new StyleBoxFlat { BgColor = bg, AntiAliasing = false };
        b.SetCornerRadiusAll(radius);
        return b;
    }

    private static void SetButton(Theme t, string type, Color normal, Color hover, Color edge, Color text)
    {
        StyleBoxFlat Make(Color bg, int edgePx)
        {
            var b = Box(bg, 4);
            b.BorderColor = edge;
            b.BorderWidthBottom = edgePx;   // raised look; pressed = flat (ARTSTYLE §7)
            b.ContentMarginLeft = b.ContentMarginRight = 18;
            b.ContentMarginTop = 8;
            b.ContentMarginBottom = 8 + 2 - edgePx; // keep the label still when the edge disappears
            return b;
        }
        t.SetStylebox("normal", type, Make(normal, 2));
        t.SetStylebox("hover", type, Make(hover, 2));
        t.SetStylebox("pressed", type, Make(edge, 0));
        t.SetStylebox("hover_pressed", type, Make(edge, 0));
        t.SetStylebox("disabled", type, Make(Palette.StoneDark, 0));
        var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Palette.Ivory, AntiAliasing = false };
        focus.SetBorderWidthAll(2);
        focus.SetCornerRadiusAll(4);
        t.SetStylebox("focus", type, focus);
        t.SetColor("font_color", type, text);
        t.SetColor("font_hover_color", type, text);
        t.SetColor("font_pressed_color", type, text);
        t.SetColor("font_hover_pressed_color", type, text);
        t.SetColor("font_focus_color", type, text);
    }

    /// <summary>A small text size on a control: the matching pixel cut (body ≤ 13 px), never a scaled font.</summary>
    public static void SetFontSize(Control c, int size)
    {
        c.AddThemeFontSizeOverride("font_size", size);
        c.AddThemeFontOverride("font", PixelFont.For(size));
    }

    public static Button MakeButton(string text, bool primary = false)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(220, 0), FocusMode = Control.FocusModeEnum.All };
        if (primary) b.ThemeTypeVariation = PrimaryButton;
        return b;
    }

    /// <summary>A full-screen dim behind a menu (covers the extra space that stretch "expand" adds too).</summary>
    public static ColorRect MakeDim(Color color) => new()
    {
        Color = color,
        Position = new Vector2(-4096, -4096),
        Size = new Vector2(8192 + WindowFit.BaseWidth, 8192 + WindowFit.BaseHeight),
        MouseFilter = Control.MouseFilterEnum.Stop,
    };

    /// <summary>A panel centred in the 960×540 base, holding a vertical stack.</summary>
    public static VBoxContainer MakeCentredPanel(Control root, int width)
    {
        var centre = new CenterContainer { Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight) };
        root.AddChild(centre);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0) };
        centre.AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        panel.AddChild(box);
        return box;
    }
}
