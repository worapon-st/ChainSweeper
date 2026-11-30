using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARCHITECTURE §12.2 FX pooling: score popups and pixel particles live in fixed arrays allocated once and
/// recycled round-robin; nothing is instantiated during play. Everything is drawn in one <c>_Draw</c> on whole
/// pixels (ARTSTYLE §2), only while something is alive. Visual only: Core state is already final when an
/// effect starts, and effects never block input (ARTSTYLE §9).
/// </summary>
public sealed partial class FxPool : Node2D
{
    // ARTSTYLE §9 timings (base, before the animation-speed setting).
    private const double PopupMs = 400;     // score popup: rise, then fly to the left-column boxes
    private const double PopupRiseShare = 0.5;
    private const int PopupRisePx = 14;
    private const double BurstMs = 700;     // full-clear burst
    private const double ShatterMs = 300;   // combo break shards
    private const double ExplodeMs = 450;   // mine dig: sparks from the tile, with the 300 ms shake
    private const double HeartShardMs = 350; // the lost heart breaks into shards (heart break, ARTSTYLE §9)
    private const double SparkleMs = 520;   // tier up, gold, charms, consumables, target reached
    private const int PopupCapacity = 32;
    private const int ParticleCapacity = 384;
    // Tier-up fireworks over the combo bar: a rocket climbs, then bursts into a ring that falls and shrinks.
    private const double RocketMs = 260;
    private const double FireworkBurstMs = 750;
    private const double FireworkStaggerMs = 140;
    private const int FireworkSparks = 26;
    private const float RocketSpeed = 0.17f; // px per ms upward
    private const int BurstCount = 64;
    private const int ShatterCount = 14;
    private const int ExplodeCount = 26;
    private const int HeartShardCount = 10;
    private const int SandCount = 44;
    private const float SandSpeedMin = 0.35f, SandSpeedMax = 0.6f; // px per ms, left to right like the wind warning
    private const int PopupFont = 16;
    private const int PopupOutline = 4;
    private const int PopupDigitPx = 16;   // "+85 x7": chunky numerals (ARTSTYLE §8 popup digits)
    private const float Gravity = 0.0009f;  // px per ms²

    private static readonly Color[] BurstColors = { Palette.Gold, Palette.Mint, Palette.Chip, Palette.Mult, Palette.Ivory };
    private static readonly Color[] SandColors = { Palette.Sand, Palette.SandDark };

    private struct Popup
    {
        public bool Active;
        public string Text;
        public Color Color;
        public Vector2 From, To;
        public float Width;
        public bool Numeric;
        public double Start, Duration;
    }

    private struct Particle
    {
        public bool Active;
        public Vector2 From, Velocity;
        public Color Color;
        public int Size;
        public float Gravity;  // 1 = normal fall, 0 = drifts (sand)
        public bool Shrink;    // sparkles shrink by whole pixels as they fade
        public double Start, Duration;
    }

    private readonly Popup[] _popups = new Popup[PopupCapacity];
    private readonly Particle[] _particles = new Particle[ParticleCapacity];
    private int _nextPopup, _nextParticle;
    private bool _alive;
    private double _now;
    private Font _font = null!;
    private GameSettings _settings = new();
    // Effects draw from their own generator, never the global one: run and field seeds come from GD.Randi, and the
    // smoke test seeds that, so cosmetic randomness must not shift them.
    private readonly RandomNumberGenerator _rng = new();

    private double Rand(double from, double to) => from + (to - from) * _rng.Randf();

