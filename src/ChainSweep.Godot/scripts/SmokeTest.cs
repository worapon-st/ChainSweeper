using System;
using System.Threading.Tasks;
using ChainSweep.Core.Meta;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Dev-only scripted run, added by Main when the game is started with <c>-- --smoke</c>: injects real input
/// events at window coordinates (so they pass through the stretch transform like OS input) and walks
/// home → play → hover/dig/flag → pause → settings → back → picking at other window sizes → M3 items/shop →
/// M4 run loop (targets, early cash out, save → Home → Continue in the shop and mid-board, forced game over) → M5
/// events → M6 hex → M7 meta (Run Setup kit + stake, history, collection, a kit unlock, the Gentle offer) → M8 Endless
/// Field (dig across a chunk border, scroll and pick, minimap, save → Continue, end, leaderboard submit / reject) → M9
/// settings (colour-blind, high contrast, CRT, music, a key rebind, left-handed mouse) and juice hooks → home.
/// Prints "SMOKE OK" or "SMOKE FAIL: …" and quits with exit code 0/1. Never part of normal play.
/// </summary>
public sealed partial class SmokeTest : Node
{
    private Main _main = null!;
    private int _failures;
    private bool _shots;
    private const string ShotsArg = "--screenshots";
    private const string ShotsDir = "res://../../docs/screenshots"; // repo docs/, next to README

    public override void _Ready()
    {
        _main = GetParent<Main>();
        _shots = Array.IndexOf(OS.GetCmdlineUserArgs(), ShotsArg) >= 0 && DisplayServer.GetName() != "headless";
        _ = Run();
    }

