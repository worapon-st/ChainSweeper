using ChainSweep.Core;
using ChainSweep.Core.Board;
using ChainSweep.Core.Grid;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Draws the board, rect or hex, with one custom <c>_Draw</c> (ARCHITECTURE §12.2: no node per tile). Godot caches the
/// canvas commands, so the board costs nothing per frame; it re-records only when <see cref="BoardState.Version"/>,
/// hover/press, the dead-click flash or the board's active state changes, and every frame only while a tile animation
/// (ARTSTYLE §9: dig flip, cascade rings, flag drop, mine flash) is playing. Animations are visual only: the state is
/// already final when they start and input is never blocked. Tiles are pre-drawn sprites from <see cref="TileArt"/>
/// (one set per tile size and shape, never scaled at runtime).
/// <para>
/// Both shapes share one draw pass: every cell has an integer top-left position (<see cref="_pos"/>) and a tile box
/// of <c>_tile × _tileH</c>; a rect tile fills the box, a hex tile fills the pointy-top hexagon inside it
/// (ARTSTYLE §4.3). Hex picking is pixel → axial with cube rounding, then the exact tile polygon.
/// </para>
/// Read-only: never mutates Core state (CLAUDE.md hard rule 7).
/// </summary>
public sealed partial class BoardView : Node2D
{
    // ARTSTYLE §6: board area (base px).
    private static readonly Rect2 BoardArea = new(200, 112, 560, 416);
    private const int Gap = 2;                  // ARTSTYLE §4.1 (rect and hex)
    private const int MinTile = 12;
    private const int PanelPadPx = 6;
    private const double DeadClickFlashMs = 180; // ARTSTYLE §11: flash the number red on a dead click
    // ARTSTYLE §4.1 hex tiles (pointy-top, w × h): L 40×46 (R ≤ 5), M 32×37 (R 6), S 26×30 (R 7–8). h = w × 2/√3.
    private const int HexLargeMaxRadius = 5, HexMediumMaxRadius = 6;
    private const float HexHeightPerWidth = 1.1547005f;
    // ARTSTYLE §9 (base timings, divided by the animation-speed setting).
    private const double FlipMs = 90;            // dig: squash → white flash → paper
    private const double RingDelayMs = 25;       // cascade: per ring from the source
    private const double FlagDropMs = 80;        // flag: pennant drops in with a 1-frame bounce
    private const double MineFlashMs = 300;      // mine dig: red flash on the tile
    private const int FlagDropPx = 3;
    private const double HintPulseMs = 400;      // Dowsing Rod glow: Mint outline pulse period
    private const int HintBorderPx = 2;

    // Axial directions in clockwise screen order (y grows down): E, SE, SW, W, NW, NE — the Fog ring's corners.
    private static readonly Vector2I[] HexRingDirs = { new(1, 0), new(0, 1), new(-1, 1), new(-1, 0), new(0, -1), new(1, -1) };
    private readonly Vector2[] _poly = new Vector2[6];
    private readonly Vector2[] _outline = new Vector2[7];

    private BoardSession? _session;
    private TileSprites _art = null!;
    private bool _hex;
    private int _tile, _tileH, _gap, _pitch;
    private int _hexPitchX, _hexRowStep, _hexCut;   // hex layout: column pitch, row step, corner cut (h/4)
    private Vector2I[] _pos = System.Array.Empty<Vector2I>(); // tile top-left per cell (integer base px)
    private Vector2 _extent;
    private Vector2I _hexOrigin;                     // pixel of axial (0, 0)'s tile top-left

    private int _drawnVersion = -1;
    private bool _drawnActive;
    private bool _drawnFlash;
    private int _drawnPalette = -1;
    private int _hover = -1;
    private int _pressed = -1;
    private int _flashCell = -1;
    private double _flashUntilMs;

