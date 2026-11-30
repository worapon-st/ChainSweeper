using System;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Player settings (presentation only, not rules), persisted to <c>user://settings.cfg</c> with
/// <see cref="ConfigFile"/>. ARTSTYLE §5/§9/§10/§12: volumes (master, music, SFX), window, CRT, reduce motion, screen
/// shake, flashing, animation speed, colour-blind preset, high-contrast tiles, left-handed mouse and key bindings.
/// </summary>
public sealed class GameSettings
{
    /// <summary>The settings file (the smoke test points it elsewhere, so it never touches the player's settings).</summary>
    public static string Path { get; set; } = "user://settings.cfg";

    /// <summary>Selectable animation speeds (ARTSTYLE §9: ×1 / ×1.5 / ×2).</summary>
    public static readonly float[] AnimationSpeeds = { 1f, 1.5f, 2f };

    /// <summary>Default keys per <see cref="KeyAction"/> (README controls).</summary>
    public static readonly Key[] DefaultKeys = { Key.Key1, Key.Key2, Key.Key3, Key.Tab, Key.R, Key.Enter, Key.Key4 };

    /// <summary>The key action of consumable slot <paramref name="slot"/> (0-based), or null past the fourth.</summary>
    public static KeyAction? ConsumableAction(int slot) => slot switch
    {
        0 => KeyAction.Consumable1,
        1 => KeyAction.Consumable2,
        2 => KeyAction.Consumable3,
        3 => KeyAction.Consumable4,
        _ => null,
    };

    /// <summary>The consumable slot (0-based) of a key action, or −1.</summary>
    public static int ConsumableSlot(KeyAction a) => a switch
    {
        KeyAction.Consumable1 => 0,
        KeyAction.Consumable2 => 1,
        KeyAction.Consumable3 => 2,
        KeyAction.Consumable4 => 3,
        _ => -1,
    };

    /// <summary>Keys that can't be bound: they are the fixed menu / window keys.</summary>
    public static bool IsReserved(Key k) => k is Key.Escape or Key.F11 or Key.None;

    /// <summary>0..1 linear.</summary>
    public float MasterVolume { get; set; } = 0.8f;
    public float MusicVolume { get; set; } = 0.6f;
    public float SfxVolume { get; set; } = 0.8f;
    /// <summary>0 = auto (largest integer multiple of the 960×540 base that fits the screen).</summary>
    public int WindowScale { get; set; }
    public bool Fullscreen { get; set; }
    /// <summary>ARTSTYLE §5 optional CRT (scanlines + slight curvature): off by default.</summary>
    public bool Crt { get; set; }
    public bool ScreenShake { get; set; } = true;
    public bool ReduceMotion { get; set; }
    /// <summary>ARTSTYLE §12 flashing toggle: mine-hit flash, Aftershock number flash, tier-up and target flashes.</summary>
    public bool Flashing { get; set; } = true;
    /// <summary>Index into <see cref="AnimationSpeeds"/>.</summary>
    public int AnimationSpeedIndex { get; set; }
    /// <summary>ARTSTYLE §12 colour-blind preset (<see cref="Palette.ColorBlindMode"/>).</summary>
    public int ColorBlind { get; set; }
    /// <summary>ARTSTYLE §12 high-contrast tiles.</summary>
    public bool HighContrast { get; set; }
    /// <summary>ARTSTYLE §12 left-handed mouse: RMB digs / chords, LMB flags.</summary>
    public bool LeftHanded { get; set; }

    private readonly Key[] _keys = (Key[])DefaultKeys.Clone();

    public float AnimationSpeed => AnimationSpeeds[Mathf.Clamp(AnimationSpeedIndex, 0, AnimationSpeeds.Length - 1)];

    public Key KeyFor(KeyAction a) => _keys[(int)a];

    /// <summary>The action bound to <paramref name="k"/>, or null.</summary>
    public KeyAction? ActionFor(Key k)
    {
        for (int i = 0; i < _keys.Length; i++)
            if (_keys[i] == k) return (KeyAction)i;
        return null;
    }