    private async Task Run()
    {
        try
        {
            await Frames(10);
            Check(_main.CurrentScreen == Main.Screen.Home, "starts on the home screen");
            await Shot("home");
            // Both CONTINUE buttons showing is the tallest menu: every button must stay inside the 960x540 base.
            _main.HomeNode.Open(canContinue: true, canContinueField: true);
            await Frames(2);
            foreach (var b in FindAll<Button>(_main.HomeNode))
            {
                Rect2 r = b.GetGlobalRect();
                r.Position -= _main.HomeNode.GetGlobalRect().Position;
                Check(r.Position.Y >= 0 && r.End.Y <= WindowFit.BaseHeight - 24 && r.Position.X >= 0 && r.End.X <= WindowFit.BaseWidth,
                      $"home button {b.Name} fits the frame with every option shown ({r})");
            }
            await Shot("home_full");
            _main.HomeNode.Open(SaveStore.Exists(), SaveStore.FieldExists());
            await Frames(2); // let the containers lay the menu out again before anything clicks it
            if (DisplayServer.GetName() != "headless")
            {
                var win = GetWindow();
                GD.Print($"  info window {win.Size.X}x{win.Size.Y}, usable {DisplayServer.ScreenGetUsableRect(win.CurrentScreen).Size}, " +
                         $"max integer scale {WindowFit.MaxScale(win)}, stretch scale {GetViewport().GetFinalTransform().X.X}");
                Check(win.Mode != Window.ModeEnum.Windowed ||
                      (win.Size.X % WindowFit.BaseWidth == 0 && win.Size.Y % WindowFit.BaseHeight == 0 &&
                       win.Size.X / WindowFit.BaseWidth == win.Size.Y / WindowFit.BaseHeight),
                    "default window is an integer multiple of 960x540");
            }

            await PlayDefault();
            Check(_main.CurrentScreen == Main.Screen.Playing, "PLAY opens the board");

            var session = _main.Session;
            var board = _main.BoardNode;
            int w = ((ChainSweep.Core.Grid.RectGrid)session.Grid).Width; // Ante 1 is always rect (GAMELOGIC §11.1)
            int centre = Centre(session);
            Check(session.Run.IsActive && session.Run.Ante == 1 && session.BoardKind == ChainSweep.Core.Run.BoardKind.Small &&
                  session.Target == session.TargetFor(1, ChainSweep.Core.Run.BoardKind.Small), "PLAY starts Ante 1 Small Field at its target");
            Check(SaveStore.Exists(), "a new run is saved at board start");
            await Move(CellWindowPos(centre));
            Check(board.HoverCell == centre, $"hover picks the centre cell (got {board.HoverCell})");

            await Click(CellWindowPos(centre), MouseButton.Left);
            Check(session.Board.IsGenerated && session.Board.IsRevealed(centre), "LMB press+release digs the cell");
            Check(session.BoardScore.ToDouble() > 0, "the first dig scores");
            Check(session.ComboCount == 1, "the first dig starts the combo at 1");

            int hidden = -1;
            for (int c = 0; c < session.Board.Count && hidden < 0; c++)
                if (session.Board.IsHidden(c)) hidden = c;
            if (hidden >= 0)
            {
                await Click(CellWindowPos(hidden), MouseButton.Right);
                Check(session.Board.IsFlagged(hidden), "RMB flags a hidden cell");
            }
            await Frames(20);
            await Shot("rect_board");

            await Key(global::Godot.Key.Escape);
            Check(_main.CurrentScreen == Main.Screen.Paused, "Esc pauses");
            double frozen = session.NowMs;
            double remaining = session.ComboRemainingMs;
            await Frames(20);
            Check(session.NowMs == frozen && session.ComboRemainingMs == remaining, "pause freezes game time and the combo timer");

            await ClickButton("SETTINGS");
            Check(_main.CurrentScreen == Main.Screen.Settings, "SETTINGS opens from pause");
            await Key(global::Godot.Key.Escape);
            Check(_main.CurrentScreen == Main.Screen.Paused, "Esc in settings returns to pause");
            await Key(global::Godot.Key.Escape);
            Check(_main.CurrentScreen == Main.Screen.Playing, "Esc in pause resumes");

            if (DisplayServer.GetName() != "headless")
            {
                var window = GetWindow();
                Vector2I original = window.Size;
                Vector2I[] sizes = { new(1440, 810), new(1000, 700), new(1920, 1000), new(960, 540) };
                int probe = 5 * w + 3;
                foreach (var size in sizes)
                {
                    window.Size = size;
                    await Frames(6);
                    await Move(CellWindowPos(probe));
                    Check(board.HoverCell == probe, $"picking at window {size.X}x{size.Y} (got {board.HoverCell})");
                    await Move(CellWindowPos(probe + 1));
                    Check(board.HoverCell == probe + 1, $"picking neighbour at window {size.X}x{size.Y}");
                }
                // Fullscreen: on a 1080p screen this is the ×2 integer scale.
                window.Mode = Window.ModeEnum.Fullscreen;
                await Frames(10);
                GD.Print($"  info fullscreen {window.Size.X}x{window.Size.Y}, stretch scale {GetViewport().GetFinalTransform().X.X}");
                await Move(CellWindowPos(probe));
                Check(board.HoverCell == probe, $"picking in fullscreen (got {board.HoverCell})");
                window.Mode = Window.ModeEnum.Windowed;
                await Frames(6);
                window.Size = original;
                await Frames(4);
            }

            await RunM3(session, board);
            await RunM4(session);
            await RunM5(session, board);
            await RunM6(session, board);
            await RunM7(session);
            await RunM8(session);
            await RunM9(session);
            await RunItemsPlus(session);
        }
        catch (Exception e)
        {
            Fail("exception: " + e);
        }

        await Frames(45); // let the last UI sounds finish before quitting
        GD.Print(_failures == 0 ? "SMOKE OK" : $"SMOKE FAIL: {_failures} check(s) failed");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    /// <summary>
    /// M3: a dig scores through an equipped item, a consumable is used from its key, then Full Clear → cash out →
    /// shop → buy → reorder → next board.
    /// </summary>
    private async Task RunM3(ChainSweep.Core.BoardSession session, BoardView board)
    {
        await Key(global::Godot.Key.R);
        Check(_main.CurrentScreen == Main.Screen.Playing && !session.Board.IsGenerated, "R starts a fresh run");
        // Test setup through the public loadout API (what a kit will do in M7); every action below is real input.
        session.SetItem(0, "shovel");
        session.SetConsumable(0, "scan");
        int centre = Centre(session);
        await Click(CellWindowPos(centre), MouseButton.Left);
        Check(HasRow(session, 0, "shovel"), "a dig with Shovel equipped has a ledger row from slot 0");
        Check(_main.ItemBar.IsJiggling(0), "the Shovel card jiggles after the dig");

        int target = FirstHiddenSafe(session);
        if (target >= 0)
        {
            await Move(CellWindowPos(target));
            await Key(global::Godot.Key.Key1);
            Check(session.Board.IsRevealed(target), "key 1 uses Scan on the hovered tile");
            Check(session.Consumables[0] is null, "the used consumable leaves its slot");
        }
        else Fail("no hidden safe tile to scan");

        // Clear the board with real clicks: unflag safe flags, dig every hidden safe tile.
        for (int guard = 0; guard < 400 && session.IsBoardActive; guard++)
        {
            int c = FirstHiddenSafe(session);
            if (c < 0) break;
            if (session.Board.IsFlagged(c)) await Click(CellWindowPos(c), MouseButton.Right);
            await Click(CellWindowPos(c), MouseButton.Left);
        }
        Check(session.CanCashOut && session.EndReason == ChainSweep.Core.BoardEndReason.FullClear,
            $"digging every safe tile is a Full Clear above the target (end {session.EndReason}, hearts {session.Hearts}, score {session.BoardScore.ToDouble()} / {session.Target}, max combo {session.MaxComboThisBoard})");

        int goldBefore = session.Gold;
        await Key(global::Godot.Key.Enter);
        Check(_main.CurrentScreen == Main.Screen.CashOut, "Enter after Full Clear opens the cash out");
        await Frames(40);
        await Shot("cash_out");
        Check(session.Gold == goldBefore + session.LastCashOut.Total && session.LastCashOut.Total > 0, "cash out pays its total");

        await ClickNamed("CashOutContinue");
        Check(_main.CurrentScreen == Main.Screen.Shop, "CONTINUE opens the shop");
        await Shot("shop");
        int buy = AffordableItemOffer(session);
        if (buy >= 0)
        {
            int gold = session.Gold, price = session.Shop.ItemOffers[buy].Price;
            string id = session.Shop.ItemOffers[buy].Id;
            await ClickNamed("BuyItem" + buy.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Check(session.Slots.Count == 2 && session.Slots[1]?.Id == id && session.Gold == gold - price, "BUY puts the item in the next slot and takes its price");

            // Drag slot 0 onto slot 1: the order swaps.
            Vector2 a = ToWindow(_main.GetGlobalTransform() * ItemBarView.SlotCentre(0));
            Vector2 b = ToWindow(_main.GetGlobalTransform() * ItemBarView.SlotCentre(1));
            await Move(a);
            Input.ParseInputEvent(new InputEventMouseButton { Position = a, GlobalPosition = a, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left });
            await Frames(2);
            Input.ParseInputEvent(new InputEventMouseMotion { Position = b, GlobalPosition = b, ButtonMask = MouseButtonMask.Left });
            await Frames(2);
            Input.ParseInputEvent(new InputEventMouseButton { Position = b, GlobalPosition = b, ButtonIndex = MouseButton.Left, Pressed = false });
            await Frames(3);
            Check(session.Slots[0]?.Id == id && session.Slots[1]?.Id == "shovel", "dragging a card onto another swaps them");
        }
        else Fail("no affordable item offer after cash out (gold " + session.Gold + ")");

        var next = GetTree().Root.FindChild("NextBoard", recursive: true, owned: false) as Button;
        Check(next is not null && next.Text.Contains("BIG"), "the shop previews the next board (" + next?.Text + ")");
        await ClickNamed("NextBoard");
        Check(_main.CurrentScreen == Main.Screen.Playing && session.IsBoardActive && !session.Board.IsGenerated, "NEXT BOARD starts the next board");
        Check(session.Slots.Count == (buy >= 0 ? 2 : 1), "items carry over to the next board");
        Check(session.BoardKind == ChainSweep.Core.Run.BoardKind.Big &&
              session.Target == session.TargetFor(1, ChainSweep.Core.Run.BoardKind.Big), "the next board is Ante 1 Big Field with its target");
    }

    /// <summary>
    /// M4: early cash out with the CASH OUT button, save in the shop → Home → CONTINUE restores it, the Boss Field,
    /// a mid-board save → Home → CONTINUE replays it, then a forced game over (dig mines) → run over screen → Home.
    /// </summary>
    private async Task RunM4(ChainSweep.Core.BoardSession session)
    {
        var bigTarget = session.Target;
        // Dig with real clicks until the target is reached, then cash out early from the button.
        for (int guard = 0; guard < 400 && session.IsBoardActive && !session.TargetReached; guard++)
        {
            int c = FirstHiddenSafe(session);
            if (c < 0) break;
            if (session.Board.IsFlagged(c)) await Click(CellWindowPos(c), MouseButton.Right);
            await Click(CellWindowPos(c), MouseButton.Left);
        }
        Check(session.TargetReached && session.CanCashOut, "reaching the target allows cashing out (" + session.BoardScore + " / " + bigTarget + ")");
        bool early = session.IsBoardActive;
        await ClickNamed("CashOutButton");
        Check(_main.CurrentScreen == Main.Screen.CashOut, "CASH OUT button opens the tally" + (early ? " (early)" : ""));
        await ClickNamed("CashOutContinue");
        Check(_main.CurrentScreen == Main.Screen.Shop, "CONTINUE opens the shop");

        // Shop save → Home → Continue.
        ulong shopHash = session.StateHash();
        await Key(global::Godot.Key.Escape);
        await ClickButton("HOME");
        Check(_main.CurrentScreen == Main.Screen.Home && SaveStore.Exists(), "pause → HOME keeps the save");
        await ClickNamed("HomeContinue");
        Check(_main.CurrentScreen == Main.Screen.Shop && _main.LoadedStateHash == shopHash && session.StateHash() == shopHash,
            "CONTINUE restores the run in its shop (same state hash)");

        await ClickNamed("NextBoard");
        Check(session.BoardKind == ChainSweep.Core.Run.BoardKind.Boss && session.Boss is not null &&
              session.Target == session.TargetFor(1, ChainSweep.Core.Run.BoardKind.Boss), "third board is the Boss Field (" + session.Boss?.Name + ")");

        // Mid-board save: a few digs, pause, Home, Continue → replayed board.
        for (int i = 0; i < 3 && session.IsBoardActive; i++)
        {
            int c = i == 0 ? Centre(session) : FirstHiddenSafe(session);
            if (c < 0) break;
            await Click(CellWindowPos(c), MouseButton.Left);
        }
        await Key(global::Godot.Key.Escape);
        ulong boardHash = session.StateHash();
        int revealed = CountRevealed(session);
        await ClickButton("HOME");
        await ClickNamed("HomeContinue");
        Check(_main.CurrentScreen == Main.Screen.Playing && _main.LoadedStateHash == boardHash && CountRevealed(session) == revealed,
            "CONTINUE replays a mid-board save (same state hash, " + revealed + " tiles open)");

        // Forced game over: dig mines with real clicks until the run ends.
        for (int guard = 0; guard < 200 && !session.Run.IsOver && session.IsBoardActive; guard++)
        {
            int mine = FirstHiddenMine(session);
            if (mine < 0) break;
            await Click(CellWindowPos(mine), MouseButton.Left);
            if (guard == 0) await FxPreviewShot(session);
        }
        Check(session.Run.IsOver && session.Hearts == 0, "digging mines runs out of hearts and ends the run");
        Check(!SaveStore.Exists(), "a lost run deletes its save");
        await Key(global::Godot.Key.Enter);
        Check(_main.CurrentScreen == Main.Screen.RunEnd && !_main.RunEnd.IsWin, "Enter after the last heart shows the run over screen");
        await ClickNamed("RunEndSecondary");
        Check(_main.CurrentScreen == Main.Screen.Home, "HOME returns to the title screen");
        var cont = GetTree().Root.FindChild("HomeContinue", recursive: true, owned: false) as Button;
        Check(cont is not null && !cont.Visible, "no CONTINUE after the run ended");
    }

    /// <summary>
    /// M5: for each environment event, a fresh run whose first board gets the event through the dev hook (before
    /// its first command, so it is part of the board's start state), then real clicks and cursor moves, game time
    /// pushed past the cooldowns, the event's own visuals, pause hiding (Fog/Eclipse), and save → Home → CONTINUE
    /// with the event active (same state hash).
    /// </summary>
    private async Task RunM5(ChainSweep.Core.BoardSession session, BoardView board)
    {
        string[] ids = { "sandstorm", "fog", "flood", "eclipse", "gold_rush", "blood_moon", "aftershock", "mirage" };
        foreach (string id in ids)
        {
            await PlayDefault();
            Check(_main.CurrentScreen == Main.Screen.Playing && !session.Board.IsGenerated, $"[{id}] PLAY starts a fresh board");
            _main.DevSetEvent(id);
            await Frames(2);
            Check(session.ActiveEvent?.Id == id && _main.HudNode.BannerVisible, $"[{id}] the event is active and its banner shows");

            int centre = Centre(session);
            await Click(CellWindowPos(centre), MouseButton.Left);
            Check(session.Board.IsRevealed(centre), $"[{id}] the first dig opens the centre");
            if (id == "gold_rush")
            {
                int veins = 0;
                for (int c = 0; c < session.Board.Count; c++)
                    if ((session.Board.FlagsAt(c) & ChainSweep.Core.Board.CellFlags.Gold) != 0) veins++;
                Check(veins > 0, $"[{id}] gold veins are placed after the first action ({veins})");
            }
            if (id == "blood_moon")
            {
                Check(LastRowSource(session) == "blood_moon", $"[{id}] the x2 is the last ledger row");
            }

            // A few more real digs with the cursor moving over the board.
            for (int i = 0; i < 4 && session.IsBoardActive; i++)
            {
                int c = FirstDiggable(session);
                if (c < 0) break;
                await Move(CellWindowPos(c));
                Check(session.CursorCell == c || !session.Board.IsHidden(c), $"[{id}] the cursor reaches Core");
                await Click(CellWindowPos(c), MouseButton.Left);
            }

            if (session.IsBoardActive)
            {
                switch (id)
                {
                    case "sandstorm":
                        _main.DevAdvance(session.EventNextDueMs - session.NowMs + 1); // the wind warning
                        await Frames(2);
                        Check(board.WindVisible, $"[{id}] the wind arrow warns before the gust");
                        _main.DevAdvance(session.EventNextDueMs - session.NowMs + 1); // the gust
                        await Frames(2);
                        Check(CountFlag(session, ChainSweep.Core.Board.CellFlags.Sand) > 0, $"[{id}] the gust buries tiles in sand");
                        break;
                    case "fog":
                    case "eclipse":
                        _main.DevAdvance(3000); // Eclipse: the numbers fade
                        await Frames(2);
                        Check(session.Visibility(-1) is not null, $"[{id}] the board has a visibility mask");
                        await Key(global::Godot.Key.Escape);
                        Check(board.Concealed, $"[{id}] pausing hides the board");
                        await Key(global::Godot.Key.Escape);
                        Check(!board.Concealed, $"[{id}] resuming shows it again");
                        break;
                    case "flood":
                        for (int i = 0; i < 24 && session.IsBoardActive && session.FloodLevel == 0; i++)
                        {
                            int c = FirstDiggable(session);
                            if (c < 0) break;
                            await Click(CellWindowPos(c), MouseButton.Left);
                        }
                        Check(session.FloodLevel > 0 || !session.IsBoardActive, $"[{id}] the water rises after 20 actions (level {session.FloodLevel})");
                        break;
                    case "aftershock":
                        _main.DevAdvance(31_000);
                        await Frames(2);
                        Check(session.EventNextDueMs > session.NowMs, $"[{id}] the shift ran and the next one is scheduled");
                        break;
                    default:
                        _main.DevAdvance(16_000);
                        await Frames(2);
                        break;
                }
            }

            // Save → Home → CONTINUE with the event active.
            await Frames(3);
            await Key(global::Godot.Key.Escape);
            ulong hash = session.StateHash();
            await ClickButton("HOME");
            await ClickNamed("HomeContinue");
            Check(_main.CurrentScreen == Main.Screen.Playing && _main.LoadedStateHash == hash && session.ActiveEvent?.Id == id,
                $"[{id}] CONTINUE replays the board with its event (same state hash)");
            await Frames(10); // draw a few frames of the event's visuals
            await Key(global::Godot.Key.Escape);
            await ClickButton("HOME");
        }
    }

    /// <summary>
    /// M6: a fresh run board forced to hex through the dev hook (with Sandstorm), picking checked for every cell and
    /// for the centre, rim corners and side cells through real mouse moves at several window sizes, then dig, flag and
    /// chord with real clicks, a gust on hex, and save → Home → CONTINUE (same state hash, still hex).
    /// </summary>
    private async Task RunM6(ChainSweep.Core.BoardSession session, BoardView board)
    {
        await PlayDefault();
        Check(_main.CurrentScreen == Main.Screen.Playing && !session.Board.IsGenerated, "[hex] PLAY starts a fresh board");
        _main.DevSetBoardShape(ChainSweep.Core.Grid.GridShape.Hex);
        _main.DevSetEvent("sandstorm");
        await Frames(3);
        Check(session.BoardShape == ChainSweep.Core.Grid.GridShape.Hex && board.IsHexLayout,
            $"[hex] the dev hook makes a hex board (radius {session.BoardSize}, tile {board.TileSize.X}x{board.TileSize.Y})");
        var hex = (ChainSweep.Core.Grid.HexGrid)session.Grid;
        int r = hex.Radius;

        // Picking in board space: each tile's centre and points well inside it map back to that tile.
        int bad = 0;
        float dx = board.TileSize.X * 0.35f, dy = board.TileSize.Y * 0.3f;
        for (int c = 0; c < session.Board.Count; c++)
        {
            var p = board.CellCenter(c);
            if (board.CellAt(p) != c) bad++;
            foreach (var o in new[] { new Vector2(dx, 0), new Vector2(-dx, 0), new Vector2(0, dy), new Vector2(0, -dy),
                                      new Vector2(dx * 0.7f, dy * 0.7f), new Vector2(-dx * 0.7f, -dy * 0.7f) })
                if (board.CellAt(p + o) != c) bad++;
        }
        Check(bad == 0, $"[hex] pixel -> axial picking hits every tile's centre and inner points ({bad} misses)");
        Check(board.CellAt(board.CellCenter(hex.CellAt(-r, 0)!.Value) - new Vector2(board.TileSize.X, 0)) == -1,
            "[hex] a point left of the rim is off the board");

        int[] probes =
        {
            hex.CentreCell, hex.CellAt(r, -r)!.Value, hex.CellAt(-r, r)!.Value, hex.CellAt(0, -r)!.Value,
            hex.CellAt(0, r)!.Value, hex.CellAt(r, 0)!.Value, hex.CellAt(-r, 0)!.Value, hex.CellAt(1, -r)!.Value,
            hex.CellAt(1, 0)!.Value,
        };
        async Task CheckProbes(string where)
        {
            foreach (int p in probes)
            {
                await Move(CellWindowPos(p));
                Check(board.HoverCell == p, $"[hex] picking {hex.Coords(p)} {where} (got {board.HoverCell})");
            }
        }
        await CheckProbes("at the default window");
        if (DisplayServer.GetName() != "headless")
        {
            var window = GetWindow();
            Vector2I original = window.Size;
            foreach (var size in new Vector2I[] { new(1440, 810), new(1000, 700), new(1920, 1000), new(960, 540) })
            {
                window.Size = size;
                await Frames(6);
                await CheckProbes($"at window {size.X}x{size.Y}");
            }
            window.Size = original;
            await Frames(4);
        }

        // Dig, flag, chord with real clicks.
        int centre = hex.CentreCell;
        await Click(CellWindowPos(centre), MouseButton.Left);
        Check(session.Board.IsRevealed(centre) && session.ComboCount == 1, "[hex] LMB digs the centre");
        int mine = FirstHiddenMine(session);
        if (mine >= 0)
        {
            await Click(CellWindowPos(mine), MouseButton.Right);
            Check(session.Board.IsFlagged(mine), "[hex] RMB flags a hex tile");
            await Click(CellWindowPos(mine), MouseButton.Right);
        }
        int chord = ChordableNumber(session);
        if (chord >= 0)
        {
            foreach (int n in session.Grid.Neighbours(chord).ToArray()) // a span can't live across an await
                if (session.Board.IsMine(n) && session.Board.IsHidden(n) && !session.Board.IsFlagged(n))
                    await Click(CellWindowPos(n), MouseButton.Right);
            int before = CountRevealed(session);
            await Click(CellWindowPos(chord), MouseButton.Left);
            Check(CountRevealed(session) > before, $"[hex] LMB on a satisfied number chords ({CountRevealed(session) - before} opened)");
            await Frames(20);
            await Shot("hex_board");
        }
        else Fail("[hex] no number to chord");

        // Sandstorm on hex: the warning, then a gust that leaves the cursor's hex alone.
        if (session.IsBoardActive)
        {
            await Move(CellWindowPos(centre));
            _main.DevAdvance(session.EventNextDueMs - session.NowMs + 1);
            await Frames(2);
            Check(board.WindVisible, "[hex] the wind arrow warns before the gust");
            _main.DevAdvance(session.EventNextDueMs - session.NowMs + 1);
            await Frames(2);
            int sand = CountFlag(session, ChainSweep.Core.Board.CellFlags.Sand), near = 0;
            for (int c = 0; c < session.Board.Count; c++)
                if ((session.Board.FlagsAt(c) & ChainSweep.Core.Board.CellFlags.Sand) != 0 && hex.Distance(c, session.CursorCell) <= 1) near++;
            Check(sand > 0 && near == 0, $"[hex] the gust buries {sand} tiles, none next to the cursor");
        }

        // Save → Home → CONTINUE.
        await Frames(3);
        await Key(global::Godot.Key.Escape);
        ulong hash = session.StateHash();
        await ClickButton("HOME");
        await ClickNamed("HomeContinue");
        Check(_main.CurrentScreen == Main.Screen.Playing && _main.LoadedStateHash == hash &&
              session.BoardShape == ChainSweep.Core.Grid.GridShape.Hex && board.IsHexLayout,
            "[hex] CONTINUE replays the hex board (same state hash)");
        await Move(CellWindowPos(probes[1]));
        Check(board.HoverCell == probes[1], "[hex] picking still works after CONTINUE");
        await Frames(10);
        await Key(global::Godot.Key.Escape);
        await ClickButton("HOME");
    }

    /// <summary>Home PLAY → Run Setup → START with whatever kit and stake it shows (Classic / White until M7's phase).</summary>
    private async Task PlayDefault()
    {
        await ClickNamed("HomePlay");
        Check(_main.CurrentScreen == Main.Screen.Setup, "PLAY opens Run Setup");
        await ClickNamed("SetupStart");
    }

    /// <summary>
    /// M7: a kit unlock through the dev hook (Speed Kit: combo 20) and a White win (Red), then Run Setup picks them with
    /// real clicks; the effects show in state and on the HUD; a lost run lands in history and the collection; two more
    /// early losses bring the Gentle offer, which is off until clicked; the Gentle run has the longer window and a leaf
    /// in history; Collection and History open from Home.
    /// </summary>
    private async Task RunM7(ChainSweep.Core.BoardSession session)
    {
        var rules = _main.ProfileRules;
        var p = _main.Profile;
        Check(_main.CurrentScreen == Main.Screen.Home, "[meta] back on the home screen");
        Check(p.History.Count > 0 && ProfileStore.Exists(), $"[meta] earlier smoke runs are in history ({p.History.Count}) and the profile is on disk");

        // Kit lock → dev unlock. Earlier phases may already have reached combo 20 with real clicks.
        bool wasLocked = !rules.IsKitUnlocked(p, "speed_kit");
        await ClickNamed("HomePlay");
        for (int i = 0; i < 10 && _main.Setup.KitId != "speed_kit"; i++) await ClickNamed("SetupKitNext");
        Check(_main.Setup.KitId == "speed_kit", "[meta] > steps to the Speed Kit");
        var start = GetTree().Root.FindChild("SetupStart", recursive: true, owned: false) as Button;
        if (wasLocked) Check(start is { Disabled: true }, "[meta] a locked kit can't START");
        await Key(global::Godot.Key.Escape);
        var unlock = _main.DevEditProfile(pp =>
        {
            pp.Stats.BestCombo = Math.Max(pp.Stats.BestCombo, 20);
            if (!pp.StakeWins.ContainsKey("classic")) pp.StakeWins["classic"] = 0; // a White win → Red
            pp.GentleStreak = 0;
        });
        Check(rules.IsKitUnlocked(p, "speed_kit") && (!wasLocked || unlock.UnlockedKits.Contains("speed_kit")),
            "[meta] reaching combo 20 unlocks the Speed Kit");
        Check(rules.IsStakeUnlocked(p, "speed_kit", 1), "[meta] a White win unlocks Red");

        // Pick Speed Kit + Red with real clicks.
        await ClickNamed("HomePlay");
        Check(_main.Setup.KitId == "speed_kit", "[meta] Run Setup keeps the last kit shown");
        await ClickNamed("SetupStake1");
        Check(_main.Setup.StakeId == "red" && start is { Disabled: false }, "[meta] the Red stake chip selects Red");
        int before = p.History.Count;
        await ClickNamed("SetupStart");
        var run = session.Run;
        Check(_main.CurrentScreen == Main.Screen.Playing && run.Kit.Id == "speed_kit" && run.Stake.Id == "red",
            "[meta] START begins a Speed Kit run on Red");
        Check(session.Hearts == 1, $"[meta] Speed Kit (2 hearts) on Red (-1) starts with 1 heart (got {session.Hearts})");
        Check(_main.HudNode.SetupText.Contains("SPEED KIT") && _main.HudNode.SetupText.Contains("RED"),
            "[meta] the HUD shows kit and stake (" + _main.HudNode.SetupText + ")");
        // M6 left its hex run saved at Home: starting a new one records it as abandoned.
        Check(p.History.Count == before + 1 && p.History[0].Result == RunResult.Abandoned,
            "[meta] the unfinished M6 run is recorded as abandoned");
        before = p.History.Count;

        // Play: the window is +1 s.
        await Click(CellWindowPos(Centre(session)), MouseButton.Left);
        double baseWindow = session.Tuning.Combo.Tiers[0].WindowMs;
        Check(session.ComboCount == 1 && session.ComboWindowMs == baseWindow + 1000 && session.ComboRemainingMs > baseWindow,
            $"[meta] the combo window is {session.ComboWindowMs} ms (base {baseWindow} + 1000)");
        Check(p.Collection.Kits.Contains("speed_kit"), "[meta] the kit is in the collection");

        // Game over → history.
        await LoseWithClicks(session);
        Check(session.Run.IsOver, "[meta] one mine ends the 1-heart run");
        var e = p.History.Count > before ? p.History[0] : null;
        Check(e is { Kit: "speed_kit", Stake: "red", Result: RunResult.Loss, Ante: 1 } && e.Seed == session.RunSeed && e.Date.Length > 0,
            "[meta] the loss is in history (kit, stake, ante, seed, date " + e?.Date + ")");
        Check(ProfileStore.Read().History.Count == p.History.Count, "[meta] the profile file has the entry");
        await Key(global::Godot.Key.Enter);
        Check(_main.CurrentScreen == Main.Screen.RunEnd, "[meta] run over screen");
        await ClickNamed("RunEndPrimary");
        Check(_main.CurrentScreen == Main.Screen.Setup, "[meta] NEW RUN opens Run Setup");

        // Two more early losses → the Gentle offer.
        for (int k = 0; k < 2; k++)
        {
            Check(!_main.Setup.GentleShown, $"[meta] no Gentle offer after {k + 1} loss(es)");
            await ClickNamed("SetupStart");
            await Click(CellWindowPos(Centre(session)), MouseButton.Left);
            await LoseWithClicks(session);
            await Key(global::Godot.Key.Enter);
            await ClickNamed("RunEndPrimary");
        }
        Check(_main.CurrentScreen == Main.Screen.Setup && _main.Setup.GentleShown && rules.IsGentleOffered(p),
            "[meta] three early losses in a row bring the Gentle offer");
        var gentle = GetTree().Root.FindChild("SetupGentle", recursive: true, owned: false) as CheckButton;
        Check(gentle is { ButtonPressed: false }, "[meta] the Gentle seed is offered, not forced (off)");
        await ClickNamed("SetupGentle");
        Check(gentle is { ButtonPressed: true }, "[meta] clicking accepts it");
        await ClickNamed("SetupStart");
        Check(session.Run.Gentle && session.ComboWindowModifierMs == 1000 + session.Tuning.Meta.GentleComboWindowMs,
            $"[meta] the Gentle run adds {session.Tuning.Meta.GentleComboWindowMs} ms to the window (modifier {session.ComboWindowModifierMs})");
        Check(!rules.IsGentleOffered(p), "[meta] the offer is used up");
        await Click(CellWindowPos(Centre(session)), MouseButton.Left);
        await LoseWithClicks(session);
        Check(p.History[0].Gentle, "[meta] the Gentle run is marked in history");
        await Key(global::Godot.Key.Enter);
        await ClickNamed("RunEndSecondary");

        // Home → History and Collection.
        await ClickNamed("HomeHistory");
        Check(_main.CurrentScreen == Main.Screen.History && _main.History.RowCount == p.History.Count && _main.History.LeafCount >= 1,
            $"[meta] History lists {_main.History.RowCount} runs with {_main.History.LeafCount} leaf");
        await ClickNamed("HistoryBack");
        await ClickNamed("HomeCollection");
        Check(_main.CurrentScreen == Main.Screen.Collection && _main.Collection.BodyText.Contains("Speed Kit") &&
              _main.Collection.BodyText.Contains("???"), "[meta] Collection shows seen entries and ??? for the rest");
        await Key(global::Godot.Key.Escape);
        Check(_main.CurrentScreen == Main.Screen.Home, "[meta] Esc returns home");
    }

    /// <summary>
    /// M8 Endless Field: ENDLESS FIELD from Home, a real dig on the start tile, a dig that crosses into the next chunk,
    /// WASD and middle-drag scrolling with picking checked after each (and at other window sizes), the minimap updating,
    /// pause → HOME → CONTINUE FIELD (same state hash), END FIELD → the end screen, the submission accepted by the
    /// leaderboard (validator), a tampered copy rejected, and the entry on the Leaderboard screen.
    /// </summary>
    private async Task RunM8(ChainSweep.Core.BoardSession session)
    {
        Check(_main.CurrentScreen == Main.Screen.Home, "[field] on the home screen");
        await ClickNamed("HomeEndless");
        if (_main.CurrentScreen == Main.Screen.Home) await ClickNamed("HomeNewField"); // an old field save: start a new one
        var view = _main.FieldNode;
        Check(_main.CurrentScreen == Main.Screen.Playing && session.IsField && view.Visible && _main.Minimap.Visible && !_main.BoardNode.Visible,
            "[field] ENDLESS FIELD starts a field (field view and minimap shown)");
        Check(session.Hearts == session.Tuning.Endless.StartingHearts && session.ActiveEvent is null && !session.CanCashOut,
            "[field] field rules: starting hearts, no event, no cash out");
        Check(SaveStore.FieldExists(), "[field] the field is saved at its start");
        var cash = GetTree().Root.FindChild("CashOutButton", recursive: true, owned: false) as Button;
        Check(cash is { Visible: true, Text: "END FIELD" }, "[field] the cash-out button reads END FIELD");

        var (sx, sy) = session.Field.Grid.StartTile;
        await Move(TileWindowPos(sx, sy));
        Check(view.HoverTile == new Vector2I(sx, sy), $"[field] hover picks the start tile (got {view.HoverTile})");
        int mapBefore = _main.Minimap.UpdateCount;
        await Click(TileWindowPos(sx, sy), MouseButton.Left);
        Check(Revealed(session, sx, sy) && session.BoardScore.ToDouble() > 0 && session.ComboCount == 1, "[field] LMB digs the start tile and scores");
        await Frames(10);
        Check(_main.Minimap.UpdateCount > mapBefore && _main.Minimap.PixelAt(sx, sy) is { } px && px.IsEqualApprox(Palette.Paper),
            "[field] the minimap updates and shows the opened start tile");

        // Across the border: a safe tile of chunk (1, 0) next to the start chunk (a 0 on the rim cascades over).
        int size = session.Field.ChunkSize, generated = session.Field.ChunksGenerated;
        var target = FindSafeHidden(session, view, size - 1, size, prefersZero: true);
        if (target is { } t0)
        {
            await Click(TileWindowPos(t0.X, t0.Y), MouseButton.Left);
            bool east = false;
            for (int y = 0; y < size && !east; y++) east = Revealed(session, size, y);
            Check(east && session.Field.TryGetChunk(new ChainSweep.Core.Endless.ChunkCoord(1, 0), out var ch) && ch.Opened &&
                  session.Field.ChunksGenerated > generated,
                $"[field] a dig at ({t0.X},{t0.Y}) opens chunk (1,0) and generates its neighbours ({generated} -> {session.Field.ChunksGenerated} chunks)");
        }
        else Fail("[field] no safe tile on the chunk border in view");

        // RMB flags a mine in view.
        var mine = FindMineHidden(session, view);
        if (mine is { } m)
        {
            await Click(TileWindowPos(m.X, m.Y), MouseButton.Right);
            Check(session.Field.TryReadTile(m.X, m.Y, out var mf, out _) && (mf & ChainSweep.Core.Board.CellFlags.Flagged) != 0, "[field] RMB flags a tile");
        }

        // Scroll with D (keyboard), then check picking on the moved view.
        var cam0 = view.Camera;
        Input.ParseInputEvent(new InputEventKey { Keycode = global::Godot.Key.D, PhysicalKeycode = global::Godot.Key.D, Pressed = true });
        await Frames(20);
        Input.ParseInputEvent(new InputEventKey { Keycode = global::Godot.Key.D, PhysicalKeycode = global::Godot.Key.D, Pressed = false });
        await Frames(3);
        Check(view.Camera.X > cam0.X && view.Camera.Y == cam0.Y, $"[field] holding D scrolls east ({cam0} -> {view.Camera})");
        await CheckFieldPicking(view, "after WASD scrolling");

        // Middle-drag scrolls the other way.
        var cam1 = view.Camera;
        Vector2 a = TileWindowPos(sx, sy), b = a + ToWindow(new Vector2(60, 26)) - ToWindow(Vector2.Zero);
        await Move(a);
        Input.ParseInputEvent(new InputEventMouseButton { Position = a, GlobalPosition = a, ButtonIndex = MouseButton.Middle, Pressed = true, ButtonMask = MouseButtonMask.Middle });
        await Frames(2);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = b, GlobalPosition = b, ButtonMask = MouseButtonMask.Middle });
        await Frames(2);
        Input.ParseInputEvent(new InputEventMouseButton { Position = b, GlobalPosition = b, ButtonIndex = MouseButton.Middle, Pressed = false });
        await Frames(3);
        Check(view.Camera == cam1 - new Vector2I(60, 26), $"[field] middle-drag moves the view by the drag ({cam1} -> {view.Camera})");
        await CheckFieldPicking(view, "after dragging");
        if (DisplayServer.GetName() != "headless")
        {
            var window = GetWindow();
            Vector2I original = window.Size;
            foreach (var wsize in new Vector2I[] { new(1440, 810), new(1000, 700), new(1920, 1000), new(960, 540) })
            {
                window.Size = wsize;
                await Frames(6);
                await CheckFieldPicking(view, $"at window {wsize.X}x{wsize.Y}");
            }
            window.Size = original;
            await Frames(4);
        }

        // A few more digs in view (the minimap follows), then pause → HOME → CONTINUE FIELD.
        for (int i = 0; i < 6 && session.IsBoardActive; i++)
        {
            var d = FindSafeHidden(session, view, int.MinValue, int.MaxValue, prefersZero: false);
            if (d is not { } dd) break;
            await Click(TileWindowPos(dd.X, dd.Y), MouseButton.Left);
        }
        await Frames(3);
        await Key(global::Godot.Key.Escape);
        ulong hash = session.StateHash();
        int log = session.CommandLog.Length;
        await ClickButton("HOME");
        Check(_main.CurrentScreen == Main.Screen.Home && SaveStore.FieldExists(), "[field] pause → HOME keeps the field save");
        await ClickNamed("HomeEndless");
        Check(_main.HomeNode.FieldMenuOpen, "[field] ENDLESS FIELD with a field save asks CONTINUE FIELD / NEW FIELD");
        await ClickNamed("HomeContinueField");
        Check(_main.CurrentScreen == Main.Screen.Playing && session.IsField && _main.LoadedStateHash == hash &&
              session.CommandLog.Length == log, $"[field] CONTINUE FIELD replays the field (same state hash at load, {log} commands)");
        await Move(TileWindowPos(sx, sy));
        Check(view.HoverTile == new Vector2I(sx, sy), "[field] picking works after CONTINUE FIELD");

        // END FIELD → end screen → the submission is accepted; a tampered copy is rejected.
        await ClickNamed("CashOutButton");
        Check(!session.IsBoardActive && session.EndReason == ChainSweep.Core.BoardEndReason.Retired && session.Run.IsOver, "[field] END FIELD ends the field");
        await Frames(30); // the end-click guard
        await Key(global::Godot.Key.Enter);
        Check(_main.CurrentScreen == Main.Screen.FieldEnd, "[field] Enter shows the field end screen");
        for (int i = 0; i < 60 && _main.LastSubmitResult is null; i++) await Frames(1);
        var r = _main.LastSubmitResult;
        Check(r is { Accepted: true, Rank: 1 } && _main.Leaderboard.Count == 1 && _main.FieldEnd.ResultText.Contains("accepted"),
            $"[field] the submission is accepted by the validator (#{r?.Rank}, {r?.Verdict}: {r?.Reason})");
        Check(!SaveStore.FieldExists(), "[field] a finished field deletes its save");
        var bad = await _main.DevSubmitTampered();
        Check(!bad.Accepted && bad.Verdict == ChainSweep.Core.Replay.ReplayVerdict.ScoreMismatch && _main.Leaderboard.Count == 1,
            $"[field] a tampered score is rejected ({bad.Verdict}: {bad.Reason})");
        await ClickNamed("FieldEndLeaderboard");
        for (int i = 0; i < 10 && _main.LeaderboardNode.RowCount == 0; i++) await Frames(1);
        string shown = session.TotalScore.ToDisplayString(session.Tuning.Display.ScientificThreshold, session.Tuning.Display.ScientificDecimals);
        Check(_main.CurrentScreen == Main.Screen.Leaderboard && _main.LeaderboardNode.RowCount == 1 && _main.LeaderboardNode.BodyText.Contains(shown),
            $"[field] the Leaderboard screen shows the entry ({shown})");
        await ClickNamed("LeaderboardBack");
        Check(_main.CurrentScreen == Main.Screen.FieldEnd, "[field] BACK returns to the end screen");
        await ClickNamed("FieldEndHome");
        Check(_main.CurrentScreen == Main.Screen.Home, "[field] HOME returns to the title screen");
        await ClickNamed("HomeLeaderboard");
        Check(_main.CurrentScreen == Main.Screen.Leaderboard && _main.LeaderboardNode.RowCount == 1, "[field] the leaderboard opens from Home too");
        await Key(global::Godot.Key.Escape);
        Check(_main.CurrentScreen == Main.Screen.Home, "[field] Esc closes it");
    }