    private GameSettings _settings = new();
    private double[] _revealAt = System.Array.Empty<double>();
    private double[] _flagAt = System.Array.Empty<double>();
    private int _mineFlashCell = -1;
    private double _mineFlashAt;
    private int _hintCell = -1;
    private double _hintUntil;
    private double _animUntil = double.NegativeInfinity;
    private bool _animating;
    private double _now;

    // M5 environment events (ARTSTYLE §4.2, §9). Visual only: the state comes from Core (flags, VisibilityMask).
    private const double GlintPeriodMs = 2500;    // gold vein: a 1 px glint every 2–3 s
    private const double GlintOnMs = 220;
    private const double ShimmerPeriodMs = 700;   // Mirage: lying numbers shimmer
    private const double WavePeriodMs = 1200;     // flood wave lines drift
    private const float FogBrightness = 0.35f;    // ARTSTYLE §4.2 fogged revealed: Paper at 35%
    private double[] _numberFlashUntil = System.Array.Empty<double>();
    private double _windAt = double.NegativeInfinity, _windUntil = double.NegativeInfinity;
    private bool _concealed;
    private readonly Vector2[] _arrow = new Vector2[3];

    /// <summary>
    /// ARTSTYLE §11 / GAMELOGIC §15: while paused during Fog or Eclipse the board is drawn as plain stone, so the
    /// pause can't be used to peek.
    /// </summary>
    public bool Concealed
    {
        get => _concealed;
        set
        {
            if (_concealed == value) return;
            _concealed = value;
            QueueRedraw();
        }
    }

    /// <summary>Aftershock NumberChanged: the number flashes white (an outline when Flashing is off).</summary>
    public void FlashNumber(int cell, double nowMs, double durationMs)
    {
        _numberFlashUntil[cell] = nowMs + durationMs;
        Extend(nowMs + durationMs);
    }

    /// <summary>Sandstorm EventWarning: the wind arrow sweeps across the top edge until the gust.</summary>
    public void ShowWind(double nowMs, double durationMs)
    {
        _windAt = nowMs;
        _windUntil = nowMs + durationMs;
        Extend(_windUntil);
    }

    /// <summary>The wind arrow is showing (smoke test).</summary>
    public bool WindVisible => _now >= _windAt && _now < _windUntil;

    /// <summary>The board on screen is drawn as hexes (smoke test).</summary>
    public bool IsHexLayout => _hex;

    /// <summary>Tile box size in base px (w × h; square on rect).</summary>
    public Vector2I TileSize => new(_tile, _tileH);

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public void Bind(BoardSession session, GameSettings settings)
    {
        _session = session;
        _settings = settings;
    }

    private double Scaled(double ms) => ms / _settings.AnimationSpeed;

    /// <summary>Call after BoardSession.NewBoard: picks the tile size (ARTSTYLE §4.1), lays out the cells and centres the board.</summary>
    public void OnNewBoard()
    {
        var grid = _session!.Grid;
        _gap = Gap;
        _hex = grid.Shape == GridShape.Hex;
        if (_pos.Length != grid.Count) _pos = new Vector2I[grid.Count];
        if (_hex) LayoutHex((HexGrid)grid);
        else LayoutRect((RectGrid)grid);
        _art = TileArt.Get(_tile, _tileH, _hex);

        Position = new Vector2(
            Mathf.Floor(BoardArea.Position.X + (BoardArea.Size.X - _extent.X) / 2),
            Mathf.Floor(BoardArea.Position.Y + (BoardArea.Size.Y - _extent.Y) / 2));

        _hover = _pressed = _flashCell = _mineFlashCell = _hintCell = -1;
        if (_revealAt.Length != grid.Count)
        {
            _revealAt = new double[grid.Count];
            _flagAt = new double[grid.Count];
            _numberFlashUntil = new double[grid.Count];
        }
        System.Array.Fill(_revealAt, double.NegativeInfinity);
        System.Array.Fill(_flagAt, double.NegativeInfinity);
        System.Array.Fill(_numberFlashUntil, double.NegativeInfinity);
        _windAt = _windUntil = double.NegativeInfinity;
        _animUntil = double.NegativeInfinity;
        _drawnVersion = -1;
        QueueRedraw();
    }

