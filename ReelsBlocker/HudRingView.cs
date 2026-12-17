using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;

namespace ReelsBlocker;

/// <summary>
/// Animierter HUD-Ring: drehende Segmente, Tick-Ring (zeigt verbrauchte Zeit),
/// leuchtender Fortschrittsbogen (Restzeit) und Text in der Mitte.
/// </summary>
public class HudRingView : View
{
    public string CenterText { get; set; } = "--:--";
    public string SubText { get; set; } = "VERBLEIBEND";
    public string TopText { get; set; } = "";
    /// <summary>Anteil der verbrauchten Zeit, 0..1</summary>
    public float Used { get; set; }
    public Color Accent { get; set; } = Hud.Cyan;

    readonly Paint _stroke = new(PaintFlags.AntiAlias) { };
    readonly Paint _fill = new(PaintFlags.AntiAlias) { };
    readonly Paint _text = new(PaintFlags.AntiAlias) { TextAlign = Paint.Align.Center };
    readonly RectF _oval = new();
    readonly long _start = SystemClock.UptimeMillis();
    float _shownRemain = -1;

    public HudRingView(Context c) : base(c)
    {
        _stroke.SetStyle(Paint.Style.Stroke);
        _stroke.StrokeCap = Paint.Cap.Round;
        _fill.SetStyle(Paint.Style.Fill);
    }

    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        int w = MeasureSpec.GetSize(widthMeasureSpec);
        SetMeasuredDimension(w, w);
    }

    float Dp(float v) => v * Resources!.DisplayMetrics!.Density;

    void Arc(float cx, float cy, float r, float start, float sweep, float width, Color c, int alpha)
    {
        _oval.Set(cx - r, cy - r, cx + r, cy + r);
        _stroke.StrokeWidth = width;
        _stroke.Color = Hud.WithAlpha(c, alpha);
        canvasRef!.DrawArc(_oval, start, sweep, false, _stroke);
    }

    void Ring(float cx, float cy, float r, float width, Color c, int alpha)
    {
        _stroke.StrokeWidth = width;
        _stroke.Color = Hud.WithAlpha(c, alpha);
        canvasRef!.DrawCircle(cx, cy, r, _stroke);
    }

    Canvas? canvasRef;

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        canvasRef = canvas;

        float w = Width, h = Height;
        float cx = w / 2f, cy = h / 2f;
        float R = Math.Min(w, h) / 2f * 0.96f;
        float t = (SystemClock.UptimeMillis() - _start) / 1000f;
        var a = Accent;

        // weicher Schein im Hintergrund
        _fill.SetShader(new RadialGradient(cx, cy, R,
            new int[] { Hud.WithAlpha(a, 70).ToArgb(), Hud.WithAlpha(a, 18).ToArgb(), Color.Transparent.ToArgb() },
            new float[] { 0f, 0.55f, 1f }, Shader.TileMode.Clamp!));
        canvas.DrawCircle(cx, cy, R, _fill);
        _fill.SetShader(null);

        // äußerer dünner Ring + drehende Segmente
        Ring(cx, cy, R * 0.98f, Dp(1), a, 90);
        float rot = t * 18f;
        for (int i = 0; i < 3; i++)
        {
            Arc(cx, cy, R * 0.93f, rot + i * 120, 48, Dp(7), a, 40);
            Arc(cx, cy, R * 0.93f, rot + i * 120, 48, Dp(3), a, 230);
        }
        Arc(cx, cy, R * 0.98f, -rot * 0.6f + 200, 70, Dp(2.5f), Hud.Blue, 220);

        // Tick-Ring: verbrauchte Zeit leuchtet
        int ticks = 72;
        float rIn = R * 0.76f, rOut = R * 0.83f;
        _stroke.StrokeCap = Paint.Cap.Butt;
        int lit = (int)Math.Round(Math.Clamp(Used, 0, 1) * ticks);
        for (int i = 0; i < ticks; i++)
        {
            double ang = (i / (double)ticks) * Math.PI * 2 - Math.PI / 2;
            float cos = (float)Math.Cos(ang), sin = (float)Math.Sin(ang);
            _stroke.StrokeWidth = Dp(i % 6 == 0 ? 2.4f : 1.6f);
            _stroke.Color = i < lit ? Hud.WithAlpha(a, 240) : Hud.WithAlpha(Hud.Dim, 90);
            float inner = i % 6 == 0 ? rIn - Dp(3) : rIn;
            canvas.DrawLine(cx + cos * inner, cy + sin * inner, cx + cos * rOut, cy + sin * rOut, _stroke);
        }
        _stroke.StrokeCap = Paint.Cap.Round;

        // Fortschrittsbogen = Restzeit (sanft animiert)
        float targetRemain = 1f - Math.Clamp(Used, 0, 1);
        _shownRemain = _shownRemain < 0 ? targetRemain : _shownRemain + (targetRemain - _shownRemain) * 0.12f;
        float sweep = 360f * _shownRemain;
        float rp = R * 0.68f;
        Ring(cx, cy, rp, Dp(5), a, 35);
        if (sweep > 0.5f)
        {
            Arc(cx, cy, rp, -90, sweep, Dp(14), a, 35);  // Glow
            Arc(cx, cy, rp, -90, sweep, Dp(9), a, 70);
            Arc(cx, cy, rp, -90, sweep, Dp(5), a, 255);
        }

        // innere Ringe mit pulsierendem Glanz
        float pulse = 0.5f + 0.5f * (float)Math.Sin(t * 2.2);
        Ring(cx, cy, R * 0.57f, Dp(1.2f), a, (int)(120 + 100 * pulse));
        Ring(cx, cy, R * 0.53f, Dp(0.8f), a, 70);
        for (int i = 0; i < 4; i++)
            Arc(cx, cy, R * 0.53f, -rot * 1.5f + i * 90, 25, Dp(2), a, 200);

        // Texte
        _text.Color = Hud.WithAlpha(a, 150);
        _text.TextSize = R * 0.065f;
        _text.LetterSpacing = 0.35f;
        _text.SetTypeface(Hud.Medium);
        if (TopText.Length > 0) canvas.DrawText(TopText, cx, cy - R * 0.25f, _text);

        _text.Color = Color.White;
        _text.TextSize = R * 0.27f;
        _text.LetterSpacing = 0.02f;
        _text.SetTypeface(Hud.Light);
        _text.SetShadowLayer(Dp(10), 0, 0, Hud.WithAlpha(a, 230));
        canvas.DrawText(CenterText, cx, cy + R * 0.09f, _text);
        _text.ClearShadowLayer();

        _text.Color = a;
        _text.TextSize = R * 0.07f;
        _text.LetterSpacing = 0.3f;
        _text.SetTypeface(Hud.Medium);
        canvas.DrawText(SubText, cx, cy + R * 0.27f, _text);

        canvasRef = null;
        PostInvalidateOnAnimation();
    }
}