    /// <summary>
    /// M9: the settings screen's new controls change the palette (and rebuild the tile sprites), the CRT layer and the
    /// music bus; a key rebind (New run → N) and the left-handed swap work in play; the score count-up ticks, the swirl
    /// follows the combo, and the music picks its loop. Everything is restored to the defaults afterwards.
    /// </summary>
    private async Task RunM9(ChainSweep.Core.BoardSession session)
    {
        var settings = _main.Settings;
        Check(_main.CurrentScreen == Main.Screen.Home, "[m9] on the home screen");
        await ClickButton("SETTINGS");
        Check(_main.CurrentScreen == Main.Screen.Settings, "[m9] SETTINGS opens from Home");

        int version = Palette.Version;
        var tilesBefore = TileArt.Get(24, 24, false);
        Color chip = Palette.Chip;
        var cb = GetTree().Root.FindChild("OptColourblind", recursive: true, owned: false) as OptionButton;
        if (cb is null) Fail("[m9] colour-blind option not found");
        else
        {
            cb.Select(1);
            cb.EmitSignal(OptionButton.SignalName.ItemSelected, 1);
        }
        Check(settings.ColorBlind == 1 && Palette.Mode == Palette.ColorBlindMode.Deuteranopia && Palette.Version != version &&
              Palette.Chip != chip && !ReferenceEquals(TileArt.Get(24, 24, false), tilesBefore),
            "[m9] the colour-blind preset swaps the chip colour and rebuilds the tile sprites");
        await ClickNamed("OptHighcontrasttiles");
        Check(settings.HighContrast && Palette.HighContrast, "[m9] clicking High-contrast tiles turns it on");
        await ClickNamed("OptCRTeffect");
        Check(settings.Crt && _main.BackdropNode.CrtOn, "[m9] clicking CRT effect shows the CRT layer");
        var music = GetTree().Root.FindChild("OptMusicvolume", recursive: true, owned: false) as HSlider;
        if (music is null) Fail("[m9] music slider not found");
        else music.Value = 0.3;
        int bus = AudioServer.GetBusIndex("Music");
        Check(Mathf.IsEqualApprox(settings.MusicVolume, 0.3f) && bus >= 0 && AudioServer.GetBusVolumeDb(bus) < 0,
            "[m9] the music slider sets the Music bus");
        await Shot("settings");

        await ClickNamed("BindNewRun");
        Check(_main.SettingsNode.Listening == KeyAction.NewRun, "[m9] a rebind button waits for a key");
        await Key(global::Godot.Key.N);
        Check(settings.KeyFor(KeyAction.NewRun) == global::Godot.Key.N && _main.SettingsNode.Listening is null &&
              _main.CurrentScreen == Main.Screen.Settings, "[m9] the next key binds New run to N (and doesn't leave the screen)");
        await ClickNamed("BindLedger");
        await Key(global::Godot.Key.N);
        Check(settings.KeyFor(KeyAction.Ledger) == global::Godot.Key.N && settings.KeyFor(KeyAction.NewRun) == global::Godot.Key.Tab,
            "[m9] binding a taken key swaps the two actions");
        await ClickNamed("ResetKeys");
        Check(settings.KeyFor(KeyAction.Ledger) == global::Godot.Key.Tab && settings.KeyFor(KeyAction.NewRun) == global::Godot.Key.R,
            "[m9] RESET KEYS restores the defaults");
        await ClickNamed("BindNewRun");
        await Key(global::Godot.Key.N);
        await ClickNamed("OptLefthandedmouse");
        Check(settings.LeftHanded, "[m9] clicking Left-handed mouse turns it on");
        await Key(global::Godot.Key.Escape);
        Check(_main.CurrentScreen == Main.Screen.Home, "[m9] Esc closes settings");

        // Play with the new settings: RMB digs, LMB flags, N starts a new run, R does nothing.
        int ticks = 0;
        Action onTick = () => ticks++;
        _main.HudNode.ScoreTicked += onTick;
        await PlayDefault();
        Check(_main.CurrentScreen == Main.Screen.Playing, "[m9] a run starts");

        int centre = Centre(session);
        await Click(CellWindowPos(centre), MouseButton.Right);
        Check(session.Board.IsGenerated && session.Board.IsRevealed(centre), "[m9] left-handed: RMB digs");
        int hidden = FirstHiddenSafe(session);
        if (hidden >= 0)
        {
            await Click(CellWindowPos(hidden), MouseButton.Left);
            Check(session.Board.IsFlagged(hidden), "[m9] left-handed: LMB flags");
        }
        // A second dig (the first dig's score just shows: the HUD is rebuilt when the board generates).
        int second = -1;
        for (int c = 0; c < session.Board.Count && second < 0; c++)
            if (session.Board.IsHidden(c) && !session.Board.IsFlagged(c) && !session.Board.IsMine(c)) second = c;
        if (second >= 0) await Click(CellWindowPos(second), MouseButton.Right);
        await Frames(30);
        Check(ticks > 0, $"[m9] the board score counts up with ticks ({ticks})");
        Check(_main.BackdropNode.Speed > 0, "[m9] the felt swirl moves");
        Check(_main.Audio.MusicLoop == MusicSynth.Calm || AudioServer.GetDriverName() == "Dummy",
            $"[m9] Ante 1 plays the calm loop (loop {_main.Audio.MusicLoop}, driver {AudioServer.GetDriverName()})");
        await Frames(4);
        await Shot("rect_board_contrast");
        await Key(global::Godot.Key.R);
        Check(session.Board.IsGenerated, "[m9] R no longer starts a new run once New run is on N");
        await Key(global::Godot.Key.N);
        Check(_main.CurrentScreen == Main.Screen.Playing && !session.Board.IsGenerated, "[m9] N starts a new run");
        _main.HudNode.ScoreTicked -= onTick;

        // Restore the defaults (the smoke settings file is deleted at the next start anyway).
        await Key(global::Godot.Key.Escape);
        await ClickButton("SETTINGS");
        if (cb is not null) { cb.Select(0); cb.EmitSignal(OptionButton.SignalName.ItemSelected, 0); }
        await ClickNamed("OptHighcontrasttiles");
        await ClickNamed("OptCRTeffect");
        await ClickNamed("OptLefthandedmouse");
        await ClickNamed("ResetKeys");
        Check(Palette.Mode == Palette.ColorBlindMode.Off && !Palette.HighContrast && !_main.BackdropNode.CrtOn && !settings.LeftHanded &&
              settings.KeyFor(KeyAction.NewRun) == global::Godot.Key.R, "[m9] settings back to the defaults");
        await Key(global::Godot.Key.Escape);
        await Key(global::Godot.Key.Escape);
        Check(_main.CurrentScreen == Main.Screen.Playing, "[m9] back in play");
    }

