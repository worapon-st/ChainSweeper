using ChainSweep.Core;
using ChainSweep.Core.Board;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// M8 Endless Field minimap (ARTSTYLE §6 right column: it takes the event card's place, the field has no events):
/// 120 × 120 px, one pixel per tile, centred on the view. Open ground is paper, closed stone, flags Mult, caches Gold,
/// never-generated ground felt; the start tile and the view rectangle are outlined. Drawn into an
/// <see cref="ImageTexture"/> (nearest filtering) and rebuilt only when the field or the view moved, at most every
/// <see cref="MinFramesBetweenUpdates"/> frames. Read-only.
/// </summary>
public sealed partial class MinimapView : Control
{
    public const int SizePx = 120;
    private const int MinFramesBetweenUpdates = 6;

    private BoardSession? _session;
    private FieldView? _view;
    private Image _image = null!;
    private ImageTexture _texture = null!;
    private int _builtVersion = -1;
    private Vector2I _builtCentre = new(int.MinValue, 0);
    private int _framesSince = MinFramesBetweenUpdates;

    /// <summary>Times the minimap image was rebuilt (smoke test: it updates as the field changes).</summary>
    public int UpdateCount { get; private set; }

    /// <summary>The colour of the pixel for world tile (x, y), if it is on the map (smoke test).</summary>
    public Color? PixelAt(int wx, int wy)
    {
        int px = wx - _builtCentre.X + SizePx / 2, py = wy - _builtCentre.Y + SizePx / 2;
        if (_image is null || px < 0 || py < 0 || px >= SizePx || py >= SizePx) return null;
        return _image.GetPixel(px, py);
    }

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Ignore;
        Size = new Vector2(SizePx, SizePx);
        _image = Image.CreateEmpty(SizePx, SizePx, false, Image.Format.Rgba8);
        _image.Fill(Palette.FeltDark);
        _texture = ImageTexture.CreateFromImage(_image);
    }

    public void Bind(BoardSession session, FieldView view)
    {
        _session = session;
        _view = view;
    }

    public void OnNewField()
    {
        _builtVersion = -1;
        _framesSince = MinFramesBetweenUpdates;
    }

    private Vector2I ViewCentreTile()
    {
        var cam = _view!.Camera;
        return new Vector2I(Mathf.FloorToInt((cam.X + _view.Size.X / 2) / FieldView.Pitch), Mathf.FloorToInt((cam.Y + _view.Size.Y / 2) / FieldView.Pitch));
    }

    public void Refresh()
    {
        if (_session is null || _view is null || !_session.IsField) return;
        _framesSince++;
        var centre = ViewCentreTile();
        if ((_session.Board.Version == _builtVersion && centre == _builtCentre) || _framesSince < MinFramesBetweenUpdates) return;
        Rebuild(centre);
    }

    private void Rebuild(Vector2I centre)
    {
        var field = _session!.Field;
        int ox = centre.X - SizePx / 2, oy = centre.Y - SizePx / 2;
        for (int py = 0; py < SizePx; py++)
        {
            for (int px = 0; px < SizePx; px++)
            {
                Color c;
                if (!field.TryReadTile(ox + px, oy + py, out var f, out _)) c = Palette.FeltDark;
                else if ((f & CellFlags.Revealed) != 0) c = (f & CellFlags.Defused) != 0 ? Palette.MineDefused : Palette.Paper;
                else if ((f & CellFlags.Flagged) != 0) c = Palette.Mult;
                else if ((f & CellFlags.Gold) != 0) c = Palette.Gold;
                else c = Palette.Stone;
                _image.SetPixel(px, py, c);
            }
        }
        _texture.Update(_image);
        _builtVersion = _session.Board.Version;
        _builtCentre = centre;
        _framesSince = 0;
        UpdateCount++;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null || _view is null || !_session.IsField) return;
        DrawTexture(_texture, Vector2.Zero);
        // The view rectangle (what the board area shows), in map pixels.
        var (x0, y0, x1, y1) = _view.VisibleTiles;
        int ox = _builtCentre.X - SizePx / 2, oy = _builtCentre.Y - SizePx / 2;
        DrawRect(new Rect2(x0 - ox, y0 - oy, x1 - x0, y1 - y0), new Color(Palette.Ivory, 0.8f), filled: false, width: 1);
        var (sx, sy) = _session.Field.Grid.StartTile;
        DrawRect(new Rect2(sx - ox - 1, sy - oy - 1, 3, 3), Palette.Chip, filled: false, width: 1);
        DrawRect(new Rect2(0, 0, SizePx, SizePx), Palette.PanelEdge, filled: false, width: 1);
    }
}
