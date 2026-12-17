using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;

namespace ReelsBlocker;

/// <summary>Bausteine für den HUD-Look (Navy, leuchtendes Cyan, dünne Schrift).</summary>
public static class Hud
{
    public static readonly Color BgTop = Color.ParseColor("#0A1A33");
    public static readonly Color BgBottom = Color.ParseColor("#02060F");
    public static readonly Color Cyan = Color.ParseColor("#38D6FF");
    public static readonly Color Blue = Color.ParseColor("#1E7BFF");
    public static readonly Color Dim = Color.ParseColor("#4F7FA8");
    public static readonly Color Red = Color.ParseColor("#FF3B5C");
    public static readonly Color Amber = Color.ParseColor("#FFB020");
    public static readonly Color Ok = Color.ParseColor("#38FFB0");

    public static Typeface Light => Typeface.Create("sans-serif-light", TypefaceStyle.Normal)!;
    public static Typeface Medium => Typeface.Create("sans-serif-medium", TypefaceStyle.Normal)!;
    public static Typeface Condensed => Typeface.Create("sans-serif-condensed", TypefaceStyle.Bold)!;

    public static int Dp(Context c, float dp) =>
        (int)(dp * c.Resources!.DisplayMetrics!.Density + 0.5f);

    public static Color WithAlpha(Color c, int a) => Color.Argb(a, c.R, c.G, c.B);

    public static TextView Text(Context c, string text, float size = 14, Color? color = null,
                                Typeface? font = null, float spacing = 0.08f)
    {
        var tv = new TextView(c) { Text = text, TextSize = size, LetterSpacing = spacing };
        tv.SetTextColor(color ?? Cyan);
        tv.Typeface = font ?? Medium;
        return tv;
    }

    public static TextView Centered(TextView tv)
    {
        tv.Gravity = GravityFlags.Center;
        return tv;
    }

    public static GradientDrawable Panel(Context c, Color accent, int fillAlpha = 22, float radiusDp = 12)
    {
        var d = new GradientDrawable();
        d.SetColor(WithAlpha(accent, fillAlpha));
        d.SetStroke(Dp(c, 1.2f), WithAlpha(accent, 170));
        d.SetCornerRadius(Dp(c, radiusDp));
        return d;
    }

    public static Button Button(Context c, string label, Action onClick, Color? color = null, float size = 14)
    {
        var col = color ?? Cyan;
        var b = new Button(c)
        {
            Text = label.ToUpperInvariant(),
            TextSize = size,
            LetterSpacing = 0.15f,
            Background = Panel(c, col),
            StateListAnimator = null,
        };
        b.SetAllCaps(false);
        b.SetTextColor(col);
        b.Typeface = Medium;
        b.SetMinHeight(Dp(c, 50));
        b.Click += (_, _) => onClick();
        return b;
    }

    public static LinearLayout Column(Context c, int padDp = 20)
    {
        var col = new LinearLayout(c) { Orientation = Orientation.Vertical };
        int p = Dp(c, padDp);
        col.SetPadding(p, p, p, p);
        return col;
    }

    public static LinearLayout.LayoutParams Spaced(Context c, int topDp = 10, float weight = 0) =>
        new(weight > 0 ? 0 : ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, weight)
        {
            TopMargin = Dp(c, topDp),
        };

    /// <summary>Dunkler Navy-Verlauf als Hintergrund.</summary>
    public static GradientDrawable Background() =>
        new(GradientDrawable.Orientation.TopBottom!, new int[] { BgTop.ToArgb(), BgBottom.ToArgb() });

    public static void StyleWindow(Android.App.Activity a)
    {
        a.Window!.SetStatusBarColor(BgTop);
        a.Window!.SetNavigationBarColor(BgBottom);
    }

    /// <summary>Kleine Linie mit Text in der Mitte, z. B. ── STEUERUNG ──</summary>
    public static LinearLayout SectionTitle(Context c, string title)
    {
        var row = new LinearLayout(c) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        View Line()
        {
            var v = new View(c);
            v.SetBackgroundColor(WithAlpha(Cyan, 70));
            return v;
        }
        row.AddView(Line(), new LinearLayout.LayoutParams(0, Dp(c, 1), 1));
        var t = Text(c, "  " + title.ToUpperInvariant() + "  ", 11, Dim, Medium, 0.3f);
        row.AddView(t);
        row.AddView(Line(), new LinearLayout.LayoutParams(0, Dp(c, 1), 1));
        return row;
    }

    /// <summary>Statusmodul: Titel, Wert und leuchtender Punkt.</summary>
    public sealed class Module
    {
        public LinearLayout View { get; }
        readonly TextView _value;
        readonly TextView _dot;

        public Module(Context c, string title)
        {
            View = new LinearLayout(c) { Orientation = Orientation.Vertical };
            View.SetGravity(GravityFlags.CenterHorizontal);
            int p = Dp(c, 6);
            View.SetPadding(p, Dp(c, 10), p, Dp(c, 10));
            View.Background = Panel(c, Cyan, 14, 10);

            View.AddView(Centered(Text(c, title, 9.5f, Dim, Medium, 0.2f)));
            _value = Centered(Text(c, "–", 13, Cyan, Condensed, 0.05f));
            View.AddView(_value, Spaced(c, 4));
            _dot = Centered(Text(c, "●", 10, Cyan));
            View.AddView(_dot, Spaced(c, 2));
        }

        public void Set(string value, Color color)
        {
            _value.Text = value;
            _value.SetTextColor(color);
            _dot.SetTextColor(color);
        }
    }
}