    /// <summary>
    /// Items+: a full loadout (10 item slots, 4 consumable slots) fits the HUD row; a dig scores through the new items;
    /// keys 1–4 use a Survey Map, a Tile Charm and two Tools (key 4 is the new consumable key). Shot: hud_full.
    /// </summary>
    private async Task RunItemsPlus(ChainSweep.Core.BoardSession session)
    {
        Check(_main.CurrentScreen == Main.Screen.Playing && !session.Board.IsGenerated, "[items+] a fresh board");
        int slots = session.Slots.Capacity, cons = session.Consumables.Capacity;
        Check(slots == 10 && cons == 4, $"[items+] 10 item slots and 4 consumable slots (got {slots} / {cons})");
        string[] items = { "prospector", "first_blood", "monochrome", "fossil", "overclock", "calm_mind", "tip_jar", "mirror", "twin_engines", "leader" };
        for (int i = 0; i < items.Length && i < slots; i++) session.SetItem(i, items[i]);
        string[] tools = { "map_1", "charm_echo", "compass", "metal_detector" };
        for (int i = 0; i < tools.Length && i < cons; i++) session.SetConsumable(i, tools[i]);
        await Frames(4);
        Check(session.Slots.Count == 10, "[items+] ten items held");
        Check(ItemBarView.SlotSize == 50 && ItemBarView.SlotRect(slots - 1).End.X <= ItemBarView.RowWidth,
            $"[items+] ten cards fit the item row (size {ItemBarView.SlotSize}, row ends at {ItemBarView.SlotRect(slots - 1).End.X})");
        Check(ConsumableBarView.Origin.X + ConsumableBarView.SlotRect(cons - 1).End.X <= WindowFit.BaseWidth,
            "[items+] four consumable cards fit inside 960 px");

        int centre = Centre(session);
        await Click(CellWindowPos(centre), MouseButton.Left);
        Check(session.Board.IsGenerated && session.Board.IsRevealed(centre), "[items+] the first dig opens the board");
        Check(HasRow(session, 0, "prospector") || HasRow(session, 1, "first_blood"), "[items+] the dig scores through the new items");

        int levelBefore = session.Run.MapLevel(1);
        await Key(global::Godot.Key.Key1);
        Check(session.Consumables[0] is null && session.Run.MapLevel(1) == levelBefore + 1, "[items+] key 1 reads Survey Map 1 (+1 level)");

        int target = FirstHiddenSafe(session);
        if (target >= 0) await Move(CellWindowPos(target));
        await Key(global::Godot.Key.Key2);
        int charmed = 0;
        for (int c = 0; c < session.Board.Count; c++) if (session.CharmAt(c) is not null) charmed++;
        Check(session.Consumables[1] is null && charmed > 0, $"[items+] key 2 places Echo charms ({charmed} tiles)");

        await Key(global::Godot.Key.Key3);
        Check(session.Consumables[2] is null, "[items+] key 3 uses the Compass");
        await Move(CellWindowPos(centre));
        await Key(global::Godot.Key.Key4);
        Check(session.Consumables[3] is null, "[items+] key 4 uses the Metal Detector");
        await Frames(20);
        await Shot("hud_full");
    }

