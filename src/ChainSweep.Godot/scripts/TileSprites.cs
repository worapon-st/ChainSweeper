using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>One pre-drawn tile sprite set (ARTSTYLE §13 tiles/{rect,hex}/{L,M,S}); built by <see cref="TileArt"/>.</summary>
public sealed class TileSprites
{
    public int W, H, DigitHeight;
    public bool Hex;
    public ImageTexture Hidden = null!, HiddenHover = null!, Pressed = null!;
    public ImageTexture Revealed = null!, RevealedAlt = null!, Fog = null!, FogAlt = null!;
    public ImageTexture Squash = null!, Flash = null!, Sand = null!, SandAlt = null!;
    public ImageTexture Mine = null!, MineDefused = null!, Flag = null!, Cross = null!;
    /// <summary>White tile shape (tinted overlays) and its white 2 px inner border (glows, flashes).</summary>
    public ImageTexture Mask = null!, Outline = null!;
    /// <summary>White digits 1–8 by number; index 0 is "?".</summary>
    public readonly ImageTexture[] Digits = new ImageTexture[9];
    /// <summary>Black 1 px outlines of <see cref="Digits"/> (2 px larger, drawn 1 px up-left): high-contrast tiles.</summary>
    public readonly ImageTexture[] DigitOutline = new ImageTexture[9];

    /// <summary>Draws digit <paramref name="n"/> centred in the tile box at <paramref name="topLeft"/>.</summary>
    public void DrawDigit(CanvasItem ci, Vector2 topLeft, int n, Color color)
    {
        var tex = Digits[n];
        var at = new Vector2(topLeft.X + (W - tex.GetWidth()) / 2, topLeft.Y + (H - DigitHeight) / 2);
        if (Palette.HighContrast) ci.DrawTexture(DigitOutline[n], at - Vector2.One);
        ci.DrawTexture(tex, at, color);
    }
}
