using Android.App;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace ReelsBlocker;

[Activity(
    Label = "Statistik",
    Theme = "@android:style/Theme.Material.NoActionBar",
    Exported = false,
    ScreenOrientation = Android.Content.PM.ScreenOrientation.Portrait)]
public class StatsActivity : Activity
{
    LinearLayout _content = null!;
    Handler _handler = null!;
    bool _visible;
    int _range = 7; // 7 oder 30 Tage
    Button _b7 = null!, _b30 = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Hud.StyleWindow(this);
        _handler = new Handler(Looper.MainLooper!);

        var col = Hud.Column(this, 20);
        col.AddView(Hud.Centered(Hud.Text(this, "USAGE ANALYTICS", 10, Hud.Dim, Hud.Medium, 0.45f)));
        col.AddView(Hud.Centered(Hud.Text(this, "STATISTIK", 26, Color.White, Hud.Light, 0.28f)), Hud.Spaced(this, 6));

        var tabs = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _b7 = Hud.Button(this, "7 Tage", () => { _range = 7; Build(); });
        _b30 = Hud.Button(this, "30 Tage", () => { _range = 30; Build(); });
        foreach (var b in new[] { _b7, _b30 })
        {
            var lp = Hud.Spaced(this, 0, 1);
            lp.LeftMargin = lp.RightMargin = Hud.Dp(this, 4);
            tabs.AddView(b, lp);
        }
        col.AddView(tabs, Hud.Spaced(this, 16));

        _content = new LinearLayout(this) { Orientation = Orientation.Vertical };
        col.AddView(_content);

        col.AddView(Hud.Button(this, "Zurück", Finish, Hud.Dim), Hud.Spaced(this, 24));