    /// <summary>Hover picks the right world tile for a few tiles in view (corners and middle).</summary>
    private async Task CheckFieldPicking(FieldView view, string where)
    {
        var (x0, y0, x1, y1) = view.VisibleTiles;
        var probes = new[] { new Vector2I(x0 + 1, y0 + 1), new Vector2I(x1 - 2, y0 + 1), new Vector2I((x0 + x1) / 2, (y0 + y1) / 2), new Vector2I(x0 + 1, y1 - 2), new Vector2I(x1 - 2, y1 - 2) };
        foreach (var p in probes)
        {
            await Move(TileWindowPos(p.X, p.Y));
            Check(view.HoverTile == p, $"[field] picking ({p.X},{p.Y}) {where} (got {view.HoverTile})");
        }
    }

    private static bool Revealed(ChainSweep.Core.BoardSession s, int x, int y) =>
        s.Field.TryReadTile(x, y, out var f, out _) && (f & ChainSweep.Core.Board.CellFlags.Revealed) != 0;

    /// <summary>A hidden safe, unflagged tile in view with x in [xMin, xMax] (a 0 first when asked).</summary>
    private static Vector2I? FindSafeHidden(ChainSweep.Core.BoardSession s, FieldView view, int xMin, int xMax, bool prefersZero)
    {
        Vector2I? any = null;
        var (x0, y0, x1, y1) = view.VisibleTiles;
        for (int y = y0; y < y1; y++)
        {
            for (int x = Math.Max(x0, xMin); x < x1 && x <= xMax; x++)
            {
                if (!view.IsOnScreen(x, y) || !s.Field.TryReadTile(x, y, out var f, out int n)) continue;
                if ((f & (ChainSweep.Core.Board.CellFlags.Revealed | ChainSweep.Core.Board.CellFlags.Mine | ChainSweep.Core.Board.CellFlags.Flagged)) != 0) continue;
                if (!prefersZero || n == 0) return new Vector2I(x, y);
                any ??= new Vector2I(x, y);
            }
        }
        return any;
    }

