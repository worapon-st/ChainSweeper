using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §2: integer scaling only. The windowed size is always an integer multiple of the 960×540 base; the
/// default ("auto") is the largest multiple whose window, including its title bar and borders, fits the usable
/// area of the current screen (taskbar excluded), falling back to ×1. Fullscreen uses the whole screen and lets
/// the "integer" stretch mode pick the scale, with the background filling the rest.
/// </summary>
public static class WindowFit
{
    public const int BaseWidth = 960;   // ARTSTYLE §2 base resolution
    public const int BaseHeight = 540;

    /// <summary>Fallback for the title bar + borders before the window has been shown (Windows 11 at 100%).</summary>
    private static readonly Vector2I DefaultDecorations = new(16, 39);

    private static bool IsHeadless => DisplayServer.GetName() == "headless";

    /// <summary>Largest integer scale whose decorated window fits the usable screen area (≥ 1).</summary>
    public static int MaxScale(Window window)
    {
        if (IsHeadless) return 1;
        Rect2I usable = DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
        Vector2I deco = window.GetSizeWithDecorations() - window.Size;
        if (deco.X <= 0 && deco.Y <= 0) deco = DefaultDecorations; // not shown yet: decorations unknown
        int sx = (usable.Size.X - deco.X) / BaseWidth;
        int sy = (usable.Size.Y - deco.Y) / BaseHeight;
        return Mathf.Max(1, Mathf.Min(sx, sy));
    }

    /// <summary>The windowed scale the settings ask for, clamped to what fits.</summary>
    public static int ResolveScale(Window window, int requested)
    {
        int max = MaxScale(window);
        return requested <= 0 ? max : Mathf.Clamp(requested, 1, max);
    }

    public static void Apply(Window window, GameSettings settings)
    {
        if (IsHeadless) return;
        if (settings.Fullscreen)
        {
            window.Mode = Window.ModeEnum.Fullscreen;
            return;
        }
        if (window.Mode != Window.ModeEnum.Windowed) window.Mode = Window.ModeEnum.Windowed;
        int scale = ResolveScale(window, settings.WindowScale);
        var size = new Vector2I(BaseWidth * scale, BaseHeight * scale);
        window.MinSize = new Vector2I(BaseWidth, BaseHeight);
        window.Size = size;
        // Centre inside the usable area (not the full screen) so the title bar never hides under the taskbar.
        Rect2I usable = DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
        Vector2I deco = window.GetSizeWithDecorations() - window.Size;
        if (deco.X <= 0 && deco.Y <= 0) deco = DefaultDecorations;
        Vector2I outer = size + deco;
        Vector2I pos = usable.Position + (usable.Size - outer) / 2 + new Vector2I(deco.X / 2, deco.Y - deco.X / 2);
        window.Position = new Vector2I(Mathf.Max(usable.Position.X, pos.X), Mathf.Max(usable.Position.Y, pos.Y));
    }
}