    public override void _Ready()
    {
        _font = PixelFont.Label;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public void Bind(GameSettings settings) => _settings = settings;

    private double Scaled(double ms) => ms / _settings.AnimationSpeed;

    /// <summary>"+chips" (blue) and "×mult" (red) rise from the tile and fly to their boxes (ARTSTYLE §9).</summary>
    public void SpawnScore(Vector2 at, string chips, string mult, Vector2 chipsBox, Vector2 multBox, double now)
    {
        AddPopup(chips, Palette.Chip, at, chipsBox, now);
        ref Popup c = ref _popups[(_nextPopup + PopupCapacity - 1) % PopupCapacity];
        AddPopup(mult, Palette.Mult, at, multBox, now);
        ref Popup m = ref _popups[(_nextPopup + PopupCapacity - 1) % PopupCapacity];
        // Side by side, centred on the tile: "+85 x7".
        float gap = 4, total = c.Width + gap + m.Width;
        c.From = new Vector2(Mathf.Floor(at.X - total / 2 + c.Width / 2), at.Y);
        m.From = new Vector2(Mathf.Floor(at.X + total / 2 - m.Width / 2), at.Y);
    }

    /// <summary>A short line of text that rises and fades (e.g. "-1 HEART").</summary>
    public void SpawnText(Vector2 at, string text, Color color, double now) => AddPopup(text, color, at, at, now);

    /// <summary>Full Clear: pixel confetti from the board centre (skipped under reduce motion).</summary>
    public void Burst(Vector2 centre, double now)
    {
        if (_settings.ReduceMotion) return;
        for (int i = 0; i < BurstCount; i++)
        {
            float angle = (float)Rand(0, Mathf.Tau);
            float speed = (float)Rand(0.12, 0.42);
            AddParticle(centre, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) - 0.6f) * speed,
                BurstColors[i % BurstColors.Length], 2 + (i & 1) * 2, Scaled(BurstMs), now);
        }
    }

    /// <summary>Combo break: the combo number shatters into pixels (ARTSTYLE §9).</summary>
    public void Shatter(Vector2 at, Color color, double now)
    {
        if (_settings.ReduceMotion) return;
        for (int i = 0; i < ShatterCount; i++)
        {
            var from = at + new Vector2((float)Rand(-14, 14), (float)Rand(-10, 4));
            var vel = new Vector2((float)Rand(-0.08, 0.08), (float)Rand(-0.12, 0.02));
            AddParticle(from, vel, color, 2, Scaled(ShatterMs), now);
        }
    }

    /// <summary>Mine dig: dark and red sparks burst from the tile (skipped under reduce motion).</summary>
    public void Explode(Vector2 at, double now)
    {
        if (_settings.ReduceMotion) return;
        for (int i = 0; i < ExplodeCount; i++)
        {
            float angle = (float)Rand(0, Mathf.Tau);
            float speed = (float)Rand(0.06, 0.26);
            AddParticle(at, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) - 0.4f) * speed,
                ExplodeColor(i), 2 + (i % 3 == 0 ? 1 : 0), Scaled(ExplodeMs), now, 1f, true);
        }
    }

    // Mine sparks: red core, body, white-hot flecks (ARTSTYLE §4.2). Read live so a colour-blind preset applies.
    private static Color ExplodeColor(int i) => (i & 3) switch
    {
        0 => Palette.Mult,
        1 => Palette.MineBody,
        2 => Palette.Ivory,
        _ => Palette.MultDark,
    };

    /// <summary>A heart is lost: it breaks into heart-red shards that fall (ARTSTYLE §9 "heart breaks").</summary>
    public void HeartShards(Vector2 at, double now)
    {
        if (_settings.ReduceMotion) return;
        for (int i = 0; i < HeartShardCount; i++)
        {
            var from = at + new Vector2((float)Rand(-6, 6), (float)Rand(-5, 5));
            var vel = new Vector2((float)Rand(-0.07, 0.07), (float)Rand(-0.1, 0));
            AddParticle(from, vel, i % 3 == 0 ? Palette.Ivory : Palette.Heart, 2, Scaled(HeartShardMs), now, 1f, false);
        }
    }

    /// <summary>
    /// A soft ring of twinkles that drift out and up, shrinking as they fade: tier up (tier colour), gold gained,
    /// charms, consumables and target reached. Colour keeps its meaning (ARTSTYLE §1). Reduce motion: none.
    /// </summary>
    public void Sparkle(Vector2 at, Color color, int count, double now, float radius = 6)
    {
        if (_settings.ReduceMotion) return;
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Tau * i / count + (float)Rand(-0.3, 0.3);
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float speed = (float)Rand(0.03, 0.09);
            AddParticle(at + dir * radius, dir * speed + new Vector2(0, -0.03f), i % 4 == 0 ? Palette.Ivory : color,
                i % 2 == 0 ? 3 : 2, Scaled(SparkleMs), now, 0.15f, true);
        }
    }

    /// <summary>
    /// Tier-up fireworks (2026-11-27): <paramref name="count"/> rockets rise from points along <paramref name="bar"/>'s
    /// top edge, staggered, and burst into rings in the tier colour with Ivory flecks. Reduce motion: none.
    /// </summary>
    public void Fireworks(Rect2 bar, Color color, int count, double now)
    {
        if (_settings.ReduceMotion || count <= 0) return;
        for (int f = 0; f < count; f++)
        {
            float x = bar.Position.X + bar.Size.X * (f + 0.5f) / count + (float)Rand(-14, 14);
            var from = new Vector2(Mathf.Floor(x), bar.Position.Y);
            double start = now + f * Scaled(FireworkStaggerMs);
            double rise = Scaled(RocketMs);
            var apex = from + new Vector2((float)Rand(-6, 6), -RocketSpeed * (float)RocketMs);
            // The rocket: a 2 px head with a dim trail one step behind.
            AddParticle(from, (apex - from) / (float)rise, Palette.Ivory, 2, rise, start, 0f, false);
            AddParticle(from + new Vector2(0, 3), (apex - from) / (float)rise, new Color(color, 0.6f), 1, rise, start, 0f, false);
            double burstAt = start + rise;
            for (int i = 0; i < FireworkSparks; i++)
            {
                float angle = Mathf.Tau * i / FireworkSparks + (float)Rand(-0.12, 0.12);
                float speed = (float)Rand(0.06, 0.11);
                AddParticle(apex, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed, i % 5 == 0 ? Palette.Ivory : color,
                    i % 3 == 0 ? 3 : 2, Scaled(FireworkBurstMs), burstAt, 0.35f, true);
            }
        }
    }

    /// <summary>Sandstorm gust: sand streams across the board from left to right (ARTSTYLE §9 sand gust, 400 ms).</summary>
    public void SandStream(Rect2 board, double now)
    {
        if (_settings.ReduceMotion || board.Size.X <= 0) return;
        for (int i = 0; i < SandCount; i++)
        {
            float speed = (float)Rand(SandSpeedMin, SandSpeedMax);
            float lead = (float)Rand(0, 60); // staggered start just left of the board
            var from = new Vector2(board.Position.X - lead, board.Position.Y + (float)Rand(0, board.Size.Y));
            double ms = (board.Size.X + lead) / speed;
            AddParticle(from, new Vector2(speed, (float)Rand(-0.02, 0.02)), SandColors[i & 1], 1 + (i % 3 == 0 ? 1 : 0),
                ms, now, 0f, false);
        }
    }

    private void AddPopup(string text, Color color, Vector2 from, Vector2 to, double now)
    {
        ref Popup p = ref _popups[_nextPopup];
        _nextPopup = (_nextPopup + 1) % PopupCapacity;
        p.Active = true;
        p.Text = text;
        p.Color = color;
        p.From = from;
        p.To = to;
        p.Numeric = IsNumeric(text);
        p.Width = p.Numeric ? Numerals.Measure(text, PopupDigitPx) : _font.GetStringSize(text, HorizontalAlignment.Left, -1, PopupFont).X;
        p.Start = now;
        p.Duration = Scaled(PopupMs);
        _alive = true;
    }

    private static bool IsNumeric(string text)
    {
        foreach (char c in text) if (!Numerals.Has(c)) return false;
        return true;
    }

    private void AddParticle(Vector2 from, Vector2 velocity, Color color, int size, double duration, double now,
        float gravity = 1f, bool shrink = false)
    {
        ref Particle p = ref _particles[_nextParticle];
        _nextParticle = (_nextParticle + 1) % ParticleCapacity;
        p.Active = true;
        p.From = from;
        p.Velocity = velocity;
        p.Color = color;
        p.Size = size;
        p.Gravity = gravity;
        p.Shrink = shrink;
        p.Start = now;
        p.Duration = duration;
        _alive = true;
    }

    /// <summary>Per frame with the presentation clock; redraws only while effects are alive.</summary>
    public void Advance(double now)
    {
        _now = now;
        if (!_alive) return;
        bool any = false;
        for (int i = 0; i < _popups.Length; i++)
        {
            if (!_popups[i].Active) continue;
            if (now - _popups[i].Start >= _popups[i].Duration) { _popups[i].Active = false; _popups[i].Text = null!; }
            else any = true;
        }
        for (int i = 0; i < _particles.Length; i++)
        {
            if (!_particles[i].Active) continue;
            if (now - _particles[i].Start >= _particles[i].Duration) _particles[i].Active = false;
            else any = true;
        }
        _alive = any;
        QueueRedraw(); // one last redraw clears the final frame
    }

    /// <summary>Drops every effect (new board, back to home).</summary>
    public void Clear()
    {
        for (int i = 0; i < _popups.Length; i++) { _popups[i].Active = false; _popups[i].Text = null!; }
        for (int i = 0; i < _particles.Length; i++) _particles[i].Active = false;
        _alive = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        bool calm = _settings.ReduceMotion;
        for (int i = 0; i < _particles.Length; i++)
        {
            ref Particle p = ref _particles[i];
            if (!p.Active) continue;
            float t = (float)(_now - p.Start);
            if (t < 0) continue; // a staggered firework that hasn't launched yet
            float k = t / (float)p.Duration;
            Vector2 pos = p.From + p.Velocity * t + new Vector2(0, Gravity * p.Gravity * t * t);
            int size = p.Shrink ? System.Math.Max(1, (int)Mathf.Ceil(p.Size * (1 - k))) : p.Size; // whole pixels only
            DrawRect(new Rect2(pos.Floor(), new Vector2(size, size)), new Color(p.Color, 1 - k * k));
        }
        for (int i = 0; i < _popups.Length; i++)
        {
            ref Popup p = ref _popups[i];
            if (!p.Active) continue;
            float k = (float)((_now - p.Start) / p.Duration);
            Vector2 pos;
            float alpha;
            if (calm || p.From == p.To)
            {
                // Reduce motion: fade in place (a small rise for plain text).
                pos = p.From - new Vector2(0, calm ? 0 : Mathf.Floor(PopupRisePx * k));
                alpha = 1 - k;
            }
            else if (k < PopupRiseShare)
            {
                float r = k / (float)PopupRiseShare;
                pos = p.From - new Vector2(0, PopupRisePx * (1 - (1 - r) * (1 - r)));
                alpha = 1;
            }
            else
            {
                float f = (k - (float)PopupRiseShare) / (1 - (float)PopupRiseShare);
                Vector2 top = p.From - new Vector2(0, PopupRisePx);
                pos = top.Lerp(p.To, f * f);
                alpha = 1 - f * 0.6f;
            }
            pos = pos.Floor();
            var at = new Vector2(Mathf.Floor(pos.X - p.Width / 2), pos.Y);
            if (p.Numeric)
            {
                Numerals.DrawOutlined(this, p.Text, at - new Vector2(0, PopupDigitPx), PopupDigitPx, new Color(p.Color, alpha),
                    new Color(Palette.Panel, alpha));
                continue;
            }
            DrawStringOutline(_font, at, p.Text, HorizontalAlignment.Left, -1, PopupFont, PopupOutline,
                new Color(Palette.Panel, alpha));
            DrawString(_font, at, p.Text, HorizontalAlignment.Left, -1, PopupFont, new Color(p.Color, alpha));
        }
    }
}