    private void LayoutRect(RectGrid grid)
    {
        int w = grid.Width, h = grid.Height;
        int big = w > h ? w : h;
        // ARTSTYLE §4.1: L 40 (≤10), M 32 (11–13), S 26 (14+), 2 px gap.
        _tile = big <= 10 ? 40 : big <= 13 ? 32 : 26;
        // 16 tiles of 26 px + 2 px gaps = 446 px, taller than the 416 px board area (ARTSTYLE §6):
        // shrink the tile until the board fits (24 px for 16×16) rather than overflow the screen.
        while (_tile > MinTile && (Extent(w) > BoardArea.Size.X || Extent(h) > BoardArea.Size.Y)) _tile--;
        _tileH = _tile;
        _pitch = _tile + _gap;
        for (int i = 0; i < grid.Count; i++) _pos[i] = new Vector2I(i % w * _pitch, i / w * _pitch);
        _extent = new Vector2(Extent(w), Extent(h));
    }

    /// <summary>
    /// ARTSTYLE §4.3: axial → pixel x = pitchX × (q + r/2), y = rowStep × r, with pitchX = w + gap (even, so r/2 is a
    /// whole pixel) and rowStep = h − cut + gap (cut = ⌈h/4⌉, the height of a corner), which keeps a 2 px gap along the
    /// slanted edges too. Shrinks the tile (by 2 px) if the board would not fit the board area.
    /// </summary>
    private void LayoutHex(HexGrid grid)
    {
        int radius = grid.Radius;
        _tile = radius <= HexLargeMaxRadius ? 40 : radius <= HexMediumMaxRadius ? 32 : 26;
        while (true)
        {
            _tileH = Mathf.RoundToInt(_tile * HexHeightPerWidth);
            _hexCut = (_tileH + 3) / 4;
            _hexPitchX = _tile + _gap;
            _hexRowStep = _tileH - _hexCut + _gap;
            int width = (2 * radius + 1) * _hexPitchX - _gap;
            int height = 2 * radius * _hexRowStep + _tileH;
            _extent = new Vector2(width, height);
            if (_tile <= MinTile || (width <= BoardArea.Size.X && height <= BoardArea.Size.Y)) break;
            _tile -= 2;
        }
        _pitch = _hexPitchX;
        // Axial (−R, 0) is the leftmost tile and r = −R the top row, so (0, 0) sits at (R × pitchX, R × rowStep).
        _hexOrigin = new Vector2I(radius * _hexPitchX, radius * _hexRowStep);
        for (int i = 0; i < grid.Count; i++)
        {
            var (q, r) = grid.Coords(i);
            _pos[i] = HexTopLeft(q, r);
        }
    }

    private Vector2I HexTopLeft(int q, int r) =>
        new(_hexOrigin.X + _hexPitchX * q + _hexPitchX / 2 * r, _hexOrigin.Y + _hexRowStep * r);

    private float Extent(int n) => n * _tile + (n - 1) * _gap;

    /// <summary>Board size in base px (without the panel padding).</summary>
    public Vector2 PixelSize => _session is { HasBoard: true } ? _extent : Vector2.Zero;

    /// <summary>Tile under the cursor (-1 if none); read by the smoke test.</summary>
    public int HoverCell => _hover;

    private Rect2 TileRect(int cell) => new(_pos[cell], new Vector2(_tile, _tileH));

    /// <summary>Centre of a cell in this node's local space (for FX and the smoke test's clicks).</summary>
    public Vector2 CellCenter(int cell) => new(_pos[cell].X + _tile / 2, _pos[cell].Y + _tileH / 2);

    /// <summary>CellRevealed: start the flip after the ring delay (reduce motion: no stagger, a plain fade).</summary>
    public void AnimateReveal(int cell, int ring, double nowMs)
    {
        double start = _settings.ReduceMotion ? nowMs : nowMs + Scaled(RingDelayMs) * ring;
        _revealAt[cell] = start;
        Extend(start + Scaled(FlipMs));
    }

