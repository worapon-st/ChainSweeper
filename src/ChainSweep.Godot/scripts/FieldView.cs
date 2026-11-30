using System.Collections.Generic;
using ChainSweep.Core;
using ChainSweep.Core.Board;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// M8 Endless Field board (ARCHITECTURE §11, ARTSTYLE §6 board area): a scrolling window onto the infinite field. Only
/// the tiles inside the board area are drawn (ARCHITECTURE §12.2: "Endless renders only visible chunks"), read through
/// <see cref="Core.Endless.ChunkManager.TryReadTile"/> so loaded and compacted chunks look the same; never-generated
/// ground is plain felt. The camera is an integer pixel offset (pixel rules: no scaling, whole-pixel scrolling), so a
/// tile is always <see cref="Tile"/> px with a 2 px gap at every window scale. Picking is local point + camera → world
/// tile. Same pre-drawn tile sprites as a 16×16 board (<see cref="TileArt"/>). Read-only: never mutates Core state.
/// </summary>
public sealed partial class FieldView : Control
{
    private static readonly Rect2 BoardArea = new(200, 112, 560, 416); // ARTSTYLE §6
    public const int Tile = 24;        // the 16×16 board's tile (BoardView shrinks 26 → 24 to fit, CLAUDE.md open question)
    private const int Gap = 2;
    public const int Pitch = Tile + Gap;
    private const int HiddenEdgePx = 2;
    private const double FlipMs = 90;        // ARTSTYLE §9 dig flip
    private const double RingDelayMs = 25;   // cascade ring delay
    private const double MineFlashMs = 300;
    private const int ChunkLinePx = 1;       // a faint line on chunk borders (orientation while scrolling)


    private BoardSession? _session;
    private GameSettings _settings = new();
    private TileSprites _art = null!;
    private Vector2I _cam;               // world pixel at the view's top-left
    private Vector2I _hover = NoTile, _pressed = NoTile;
    private Vector2I _mineFlash = NoTile;
    private double _mineFlashAt = double.NegativeInfinity;
    private readonly Dictionary<long, double> _revealAt = new();
    private double _animUntil = double.NegativeInfinity;
    private double _now;
    private int _drawnVersion = -1;
    private Vector2I _drawnCam;
    private bool _drawnActive;
    private int _drawnPalette = -1;

