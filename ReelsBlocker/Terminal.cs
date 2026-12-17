using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;

namespace ReelsBlocker;

/// <summary>Bausteine für den Terminal-Look (schwarz, grün, Monospace).</summary>
public static class Terminal
{
    public static readonly Color Bg = Color.ParseColor("#050A05");
    public static readonly Color Green = Color.ParseColor("#33FF66");
    public static readonly Color Dim = Color.ParseColor("#1F8F3F");
    public static readonly Color Red = Color.ParseColor("#FF4455");
    public static readonly Color Amber = Color.ParseColor("#FFB000");

    public static int Dp(Context c, float dp) =>
        (int)(dp * c.Resources!.DisplayMetrics!.Density + 0.5f);

    public static TextView Text(Context c, string text, float size = 15, Color? color = null, bool bold = false)
    {
        var tv = new TextView(c)
        {
            Text = text,
            TextSize = size,
        };
        tv.SetTextColor(color ?? Green);
        tv.SetTypeface(Typeface.Monospace, bold ? TypefaceStyle.Bold : TypefaceStyle.Normal);
        tv.SetLineSpacing(0, 1.15f);
        return tv;
    }

    public static Button Button(Context c, string label, Action onClick, Color? color = null)
    {
        var col = color ?? Green;
        var b = new Button(c)
        {
            Text = $"[ {label} ]",
            TextSize = 15,
            Background = Border(c, col),
        };
        b.SetAllCaps(false);
        b.SetTextColor(col);
        b.SetTypeface(Typeface.Monospace, TypefaceStyle.Bold);
        b.StateListAnimator = null;
        b.Click += (_, _) => onClick();
        return b;
    }

    public static GradientDrawable Border(Context c, Color col)
    {
        var d = new GradientDrawable();
        d.SetColor(Color.Transparent);
        d.SetStroke(Dp(c, 1.5f), col);
        d.SetCornerRadius(Dp(c, 2));
        return d;
    }

    public static LinearLayout Column(Context c, int padDp = 20)
    {
        var col = new LinearLayout(c) { Orientation = Orientation.Vertical };
        int p = Dp(c, padDp);
        col.SetPadding(p, p, p, p);
        col.SetBackgroundColor(Bg);
        return col;
    }

    public static LinearLayout.LayoutParams Spaced(Context c, int topDp = 10, float weight = 0) =>
        new(weight > 0 ? 0 : ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, weight)
        {
            TopMargin = Dp(c, topDp),
        };

    public static void StyleWindow(Android.App.Activity a)
    {
        a.Window!.SetStatusBarColor(Bg);
        a.Window!.SetNavigationBarColor(Bg);
    }

    /// <summary>Fortschrittsbalken im Terminal-Stil, z. B. [██████░░░░]</summary>
    public static string Bar(double fraction, int width = 20)
    {
        fraction = Math.Clamp(fraction, 0, 1);
        int filled = (int)Math.Round(fraction * width);
        return "[" + new string('█', filled) + new string('░', width - filled) + "]";
    }
}