    public void AnimateFlag(int cell, double nowMs)
    {
        if (_settings.ReduceMotion) return;
        _flagAt[cell] = nowMs;
        Extend(nowMs + Scaled(FlagDropMs));
    }

    public void FlashMine(int cell, double nowMs)
    {
        if (!_settings.Flashing) return;
        _mineFlashCell = cell;
        _mineFlashAt = nowMs;
        Extend(nowMs + MineFlashMs);
    }

    /// <summary>CellHinted (Dowsing Rod): a safe hidden tile glows for a while (GAMELOGIC §8.3).</summary>
    public void ShowHint(int cell, double nowMs, double durationMs)
    {
        _hintCell = cell;
        _hintUntil = nowMs + durationMs;
        Extend(_hintUntil);
    }

    /// <summary>Tile currently glowing, or -1 (read by tests/smoke).</summary>
    public int HintCell => _hintCell >= 0 && _now < _hintUntil ? _hintCell : -1;

    private void Extend(double until)
    {
        if (until > _animUntil) _animUntil = until;
        _animating = true;
        QueueRedraw();
    }

    /// <summary>Cell under a point in this node's local space, or -1 (outside or in a gap).</summary>
    public int CellAt(Vector2 local)
    {
        if (_session is null || !_session.HasBoard || _pitch == 0) return -1;
        return _hex ? HexCellAt(local) : RectCellAt(local);
    }

    private int RectCellAt(Vector2 local)
    {
        if (local.X < 0 || local.Y < 0) return -1;
        int x = (int)local.X / _pitch, y = (int)local.Y / _pitch;
        if ((int)local.X - x * _pitch >= _tile || (int)local.Y - y * _pitch >= _tile) return -1;
        var grid = (RectGrid)_session!.Grid;
        if (x >= grid.Width || y >= grid.Height) return -1;
        return y * grid.Width + x;
    }

    /// <summary>
    /// Pixel → axial: invert the layout to fractional (q, r), cube-round to the nearest hex, then test that hex and its
    /// six neighbours against their exact tile polygons (the layout is not a perfectly regular hexagon at pixel scale,
    /// so rounding alone can be off by one near an edge). A point in a gap belongs to no tile.
    /// </summary>
    private int HexCellAt(Vector2 local)
    {
        var grid = (HexGrid)_session!.Grid;
        // Tile centre of (q, r): origin + (pitchX × (q + r/2) + w/2, rowStep × r + h/2).
        float rf = (local.Y - _hexOrigin.Y - _tileH / 2f) / _hexRowStep;
        float qf = (local.X - _hexOrigin.X - _tile / 2f) / _hexPitchX - rf / 2f;
        float sf = -qf - rf;
        int q = Mathf.RoundToInt(qf), r = Mathf.RoundToInt(rf), s = Mathf.RoundToInt(sf);
        float dq = Mathf.Abs(q - qf), dr = Mathf.Abs(r - rf), ds = Mathf.Abs(s - sf);
        if (dq > dr && dq > ds) q = -r - s;
        else if (dr > ds) r = -q - s;
        if (InsideHex(grid, q, r, local, out int cell)) return cell;
        for (int d = 0; d < HexRingDirs.Length; d++)
            if (InsideHex(grid, q + HexRingDirs[d].X, r + HexRingDirs[d].Y, local, out cell)) return cell;
        return -1;
    }

    private bool InsideHex(HexGrid grid, int q, int r, Vector2 p, out int cell)
    {
        cell = grid.CellAt(q, r) ?? -1;
        if (cell < 0) return false;
        // Point in the convex tile polygon (clockwise on screen): on the inner side of every edge.
        HexPoly(TileRect(cell));
        for (int i = 0; i < _poly.Length; i++)
        {
            Vector2 a = _poly[i], b = _poly[(i + 1) % _poly.Length];
            if ((b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X) < 0) return false;
        }
        return true;
    }