    /// <summary>No tile (off the field or in a gap).</summary>
    public static readonly Vector2I NoTile = new(int.MinValue, int.MinValue);

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore; // Main reads the mouse and asks TileAt
        Position = BoardArea.Position;
        Size = BoardArea.Size;
    }

    public void Bind(BoardSession session, GameSettings settings)
    {
        _session = session;
        _settings = settings;
    }

    private double Scaled(double ms) => ms / _settings.AnimationSpeed;

    /// <summary>World pixel at the top-left of the view (integer: whole-pixel scrolling).</summary>
    public Vector2I Camera => _cam;

    /// <summary>The tile under the cursor (smoke test).</summary>
    public Vector2I HoverTile => _hover;

    /// <summary>Times the canvas was re-recorded (smoke test: scrolling redraws).</summary>
    public int DrawCount { get; private set; }

    /// <summary>A new field: centre the camera on the start tile, forget animations.</summary>
    public void OnNewField()
    {
        var (sx, sy) = _session!.Field.Grid.StartTile;
        CentreOn(sx, sy);
        _revealAt.Clear();
        _hover = _pressed = _mineFlash = NoTile;
        _animUntil = double.NegativeInfinity;
        _drawnVersion = -1;
        QueueRedraw();
    }

    public void CentreOn(int wx, int wy) =>
        SetCamera(new Vector2I(wx * Pitch + Tile / 2 - (int)Size.X / 2, wy * Pitch + Tile / 2 - (int)Size.Y / 2));

    public void Scroll(Vector2I delta) => SetCamera(_cam + delta);

    private void SetCamera(Vector2I cam)
    {
        // The world is ±maxChunkDistance chunks: keep the camera over it.
        var t = _session!.Tuning.Endless;
        int limit = (t.MaxChunkDistance + 1) * t.ChunkSize * Pitch;
        cam = new Vector2I(Mathf.Clamp(cam.X, -limit, limit), Mathf.Clamp(cam.Y, -limit, limit));
        if (cam == _cam) return;
        _cam = cam;
        QueueRedraw();
    }

    /// <summary>World tile under a point in this control's local space, or <see cref="NoTile"/> (outside or in a gap).</summary>
    public Vector2I TileAt(Vector2 local)
    {
        if (_session is null || !_session.IsField) return NoTile;
        if (local.X < 0 || local.Y < 0 || local.X >= Size.X || local.Y >= Size.Y) return NoTile;
        int px = Mathf.FloorToInt(local.X) + _cam.X, py = Mathf.FloorToInt(local.Y) + _cam.Y;
        int wx = FloorDiv(px, Pitch), wy = FloorDiv(py, Pitch);
        if (px - wx * Pitch >= Tile || py - wy * Pitch >= Tile) return NoTile;
        return new Vector2I(wx, wy);
    }

    /// <summary>Centre of a world tile in this control's local space (FX, smoke-test clicks).</summary>
    public Vector2 TileCenter(int wx, int wy) => new(wx * Pitch - _cam.X + Tile / 2, wy * Pitch - _cam.Y + Tile / 2);

    /// <summary>The tile's centre is inside the view.</summary>
    public bool IsOnScreen(int wx, int wy)
    {
        var c = TileCenter(wx, wy);
        return c.X >= Tile / 2 && c.Y >= Tile / 2 && c.X < Size.X - Tile / 2 && c.Y < Size.Y - Tile / 2;
    }

    /// <summary>The world tiles in view: [x0, x1) × [y0, y1).</summary>
    public (int x0, int y0, int x1, int y1) VisibleTiles =>
        (FloorDiv(_cam.X, Pitch), FloorDiv(_cam.Y, Pitch), FloorDiv(_cam.X + (int)Size.X, Pitch) + 1, FloorDiv(_cam.Y + (int)Size.Y, Pitch) + 1);

    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);
    private static long Key(int x, int y) => ((long)y << 32) ^ (uint)x;

    public void SetHover(Vector2I tile)
    {
        if (tile == _hover) return;
        _hover = tile;
        QueueRedraw();
    }

    public void SetPressed(Vector2I tile)
    {
        if (tile == _pressed) return;
        _pressed = tile;
        QueueRedraw();
    }

    public void AnimateReveal(int wx, int wy, int ring, double nowMs)
    {
        double start = _settings.ReduceMotion ? nowMs : nowMs + Scaled(RingDelayMs) * ring;
        _revealAt[Key(wx, wy)] = start;
        Extend(start + Scaled(FlipMs));
    }

    public void FlashMine(int wx, int wy, double nowMs)
    {
        if (!_settings.Flashing) return;
        _mineFlash = new Vector2I(wx, wy);
        _mineFlashAt = nowMs;
        Extend(nowMs + MineFlashMs);
    }

    private void Extend(double until)
    {
        if (until > _animUntil) _animUntil = until;
        QueueRedraw();
    }

    public void Refresh(double nowMs)
    {
        if (_session is null || !_session.IsField) return;
        _now = nowMs;
        if (nowMs <= _animUntil + 20) QueueRedraw();
        else if (_revealAt.Count > 0) _revealAt.Clear(); // all settled
        if (_session.Board.Version != _drawnVersion || _cam != _drawnCam || _session.IsBoardActive != _drawnActive ||
            Palette.Version != _drawnPalette) QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null || !_session.IsField) return;
        DrawCount++;
        _art = TileArt.Get(Tile, Tile, false);
        _drawnPalette = Palette.Version;
        var field = _session.Field;
        _drawnVersion = _session.Board.Version;
        _drawnCam = _cam;
        _drawnActive = _session.IsBoardActive;
        bool lost = !_session.IsBoardActive && _session.EndReason == BoardEndReason.OutOfHearts;
        DrawRect(new Rect2(Vector2.Zero, Size), Palette.FeltDark);
        var (x0, y0, x1, y1) = VisibleTiles;
        int cs = field.ChunkSize;
        for (int wy = y0; wy < y1; wy++)
        {
            for (int wx = x0; wx < x1; wx++)
            {
                if (!field.TryReadTile(wx, wy, out var f, out int n)) continue; // never generated: felt
                var r = new Rect2(wx * Pitch - _cam.X, wy * Pitch - _cam.Y, Tile, Tile);
                var at = new Vector2I(wx, wy);
                if ((f & CellFlags.Revealed) != 0) DrawOpen(r, wx, wy, f, n);
                else DrawClosed(r, at, f, lost);
            }
        }
        // Chunk borders: a 1 px line in the gap, so the player can see where chunks meet.
        var line = new Color(Palette.Ivory, 0.08f);
        for (int cx = FloorDiv(x0, cs); cx * cs < x1; cx++)
        {
            float x = cx * cs * Pitch - _cam.X - Gap / 2;
            DrawRect(new Rect2(x, 0, ChunkLinePx, Size.Y), line);
        }
        for (int cy = FloorDiv(y0, cs); cy * cs < y1; cy++)
        {
            float y = cy * cs * Pitch - _cam.Y - Gap / 2;
            DrawRect(new Rect2(0, y, Size.X, ChunkLinePx), line);
        }
    }

    private void DrawOpen(Rect2 r, int wx, int wy, CellFlags f, int n)
    {
        var p = r.Position;
        double k = _revealAt.TryGetValue(Key(wx, wy), out double start) ? (_now - start) / Scaled(FlipMs) : 1;
        if (k < 0)
        {
            DrawTexture(_art.Hidden, p);
            return;
        }
        if (k < 1 && !_settings.ReduceMotion)
        {
            DrawTexture(k < 1.0 / 3 ? _art.Squash : _art.Flash, p); // ARTSTYLE §9 flip: squash, white flash, paper
            return;
        }
        DrawTexture(((wx + wy) & 1) != 0 ? _art.RevealedAlt : _art.Revealed, p);
        if (k < 1) DrawTexture(_art.Mask, p, new Color(Palette.Ivory, 1 - (float)k)); // reduce motion: a plain fade
        if (new Vector2I(wx, wy) == _mineFlash && _now - _mineFlashAt < MineFlashMs)
            DrawTexture(_art.Mask, p, new Color(Palette.Mult, 0.8f * (1 - (float)((_now - _mineFlashAt) / MineFlashMs))));
        if ((f & CellFlags.Defused) != 0)
        {
            DrawTexture(_art.MineDefused, p);
            return;
        }
        if (n > 0) _art.DrawDigit(this, p, n, Palette.Numbers[n]);
    }

    private void DrawClosed(Rect2 r, Vector2I at, CellFlags f, bool lost)
    {
        var p = r.Position;
        bool flagged = (f & CellFlags.Flagged) != 0;
        bool active = _session!.IsBoardActive;
        if (at == _pressed && !flagged && active) DrawTexture(_art.Pressed, p);
        else if (at == _hover && active) DrawTexture(_art.HiddenHover, p - new Vector2(0, 1));
        else DrawTexture(_art.Hidden, p);
        if ((f & CellFlags.Gold) != 0 && !flagged)
        {
            // GAMELOGIC §13 cache: a gold box on the stone (its placement is visible, like a gold vein).
            float m = Mathf.Floor(Tile * 0.3f);
            DrawRect(new Rect2(p.X + m, p.Y + m, Tile - 2 * m, Tile - 2 * m - HiddenEdgePx), Palette.Gold);
            DrawRect(new Rect2(p.X + m, p.Y + Mathf.Floor(Tile / 2f) - 1, Tile - 2 * m, 1), Palette.GoldDark);
        }
        if (flagged)
        {
            DrawTexture(_art.Flag, p);
            if (lost && (f & CellFlags.Mine) == 0) DrawTexture(_art.Cross, p);
        }
        else if (lost && (f & CellFlags.Mine) != 0) DrawTexture(_art.Mine, p);
    }
}