    private static Vector2I? FindMineHidden(ChainSweep.Core.BoardSession s, FieldView view)
    {
        var (x0, y0, x1, y1) = view.VisibleTiles;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                if (view.IsOnScreen(x, y) && s.Field.TryReadTile(x, y, out var f, out _) &&
                    (f & ChainSweep.Core.Board.CellFlags.Mine) != 0 && (f & (ChainSweep.Core.Board.CellFlags.Revealed | ChainSweep.Core.Board.CellFlags.Flagged)) == 0)
                    return new Vector2I(x, y);
        return null;
    }

    private Vector2 TileWindowPos(int x, int y)
    {
        var view = _main.FieldNode;
        return ToWindow(view.GetGlobalTransform() * view.TileCenter(x, y));
    }

    private async Task LoseWithClicks(ChainSweep.Core.BoardSession session)
    {
        for (int guard = 0; guard < 50 && !session.Run.IsOver && session.IsBoardActive; guard++)
        {
            int mine = FirstHiddenMine(session);
            if (mine < 0) break;
            await Click(CellWindowPos(mine), MouseButton.Left);
        }
    }

    /// <summary>A revealed number whose hidden neighbours include a safe tile (chording it opens something).</summary>
    private static int ChordableNumber(ChainSweep.Core.BoardSession s)
    {
        var b = s.Board;
        for (int c = 0; c < b.Count; c++)
        {
            if (!b.IsRevealed(c) || b.IsMine(c) || b.NumberAt(c) == 0) continue;
            foreach (int n in s.Grid.Neighbours(c))
                if (b.IsHidden(n) && !b.IsMine(n) && (b.FlagsAt(n) & ChainSweep.Core.Board.CellFlags.Sand) == 0) return c;
        }
        return -1;
    }