    public void SetHover(int cell)
    {
        if (cell == _hover) return;
        _hover = cell;
        QueueRedraw();
    }

    public void SetPressed(int cell)
    {
        if (cell == _pressed) return;
        _pressed = cell;
        QueueRedraw();
    }

    public void FlashDeadClick(int cell, double nowMs)
    {
        _flashCell = cell;
        _flashUntilMs = nowMs + DeadClickFlashMs;
        QueueRedraw();
    }

    /// <summary>Per frame: re-record the canvas only if something visible changed.</summary>
    public void Refresh(double nowMs)
    {
        if (_session is null || !_session.HasBoard) return;
        _now = nowMs;
        if (_animating)
        {
            QueueRedraw(); // includes one frame after the last animation ends, to draw the settled state
            if (nowMs >= _animUntil) _animating = false;
        }
        // Events whose look changes with time alone (glints, fades, shimmer, waves) redraw every frame.
        if (_session.ActiveEvent is { } ev && ev.Id is Core.Events.EventDef.GoldRushId or Core.Events.EventDef.EclipseId
                or Core.Events.EventDef.MirageId or Core.Events.EventDef.FloodId)
            QueueRedraw();
        bool flash = _flashCell >= 0 && nowMs < _flashUntilMs;
        if (!flash) _flashCell = -1;
        if (_session.Board.Version != _drawnVersion || _session.IsBoardActive != _drawnActive || flash != _drawnFlash ||
            Palette.Version != _drawnPalette)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null || !_session.HasBoard) return;
        var board = _session.Board;
        var grid = _session.Grid;
        _drawnVersion = board.Version;
        _drawnActive = _session.IsBoardActive;
        _drawnFlash = _flashCell >= 0;
        _drawnPalette = Palette.Version;
        _art = TileArt.Get(_tile, _tileH, _hex); // a palette change (colour-blind / high contrast) rebuilds the set
        var art = _art;

        bool lost = !_session.IsBoardActive && _session.EndReason == BoardEndReason.OutOfHearts;
        float bw = _extent.X, bh = _extent.Y;
        var ev = _session.ActiveEvent;
        bool bloodMoon = ev?.Id == Core.Events.EventDef.BloodMoonId;
        // ARTSTYLE §7 panel behind the board; Blood Moon tints it toward Mult dark (the swirl tints too); a Boss Field
        // (The Hive's hex board among them) gets a Violet-dark border (ARTSTYLE §4.3). High contrast: grey gaps.
        var panel = new Rect2(-PanelPadPx, -PanelPadPx, bw + 2 * PanelPadPx, bh + 2 * PanelPadPx);
        UiArt.DrawPanel(this, panel, Palette.HighContrast ? Palette.ContrastGap : bloodMoon ? Palette.BloodMoon : Palette.Panel,
            _session.Boss is not null ? Palette.VioletDark : Palette.PanelEdge);

