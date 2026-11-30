using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// The Gentle-seed leaf (GAMELOGIC §11.2): a 10×10 pixel leaf drawn from whole-pixel rects in Mint, so it stays crisp
/// at integer scale without a sprite (placeholder until the M9 icon sheet).
/// </summary>
public sealed partial class LeafIcon : Control
{
    // Rows of the leaf, top to bottom: (x, width) in base px.
    private static readonly (int X, int W)[] Rows =
    {
        (6, 3), (4, 5), (3, 6), (2, 6), (2, 5), (1, 5), (1, 4), (2, 2), (1, 1), (0, 1),
    };

    public override void _Draw()
    {
        for (int y = 0; y < Rows.Length; y++)
            DrawRect(new Rect2(Rows[y].X, y + 1, Rows[y].W, 1), Palette.Mint);
        DrawRect(new Rect2(3, 6, 1, 1), Palette.FeltDark); // the vein
        DrawRect(new Rect2(5, 4, 1, 1), Palette.FeltDark);
    }
}