    private static string LastRowSource(ChainSweep.Core.BoardSession s)
    {
        var rows = s.LastLedger.Entries;
        return rows.Length > 0 ? rows[rows.Length - 1].Op.Source : "";
    }

    private static int CountFlag(ChainSweep.Core.BoardSession s, ChainSweep.Core.Board.CellFlags flag)
    {
        int n = 0;
        for (int c = 0; c < s.Board.Count; c++) if ((s.Board.FlagsAt(c) & flag) != 0) n++;
        return n;
    }

    /// <summary>A hidden safe tile that isn't flagged or under water.</summary>
    private static int FirstDiggable(ChainSweep.Core.BoardSession s)
    {
        var b = s.Board;
        for (int c = 0; c < b.Count; c++)
        {
            var f = b.FlagsAt(c);
            if ((f & (ChainSweep.Core.Board.CellFlags.Revealed | ChainSweep.Core.Board.CellFlags.Flagged | ChainSweep.Core.Board.CellFlags.Flooded)) != 0) continue;
            if (b.IsGenerated && b.IsMine(c)) continue;
            return c;
        }
        return -1;
    }

    private static int Centre(ChainSweep.Core.BoardSession s) => s.Grid.CentreCell;

    private static int CountRevealed(ChainSweep.Core.BoardSession s)
    {
        int n = 0;
        for (int c = 0; c < s.Board.Count; c++) if (s.Board.IsRevealed(c)) n++;
        return n;
    }