        var scroll = new ScrollView(this) { FillViewport = true, Background = Hud.Background() };
        scroll.AddView(col);
        SetContentView(scroll);
    }

    protected override void OnResume()
    {
        base.OnResume();
        _visible = true;
        Build();
        Tick();
    }

    protected override void OnPause()
    {
        _visible = false;
        base.OnPause();
    }

    void Tick()
    {
        if (!_visible) return;
        _handler.PostDelayed(() => { if (_visible) { Build(); Tick(); } }, 5000);
    }

    void Build()
    {
        _content.RemoveAllViews();
        StyleTab(_b7, _range == 7);
        StyleTab(_b30, _range == 30);

        var days = Stats.LastDays(_range);
        var prev = Enumerable.Range(0, _range)
            .Select(i => Stats.Get(DateTime.Today.AddDays(-(2 * _range - 1 - i)))).ToList();
        var today = days[^1].Day;
        var yesterday = Stats.Get(DateTime.Today.AddDays(-1));

        int sum = days.Sum(d => d.Day.Total);
        int prevSum = prev.Sum(d => d.Total);
        int avg = sum / _range;
        int blocks = days.Sum(d => d.Day.Blocks);
        int limitSec = BlockerState.TotalLimitSeconds;

        // ---- Kacheln ----
        AddTiles(
            ("HEUTE", Stats.Fmt(today.Total), today.Total > limitSec ? Hud.Amber : Hud.Cyan),
            ("GESTERN", Stats.Fmt(yesterday.Total), Hud.Cyan));
        AddTiles(
            ($"Ø PRO TAG", Stats.Fmt(avg), Hud.Cyan),
            ($"{_range} TAGE GESAMT", Stats.Fmt(sum), Hud.Cyan));

        string trend;
        Color trendColor;
        if (prevSum == 0) { trend = "–"; trendColor = Hud.Dim; }
        else
        {
            int pct = (int)Math.Round((sum - prevSum) * 100.0 / prevSum);
            trend = pct > 0 ? $"▲ +{pct}%" : pct < 0 ? $"▼ {pct}%" : "= 0%";
            trendColor = pct > 0 ? Hud.Red : Hud.Ok;
        }
        int streak = Stats.Streak();
        AddTiles(
            ("TREND", trend, trendColor),
            ("TAGE UNTER LIMIT", streak == 1 ? "1 Tag" : $"{streak} Tage", streak > 0 ? Hud.Ok : Hud.Dim));

        // ---- Diagramm ----
        _content.AddView(Hud.SectionTitle(this, $"Letzte {_range} Tage"), Hud.Spaced(this, 24));
        var chart = new BarChartView(this, days, BlockerState.LimitMinutes * 60);
        _content.AddView(chart, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Hud.Dp(this, 200))
        {
            TopMargin = Hud.Dp(this, 12),
        });
        _content.AddView(Hud.Centered(Hud.Text(this, "- - -  TAGESLIMIT", 10, Hud.Amber, Hud.Medium, 0.2f)), Hud.Spaced(this, 6));

        // ---- nach App ----
        _content.AddView(Hud.SectionTitle(this, $"Nach App ({_range} Tage)"), Hud.Spaced(this, 24));
        int ig = days.Sum(d => d.Day.Ig), tt = days.Sum(d => d.Day.Tt), yt = days.Sum(d => d.Day.Yt);
        int max = Math.Max(1, Math.Max(ig, Math.Max(tt, yt)));
        AddAppRow("INSTAGRAM", ig, max, Color.ParseColor("#E1306C"));
        AddAppRow("TIKTOK", tt, max, Hud.Cyan);
        AddAppRow("YOUTUBE SHORTS", yt, max, Color.ParseColor("#FF4040"));

        // ---- Sperren ----
        _content.AddView(Hud.SectionTitle(this, "Sperren"), Hud.Spaced(this, 24));
        _content.AddView(Hud.Centered(Hud.Text(this,
            $"{blocks}× gesperrt in {_range} Tagen  ·  heute {today.Blocks}×", 13, Hud.Cyan, Hud.Medium, 0.08f)),
            Hud.Spaced(this, 10));

        if (sum == 0)
            _content.AddView(Hud.Centered(Hud.Text(this,
                "Noch keine Daten. Die Statistik füllt sich, sobald du Reels, TikTok oder Shorts schaust.",
                12, Hud.Dim, Hud.Medium, 0.03f)), Hud.Spaced(this, 16));
    }

    void StyleTab(Button b, bool active)
    {
        b.Background = Hud.Panel(this, active ? Hud.Cyan : Hud.Dim, active ? 70 : 10);
        b.SetTextColor(active ? Color.White : Hud.Dim);
    }

    void AddTiles(params (string Title, string Value, Color Color)[] tiles)
    {
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        foreach (var t in tiles)
        {
            var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
            box.SetGravity(GravityFlags.CenterHorizontal);
            int p = Hud.Dp(this, 12);
            box.SetPadding(p, p, p, p);
            box.Background = Hud.Panel(this, Hud.Cyan, 14, 12);
            box.AddView(Hud.Centered(Hud.Text(this, t.Title, 9.5f, Hud.Dim, Hud.Medium, 0.2f)));
            var v = Hud.Centered(Hud.Text(this, t.Value, 20, t.Color, Hud.Light, 0.02f));
            box.AddView(v, Hud.Spaced(this, 4));
            var lp = Hud.Spaced(this, 0, 1);
            lp.LeftMargin = lp.RightMargin = Hud.Dp(this, 4);
            row.AddView(box, lp);
        }
        _content.AddView(row, Hud.Spaced(this, 10));
    }

    void AddAppRow(string name, int seconds, int max, Color color)
    {
        var head = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        head.AddView(Hud.Text(this, name, 11, Hud.Dim, Hud.Medium, 0.2f), Hud.Spaced(this, 0, 1));
        head.AddView(Hud.Text(this, Stats.Fmt(seconds), 12, Color.White, Hud.Medium, 0.05f));
        _content.AddView(head, Hud.Spaced(this, 12));

        var track = new FrameLayout(this) { Background = Hud.Panel(this, Hud.Dim, 25, 4) };
        var bar = new View(this);
        var fill = new Android.Graphics.Drawables.GradientDrawable();
        fill.SetColor(color);
        fill.SetCornerRadius(Hud.Dp(this, 4));
        bar.Background = fill;
        track.AddView(bar, new FrameLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent));
        _content.AddView(track, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Hud.Dp(this, 8))
        {
            TopMargin = Hud.Dp(this, 5),
        });
        float frac = seconds / (float)max;
        track.Post(() =>
        {
            var lp = bar.LayoutParameters!;
            lp.Width = seconds == 0 ? 0 : Math.Max(Hud.Dp(this, 4), (int)(track.Width * frac));
            bar.LayoutParameters = lp;
        });
    }
}

