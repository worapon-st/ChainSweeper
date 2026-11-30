using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §5 background: a full-window swirl shader (two slow counter-rotating noise fields mixing Felt dark /
/// Felt light / Felt glow) on a canvas layer behind everything, plus the optional CRT pass (scanlines + slight
/// curvature + vignette) on a layer above everything. The swirl is smooth, not pixel art. Its speed follows the combo
/// tier (idle 0.05, GREAT 0.12, INSANE 0.25, CHAIN GOD 0.4 with a faint gold tint); Boss Fields tint toward Violet,
/// Blood Moon toward Mult dark, Sandstorm toward sand; Fog adds a soft grey vignette. Visual only.
/// shortcut: rendered at the 960×540 viewport like everything else (viewport stretch), and no bloom; upgrade to a
/// window-resolution SubViewport and a glow pass if the soft look matters on 4K.
/// </summary>
public sealed partial class Backdrop : Node
{
    // ARTSTYLE §5 swirl speeds by combo tier index (none, NICE, GREAT, INSANE, CHAIN GOD).
    private static readonly float[] TierSpeeds = { 0.05f, 0.08f, 0.12f, 0.25f, 0.4f };
    private const float SpeedEase = 2.5f;      // per second: how fast the swirl catches up with a new tier
    private const float TintEase = 1.5f;

    private const string SwirlCode = @"
shader_type canvas_item;
uniform vec4 felt_dark : source_color;
uniform vec4 felt_light : source_color;
uniform vec4 felt_glow : source_color;
uniform vec4 tint : source_color = vec4(0.0);
uniform float tint_amount = 0.0;
uniform float fog = 0.0;
uniform float phase = 0.0;
uniform vec2 size = vec2(960.0, 540.0);

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
    vec2 i = floor(p); vec2 f = fract(p); vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
float fbm(vec2 p) { float v = 0.0; float a = 0.5; for (int i = 0; i < 4; i++) { v += a * noise(p); p *= 2.0; a *= 0.5; } return v; }
vec2 rot(vec2 p, float a) { float c = cos(a); float s = sin(a); return vec2(c * p.x - s * p.y, s * p.x + c * p.y); }

void fragment() {
    vec2 uv = (UV - 0.5) * vec2(size.x / size.y, 1.0);
    float r = length(uv);
    vec2 a = rot(uv, phase * 0.6 + r * 1.6) * 2.2;
    vec2 b = rot(uv, -phase * 0.45 - r * 1.2) * 3.1;
    float n = fbm(a + vec2(phase * 0.2, 0.0)) * 0.6 + fbm(b - vec2(0.0, phase * 0.15)) * 0.4;
    vec3 col = mix(felt_dark.rgb, felt_light.rgb, smoothstep(0.38, 0.62, n));
    col = mix(col, felt_glow.rgb, smoothstep(0.6, 0.78, n) * 0.55);
    col = mix(col, tint.rgb, tint_amount);
    col = mix(col, vec3(0.42, 0.44, 0.46), fog * smoothstep(0.3, 0.95, r));
    COLOR = vec4(col, 1.0);
}";

    private const string CrtCode = @"
shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_nearest;
uniform float scanline = 0.16;
uniform float curve = 0.06;
void fragment() {
    vec2 c = SCREEN_UV - 0.5;
    vec2 uv = 0.5 + c * (1.0 + curve * dot(c, c));
    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) {
        COLOR = vec4(0.0, 0.0, 0.0, 1.0);
    } else {
        vec3 col = texture(screen_tex, uv).rgb;
        col *= 1.0 - scanline * step(1.0, mod(FRAGCOORD.y, 2.0));
        col *= 1.0 - 0.45 * dot(c, c);
        COLOR = vec4(col, 1.0);
    }
}";

    private static readonly StringName PhaseParam = "phase", TintParam = "tint", TintAmountParam = "tint_amount",
        FogParam = "fog", SizeParam = "size";

    private ShaderMaterial _swirl = null!;
    private ColorRect _crt = null!;
    private float _phase, _speed = TierSpeeds[0], _tintAmount, _fog;
    private Color _tint = Palette.FeltDark;

    /// <summary>The CRT pass is on (smoke test).</summary>
    public bool CrtOn => _crt.Visible;

    /// <summary>Current swirl speed (smoke test: it follows the combo tier).</summary>
    public float Speed => _speed;

    public override void _Ready()
    {
        var back = new CanvasLayer { Name = "BackLayer", Layer = -1 };
        AddChild(back);
        _swirl = new ShaderMaterial { Shader = new Shader { Code = SwirlCode } };
        _swirl.SetShaderParameter("felt_dark", Palette.FeltDark);
        _swirl.SetShaderParameter("felt_light", Palette.FeltLight);
        _swirl.SetShaderParameter("felt_glow", Palette.FeltGlow);
        var rect = new ColorRect { Name = "Swirl", Material = _swirl, MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        back.AddChild(rect);

        var front = new CanvasLayer { Name = "CrtLayer", Layer = 100 };
        AddChild(front);
        _crt = new ColorRect
        {
            Name = "Crt", Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = new ShaderMaterial { Shader = new Shader { Code = CrtCode } },
        };
        _crt.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        front.AddChild(_crt);
    }

    public void SetCrt(bool on) => _crt.Visible = on;

    /// <summary>
    /// Per frame. <paramref name="tier"/> is the combo tier index (-1 off the board); <paramref name="tint"/> /
    /// <paramref name="tintAmount"/> the board's mood colour; <paramref name="fog"/> 0..1 grey vignette.
    /// Reduce motion keeps the idle speed.
    /// </summary>
    public void Advance(double dtMs, int tier, Color tint, float tintAmount, float fog, bool reduceMotion)
    {
        float dt = (float)(dtMs / 1000);
        int t = Mathf.Clamp(tier, 0, TierSpeeds.Length - 1);
        float target = reduceMotion ? TierSpeeds[0] : TierSpeeds[t];
        _speed += (target - _speed) * Mathf.Min(1, SpeedEase * dt);
        _phase += _speed * dt;
        if (tintAmount > 0) _tint = tint;
        _tintAmount += (tintAmount - _tintAmount) * Mathf.Min(1, TintEase * dt);
        _fog += (fog - _fog) * Mathf.Min(1, TintEase * dt);
        _swirl.SetShaderParameter(PhaseParam, _phase);
        _swirl.SetShaderParameter(TintParam, _tint);
        _swirl.SetShaderParameter(TintAmountParam, _tintAmount);
        _swirl.SetShaderParameter(FogParam, _fog);
        _swirl.SetShaderParameter(SizeParam, GetViewport().GetVisibleRect().Size);
    }
}