    private static int FirstHiddenMine(ChainSweep.Core.BoardSession s)
    {
        var b = s.Board;
        if (!b.IsGenerated) return -1;
        for (int c = 0; c < b.Count; c++)
            if (b.IsHidden(c) && b.IsMine(c) && !b.IsFlagged(c)) return c;
        return -1;
    }

    private static bool HasRow(ChainSweep.Core.BoardSession s, int slot, string source)
    {
        foreach (var e in s.LastLedger.Entries) if (e.Slot == slot && e.Op.Source == source) return true;
        return false;
    }

    private static int AffordableItemOffer(ChainSweep.Core.BoardSession s)
    {
        var offers = s.Shop.ItemOffers;
        for (int i = 0; i < offers.Length; i++)
            if (!offers[i].IsEmpty && !offers[i].Sold && offers[i].Price <= s.Gold) return i;
        return -1;
    }

    private static int FirstHiddenSafe(ChainSweep.Core.BoardSession s)
    {
        var b = s.Board;
        // Before the first dig nothing is placed yet: any tile is safe.
        for (int c = 0; c < b.Count; c++)
            if (b.IsHidden(c) && (!b.IsGenerated || !b.IsMine(c))) return c;
        return -1;
    }

    private async Task ClickNamed(string name)
    {
        var b = GetTree().Root.FindChild(name, recursive: true, owned: false) as Button;
        if (b is null || !b.IsVisibleInTree()) { Fail($"button not found: {name} (screen {_main.CurrentScreen}, save on disk {SaveStore.Exists()})"); return; }
        if (b.Disabled) { Fail("button disabled: " + name); return; }
        await Click(ToWindow(b.GetGlobalRect().GetCenter()), MouseButton.Left);
    }

    /// <summary>
    /// With <c>-- --smoke --screenshots</c> (windowed): saves the viewport (the 960×540 base, before the integer
    /// upscale) as docs/screenshots/<paramref name="name"/>.png for review.
    /// </summary>
    /// <summary>
    /// With screenshots only: spawns every particle effect at fixed spots on the live board, lets them run 4 frames and
    /// saves fx_preview.png, so the FX can be reviewed in one still (presentation only, no game state changes).
    /// </summary>
    private async Task FxPreviewShot(ChainSweep.Core.BoardSession session)
    {
        if (!_shots || !session.HasBoard) return;
        var fx = _main.Fx;
        double now = session.NowMs;
        var board = _main.BoardRect;
        fx.Explode(board.Position + new Vector2(60, 60), now);
        fx.HeartShards(HudView.HeartAnchor(1), now);
        fx.Sparkle(HudView.ComboAnchor, Palette.Tier(3), 16, now, 10);
        fx.Sparkle(HudView.TargetAnchor, Palette.Gold, 16, now, 20);
        fx.Sparkle(board.Position + new Vector2(board.Size.X - 60, 60), Palette.Gold, 10, now);
        fx.SandStream(board, now);
        _main.HudNode.PreviewFireTier = 4;                        // CHAIN GOD fire on the combo bar
        fx.Fireworks(HudView.ComboBarRect, Palette.Tier(4), 5, now - 400); // launched 400 ms ago: some mid-burst
        await Frames(1);
        GD.Print($"  fx preview: {session.NowMs - now:F0} ms of game time before the shot");
        await Shot("fx_preview");
        _main.HudNode.PreviewFireTier = -1;
    }

    private async Task Shot(string name)
    {
        if (!_shots) return;
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        string dir = ProjectSettings.GlobalizePath(ShotsDir);
        DirAccess.MakeDirRecursiveAbsolute(dir);
        var img = GetViewport().GetTexture().GetImage();
        Error err = img.SavePng(System.IO.Path.Combine(dir, name + ".png"));
        GD.Print(err == Error.Ok ? "  shot " + name + ".png" : "  shot " + name + " failed: " + err);
    }

    private void Check(bool ok, string what)
    {
        if (ok) GD.Print("  ok   " + what);
        else Fail(what);
    }

    private void Fail(string what)
    {
        _failures++;
        GD.PrintErr("  FAIL " + what);
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Canvas (viewport) position → window pixels, through the stretch transform.</summary>
    private Vector2 ToWindow(Vector2 canvas) => GetViewport().GetFinalTransform() * canvas;

    private Vector2 CellWindowPos(int cell)
    {
        var board = _main.BoardNode;
        return ToWindow(board.GetGlobalTransform() * board.CellCenter(cell));
    }

    private async Task ClickButton(string text)
    {
        Button? b = Find(GetTree().Root, text);
        if (b is null) { Fail("button not found: " + text); return; }
        await Click(ToWindow(b.GetGlobalRect().GetCenter()), MouseButton.Left);
    }

    private static System.Collections.Generic.List<T> FindAll<T>(Node node, System.Collections.Generic.List<T>? into = null) where T : Node
    {
        into ??= new System.Collections.Generic.List<T>();
        foreach (Node c in node.GetChildren())
        {
            if (c is T t && (c is not CanvasItem ci || ci.IsVisibleInTree())) into.Add(t);
            FindAll(c, into);
        }
        return into;
    }

    private static Button? Find(Node node, string text)
    {
        if (node is Button b && b.IsVisibleInTree() && b.Text == text) return b;
        foreach (Node child in node.GetChildren())
        {
            Button? hit = Find(child, text);
            if (hit is not null) return hit;
        }
        return null;
    }

    private async Task Move(Vector2 at)
    {
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        await Frames(3);
    }

    private async Task Click(Vector2 at, MouseButton button)
    {
        await Move(at);
        MouseButtonMask mask = button == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right;
        Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = true, ButtonMask = mask });
        await Frames(2);
        Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = false });
        await Frames(3);
    }

    private async Task Key(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        await Frames(2);
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
        await Frames(3);
    }
}