/// <summary>Balkendiagramm: Minuten pro Tag, heute hervorgehoben, gestrichelte Limit-Linie.</summary>
public class BarChartView : View
{
    readonly List<(DateTime Date, Stats.Day Day)> _days;
    readonly int _limitSec;
    readonly Paint _p = new(PaintFlags.AntiAlias);
    readonly Paint _t = new(PaintFlags.AntiAlias) { TextAlign = Paint.Align.Center };
    readonly RectF _r = new();
    static readonly string[] WeekDays = { "So", "Mo", "Di", "Mi", "Do", "Fr", "Sa" };

    public BarChartView(Context c, List<(DateTime, Stats.Day)> days, int limitSec) : base(c)
    {
        _days = days;
        _limitSec = limitSec;
    }

    float Dp(float v) => v * Resources!.DisplayMetrics!.Density;

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        int n = _days.Count;
        float w = Width, h = Height;
        float labelH = Dp(n <= 7 ? 34 : 18);
        float top = Dp(16), bottom = h - labelH;
        float chartH = bottom - top;

        int maxSec = Math.Max(_limitSec, _days.Max(d => d.Day.Total));
        maxSec = Math.Max(maxSec, 60);

        // Grundlinie
        _p.SetStyle(Paint.Style.Stroke);
        _p.StrokeWidth = Dp(1);
        _p.Color = Hud.WithAlpha(Hud.Cyan, 60);
        canvas.DrawLine(0, bottom, w, bottom, _p);

        float slot = w / n;
        float barW = Math.Min(slot * 0.62f, Dp(34));
        _p.SetStyle(Paint.Style.Fill);

        for (int i = 0; i < n; i++)
        {
            var (date, day) = _days[i];
            bool isToday = i == n - 1;
            float cx = slot * i + slot / 2;
            float bh = chartH * day.Total / maxSec;
            if (day.Total > 0) bh = Math.Max(bh, Dp(3));

            int limit = day.LimitMin > 0 ? day.LimitMin * 60 : _limitSec;
            Color c = day.Total > limit ? Hud.Amber : isToday ? Hud.Cyan : Hud.Blue;

            // Glow + Balken
            _r.Set(cx - barW / 2 - Dp(2), bottom - bh - Dp(2), cx + barW / 2 + Dp(2), bottom);
            _p.Color = Hud.WithAlpha(c, 45);
            canvas.DrawRoundRect(_r, Dp(5), Dp(5), _p);
            _r.Set(cx - barW / 2, bottom - bh, cx + barW / 2, bottom);
            _p.Color = Hud.WithAlpha(c, isToday ? 255 : 200);
            canvas.DrawRoundRect(_r, Dp(4), Dp(4), _p);

            // Wert über dem Balken (nur bei 7 Tagen, sonst zu eng)
            if (n <= 7 && day.Total > 0)
            {
                _t.Color = Color.White;
                _t.TextSize = Dp(10);
                canvas.DrawText($"{(day.Total + 30) / 60}m", cx, bottom - bh - Dp(5), _t);
            }

            // Beschriftung
            if (n <= 7)
            {
                _t.Color = isToday ? Hud.Cyan : Hud.Dim;
                _t.TextSize = Dp(11);
                canvas.DrawText(isToday ? "Heute" : WeekDays[(int)date.DayOfWeek], cx, bottom + Dp(16), _t);
                _t.TextSize = Dp(9);
                canvas.DrawText(date.ToString("dd.MM"), cx, bottom + Dp(29), _t);
            }
            else if (i % 5 == 4 || isToday)
            {
                _t.Color = isToday ? Hud.Cyan : Hud.Dim;
                _t.TextSize = Dp(9);
                canvas.DrawText(date.ToString("dd.MM"), cx, bottom + Dp(13), _t);
            }
        }

        // Limit-Linie gestrichelt
        float ly = bottom - chartH * _limitSec / maxSec;
        _p.SetStyle(Paint.Style.Stroke);
        _p.StrokeWidth = Dp(1.5f);
        _p.Color = Hud.WithAlpha(Hud.Amber, 200);
        _p.SetPathEffect(new DashPathEffect(new[] { Dp(6), Dp(5) }, 0));
        canvas.DrawLine(0, ly, w, ly, _p);
        _p.SetPathEffect(null);
    }
}