        var flags = board.Flags;
        if (_concealed)
        {
            // Paused during Fog / Eclipse: no information at all, only the board's outline.
            for (int i = 0; i < flags.Length; i++) DrawTexture(art.Hidden, _pos[i]);
            return;
        }
        // Fog / Eclipse: what the player may see this frame (null for every other event). Never changes state.
        var mask = _session.Visibility(_session.IsBoardActive ? _hover : -1);
        if (!_session.IsBoardActive) mask = null; // the board is over: show everything
        bool goggles = _session.SandShowsNumbers;
        int treasure = _session.TreasureCell;
        for (int i = 0; i < flags.Length; i++)
        {
            var (ca, cb) = grid.Coords(i);
            Vector2 p = _pos[i];
            CellFlags f = flags[i];
            // Checker on rect; on hex a 3-colouring ((q - r) mod 3) so no two neighbours match the alt shade.
            bool alt = _hex ? ((ca - cb) % 3 + 3) % 3 == 0 : ((ca + cb) & 1) != 0;

            if ((f & CellFlags.Revealed) != 0)
            {
                // ARTSTYLE §9 flip: wait for the ring delay (still looks hidden), squash, white flash, paper.
                double k = (_now - _revealAt[i]) / Scaled(FlipMs);
                if (k < 0)
                {
                    DrawTexture(art.Hidden, p);
                    continue;
                }
                bool settled = k >= 1;
                if (!settled && !_settings.ReduceMotion)
                {
                    DrawTexture(k < 1.0 / 3 ? art.Squash : art.Flash, p);
                    continue;
                }
                if ((f & CellFlags.Sand) != 0)
                {
                    DrawTexture(alt ? art.SandAlt : art.Sand, p); // ARTSTYLE §4.2: sand, no number
                    // GAMELOGIC §8.5 Goggles: the number shows faintly through the sand.
                    if (goggles && _session.ShownNumber(i) is var sn && sn > 0)
                        art.DrawDigit(this, p, sn, new Color(Palette.Numbers[sn], 0.35f));
                    continue;
                }
                if (mask is not null && mask.IsFogged(i))
                {
                    DrawTexture(alt ? art.FogAlt : art.Fog, p); // ARTSTYLE §4.2 fogged revealed: 35%, no number
                    continue;
                }
                DrawTexture(alt ? art.RevealedAlt : art.Revealed, p);
                if (!settled) DrawTexture(art.Mask, p, new Color(Palette.Ivory, 1 - (float)k)); // reduce motion: a plain fade

                if (i == _mineFlashCell && _now - _mineFlashAt < MineFlashMs)
                    DrawTexture(art.Mask, p, new Color(Palette.Mult, 0.8f * (1 - (float)((_now - _mineFlashAt) / MineFlashMs))));
                if ((f & CellFlags.Flooded) != 0) DrawTexture(art.Mask, p, new Color(Palette.Water, 0.35f)); // open tile in a flooded row

                if ((f & CellFlags.Defused) != 0)
                {
                    DrawTexture(art.MineDefused, p);
                    continue;
                }
                // Mirage shows its lie; the rules use the true number (Core.ShownNumber).
                int n = _session.ShownNumber(i);
                bool shown = mask is null || mask.ShowsNumber(i);
                if (_now < _numberFlashUntil[i])
                {
                    // ARTSTYLE §9 Aftershock: changed numbers flash white for 1 s (Flashing off: a steady outline).
                    if (_settings.Flashing)
                        DrawTexture(art.Mask, p, new Color(Palette.Ivory, 0.85f * (float)((_numberFlashUntil[i] - _now) / 1000.0)));
                    else
                        DrawTexture(art.Outline, p, Palette.Ivory);
                }
                if (n > 0 && shown)
                {
                    bool flash = i == _flashCell;
                    if (flash) DrawTexture(art.Mask, p, new Color(Palette.Mult, 0.35f));
                    Color color = flash ? Palette.MultDark : Palette.Numbers[n];
                    if (_session.IsMirageLiar(i))
                    {
                        // Shimmer in alpha only (no runtime scaling of pixel art).
                        float sh = 0.6f + 0.4f * Mathf.Cos((float)(_now / ShimmerPeriodMs * Mathf.Tau + i));
                        color = new Color(color, sh);
                        if (!_settings.ReduceMotion)
                            DrawRect(new Rect2(p.X + 1 + (_hex ? _tile / 4 : 0), p.Y + _tileH - 3 - (_hex ? _hexCut / 2 : 0),
                                (_hex ? _tile / 2 : _tile) - 2, 1), new Color(Palette.Violet, sh));
                    }
                    art.DrawDigit(this, p, n, color);
                }
                continue;
            }

            bool flagged = (f & CellFlags.Flagged) != 0;
            bool hover = i == _hover && _session.IsBoardActive;
            if (i == _pressed && !flagged && _session.IsBoardActive)
                DrawTexture(art.Pressed, p); // pressed: flat, edge gone
            else if (hover)
                DrawTexture(art.HiddenHover, p - new Vector2(0, 1)); // hover: Stone light, raised 1 px
            else
                DrawTexture(art.Hidden, p);
            if ((f & CellFlags.Flooded) != 0) DrawWater(p, ca);
            if ((f & CellFlags.Gold) != 0 && !flagged) DrawGlint(p, i);
            if (i == treasure && !flagged) DrawGlint(p, i); // Treasure Map (GAMELOGIC §8.5)
            if (!flagged && _session.CharmAt(i) is { } charm)
            {
                // GAMELOGIC §8.8 Tile Charm: a 2×2 gem in the tile's corner, in the charm's colour (whole pixels only).
                var gem = new Vector2(Mathf.Floor(p.X + 2 + (_hex ? _tile / 4 : 0)), Mathf.Floor(p.Y + _tileH - 5 - (_hex ? _hexCut / 2 : 0)));
                DrawRect(new Rect2(gem - Vector2.One, new Vector2(4, 4)), Palette.PanelShadow);
                DrawRect(new Rect2(gem, new Vector2(2, 2)), Main.CharmColor(charm.Id));
            }

            if (flagged)
            {
                DrawTexture(art.Flag, p + new Vector2(0, FlagDropOffset(i) - (hover ? 1 : 0)));
                if (lost && (f & CellFlags.Mine) == 0) DrawTexture(art.Cross, p); // wrong flag (ARTSTYLE §4.2)
            }
            else if (lost && (f & CellFlags.Mine) != 0)
            {
                DrawTexture(art.Mine, p); // game-over view only
            }
            if (i == _hintCell && _now < _hintUntil && _session.IsBoardActive)
            {
                // Mint (safe) outline, pulsing in alpha only: no scaling of pixel art.
                float a = 0.55f + 0.45f * Mathf.Cos((float)(_now / HintPulseMs * Mathf.Tau));
                DrawTexture(art.Outline, p, new Color(Palette.Mint, a));
            }
        }