    /// <summary>Binds <paramref name="k"/>; an action that had it takes this action's old key (a swap, never a clash).</summary>
    public bool Bind(KeyAction a, Key k)
    {
        if (IsReserved(k)) return false;
        if (ActionFor(k) is { } other && other != a) _keys[(int)other] = _keys[(int)a];
        _keys[(int)a] = k;
        return true;
    }

    public void ResetKeys() => Array.Copy(DefaultKeys, _keys, _keys.Length);

    public static GameSettings Load()
    {
        var s = new GameSettings();
        var cfg = new ConfigFile();
        if (cfg.Load(Path) != Error.Ok) return s; // first run or unreadable: defaults
        s.MasterVolume = Mathf.Clamp((float)cfg.GetValue("audio", "master", s.MasterVolume), 0, 1);
        s.MusicVolume = Mathf.Clamp((float)cfg.GetValue("audio", "music", s.MusicVolume), 0, 1);
        s.SfxVolume = Mathf.Clamp((float)cfg.GetValue("audio", "sfx", s.SfxVolume), 0, 1);
        s.WindowScale = Mathf.Max(0, (int)cfg.GetValue("video", "window_scale", s.WindowScale));
        s.Fullscreen = (bool)cfg.GetValue("video", "fullscreen", s.Fullscreen);
        s.Crt = (bool)cfg.GetValue("video", "crt", s.Crt);
        s.ScreenShake = (bool)cfg.GetValue("accessibility", "screen_shake", s.ScreenShake);
        s.ReduceMotion = (bool)cfg.GetValue("accessibility", "reduce_motion", s.ReduceMotion);
        s.Flashing = (bool)cfg.GetValue("accessibility", "flashing", s.Flashing);
        s.AnimationSpeedIndex = Mathf.Clamp((int)cfg.GetValue("accessibility", "animation_speed", s.AnimationSpeedIndex),
            0, AnimationSpeeds.Length - 1);
        s.ColorBlind = Mathf.Clamp((int)cfg.GetValue("accessibility", "color_blind", s.ColorBlind), 0, Palette.ColorBlindNames.Length - 1);
        s.HighContrast = (bool)cfg.GetValue("accessibility", "high_contrast", s.HighContrast);
        s.LeftHanded = (bool)cfg.GetValue("controls", "left_handed", s.LeftHanded);
        foreach (KeyAction a in Enum.GetValues<KeyAction>())
        {
            var k = (Key)(long)cfg.GetValue("controls", KeyName(a), (long)s.KeyFor(a));
            s.Bind(a, k);
        }
        return s;
    }

    public void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("audio", "master", MasterVolume);
        cfg.SetValue("audio", "music", MusicVolume);
        cfg.SetValue("audio", "sfx", SfxVolume);
        cfg.SetValue("video", "window_scale", WindowScale);
        cfg.SetValue("video", "fullscreen", Fullscreen);
        cfg.SetValue("video", "crt", Crt);
        cfg.SetValue("accessibility", "screen_shake", ScreenShake);
        cfg.SetValue("accessibility", "reduce_motion", ReduceMotion);
        cfg.SetValue("accessibility", "flashing", Flashing);
        cfg.SetValue("accessibility", "animation_speed", AnimationSpeedIndex);
        cfg.SetValue("accessibility", "color_blind", ColorBlind);
        cfg.SetValue("accessibility", "high_contrast", HighContrast);
        cfg.SetValue("controls", "left_handed", LeftHanded);
        foreach (KeyAction a in Enum.GetValues<KeyAction>()) cfg.SetValue("controls", KeyName(a), (long)KeyFor(a));
        Error err = cfg.Save(Path);
        if (err != Error.Ok) GD.PushWarning($"Could not save {Path}: {err}");
    }

    private static string KeyName(KeyAction a) => a switch
    {
        KeyAction.Consumable1 => "key_consumable_1",
        KeyAction.Consumable2 => "key_consumable_2",
        KeyAction.Consumable3 => "key_consumable_3",
        KeyAction.Consumable4 => "key_consumable_4",
        KeyAction.Ledger => "key_ledger",
        KeyAction.NewRun => "key_new_run",
        _ => "key_cash_out",
    };
}