        if (mask is not null && ev?.Id == Core.Events.EventDef.FogId && _hover >= 0)
        {
            // ARTSTYLE §11: in Fog a soft ring shows the visible radius around the cursor.
            int rad = ev.Radius + _session.Slots.Passive.FogRadius;
            if (_hex) DrawHexFogRing(grid, rad);
            else
            {
                var (hx, hy) = grid.Coords(_hover);
                var ring = new Rect2((hx - rad) * _pitch - 1, (hy - rad) * _pitch - 1, (2 * rad + 1) * _pitch - _gap + 2, (2 * rad + 1) * _pitch - _gap + 2);
                DrawRect(ring, new Color(Palette.Ivory, 0.35f), filled: false, width: 1);
            }
        }
        if (_now >= _windAt && _now < _windUntil) DrawWind(bw);
    }

    /// <summary>
    /// Hex Fog ring: the cells within radius R of the cursor form a big flat-sided hexagon; draw its outline through
    /// the six corner cells (cursor + R × each axial direction), pushed out to their tiles' outer edges.
    /// </summary>
    private void DrawHexFogRing(IGrid grid, int rad)
    {
        var (q, r) = grid.Coords(_hover);
        Vector2 centre = CellCenter(_hover);
        for (int d = 0; d < HexRingDirs.Length; d++)
        {
            var dir = HexRingDirs[d];
            // Layout position of the corner cell (it may lie off the board: the ring is just geometry).
            Vector2 corner = HexTopLeft(q + dir.X * rad, r + dir.Y * rad) + new Vector2(_tile / 2, _tileH / 2);
            Vector2 away = corner - centre;
            float len = away.Length();
            Vector2 push = len > 0 ? away / len * (_tile / 2 + 1) : new Vector2(_tile / 2 + 1, 0);
            _outline[d] = (corner + push).Floor();
        }
        _outline[6] = _outline[0];
        DrawPolyline(_outline, new Color(Palette.Ivory, 0.35f), 1);
    }

    /// <summary>The pointy-top hexagon inside a tile box, clockwise from the top vertex, into <see cref="_poly"/>.</summary>
    private void HexPoly(Rect2 r)
    {
        float x = r.Position.X, y = r.Position.Y, w = r.Size.X, h = r.Size.Y;
        float cut = Mathf.Min(_hexCut, Mathf.Floor(h / 2));
        float mid = x + Mathf.Floor(w / 2);
        _poly[0] = new Vector2(mid, y);
        _poly[1] = new Vector2(x + w, y + cut);
        _poly[2] = new Vector2(x + w, y + h - cut);
        _poly[3] = new Vector2(mid, y + h);
        _poly[4] = new Vector2(x, y + h - cut);
        _poly[5] = new Vector2(x, y + cut);
    }

    /// <summary>ARTSTYLE §4.2 flooded: Chip-dark water with 2 drifting wave lines (whole-pixel rects, inside the tile).</summary>
    private void DrawWater(Vector2 p, int x)
    {
        DrawTexture(_art.Mask, p, new Color(Palette.ChipDark, 0.7f));
        float phase = _settings.ReduceMotion ? 0 : (float)(_now / WavePeriodMs);
        float inset = _hex ? Mathf.Floor(_tile / 4f) : 2;
        float span = _tile - 2 * inset, len = Mathf.Floor(span / 2);
        for (int k = 0; k < 2; k++)
        {
            float ly = p.Y + Mathf.Floor(_tileH * (0.38f + 0.26f * k));
            float ox = Mathf.Floor(((phase + k * 0.5f + x * 0.25f) % 1f) * (span - len));
            DrawRect(new Rect2(p.X + inset + ox, ly, len, 1), Palette.WaterLight);
        }
    }

    /// <summary>ARTSTYLE §4.2 gold vein: a 1-pixel Gold glint every 2–3 s (staggered per tile).</summary>
    private void DrawGlint(Vector2 p, int cell)
    {
        double period = GlintPeriodMs + (cell % 5) * 120;
        double t = (_now + cell * 377) % period;
        bool on = _settings.ReduceMotion || t < GlintOnMs;
        if (!on) return;
        float gx = Mathf.Floor(p.X + _tile * 0.7f), gy = Mathf.Floor(p.Y + _tileH * 0.3f);
        DrawRect(new Rect2(gx, gy, 1, 1), Palette.Gold);
        if (!_settings.ReduceMotion)
        {
            var half = new Color(Palette.Gold, 0.5f);
            DrawRect(new Rect2(gx - 1, gy, 1, 1), half);
            DrawRect(new Rect2(gx + 1, gy, 1, 1), half);
            DrawRect(new Rect2(gx, gy - 1, 1, 1), half);
            DrawRect(new Rect2(gx, gy + 1, 1, 1), half);
        }
    }

    /// <summary>ARTSTYLE §9 Sandstorm warning: a wind arrow sweeps left to right along the top edge.</summary>
    private void DrawWind(float boardWidth)
    {
        float k = (float)((_now - _windAt) / (_windUntil - _windAt));
        float x = _settings.ReduceMotion ? boardWidth / 2 : Mathf.Floor(k * boardWidth);
        float y = -PanelPadPx / 2; // inside the panel padding, above the top row
        DrawRect(new Rect2(Mathf.Max(0, x - 40), y - 1, Mathf.Min(40, x), 2), Palette.Sand);
        _arrow[0] = new Vector2(x, y - 3);
        _arrow[1] = new Vector2(x + 5, y);
        _arrow[2] = new Vector2(x, y + 3);
        DrawColoredPolygon(_arrow, Palette.Sand);
    }

    /// <summary>ARTSTYLE §9 flag: drops in from above, one frame 1 px past its rest position, then settles.</summary>
    private int FlagDropOffset(int cell)
    {
        double k = (_now - _flagAt[cell]) / Scaled(FlagDropMs);
        if (k < 0 || k >= 1) return 0;
        if (k < 0.6) return -Mathf.CeilToInt(FlagDropPx * (1 - k / 0.6));
        return k < 0.8 ? 1 : 0;
    }
}
