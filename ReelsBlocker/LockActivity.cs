using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace ReelsBlocker;

/// <summary>Sperrbildschirm im HUD-Stil, erscheint, wenn das Tageslimit aufgebraucht ist.</summary>
[Activity(
    Label = "Reels Blocker – gesperrt",
    Theme = "@android:style/Theme.Material.NoActionBar",
    LaunchMode = LaunchMode.SingleTask,
    ExcludeFromRecents = true,
    Exported = false,
    ScreenOrientation = ScreenOrientation.Portrait)]
public class LockActivity : Activity
{
    readonly System.Text.StringBuilder _pin = new();
    HudRingView _ring = null!;
    TextView _dots = null!;
    TextView _message = null!;
    Handler _handler = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Hud.StyleWindow(this);
        _handler = new Handler(Looper.MainLooper!);

        var col = Hud.Column(this, 22);

        col.AddView(Hud.Centered(Hud.Text(this, "SECURITY PROTOCOL", 10, Hud.Red, Hud.Medium, 0.45f)));
        col.AddView(Hud.Centered(Hud.Text(this, "ZEITLIMIT ERREICHT", 20, Color.White, Hud.Light, 0.22f)), Hud.Spaced(this, 6));

        _ring = new HudRingView(this)
        {
            Used = 1f,
            Accent = Hud.Red,
            TopText = $"HEUTE {BlockerState.Format(BlockerState.UsedSeconds)}",
            CenterText = "LOCK",
            SubText = "PIN EINGEBEN",
        };
        var ringLp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Hud.Dp(this, 6),
            LeftMargin = Hud.Dp(this, 60),
            RightMargin = Hud.Dp(this, 60),
        };
        col.AddView(_ring, ringLp);

        _dots = Hud.Centered(Hud.Text(this, "", 26, Hud.Cyan, Hud.Light, 0.3f));
        col.AddView(_dots, Hud.Spaced(this, 6));

        _message = Hud.Centered(Hud.Text(this, " ", 12, Hud.Red, Hud.Medium, 0.2f));
        col.AddView(_message, Hud.Spaced(this, 4));

        // Ziffernblock
        string[][] keys =
        {
            new[] { "1", "2", "3" },
            new[] { "4", "5", "6" },
            new[] { "7", "8", "9" },
            new[] { "⌫", "0", "OK" },
        };
        foreach (var rowKeys in keys)
        {
            var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            foreach (var k in rowKeys)
            {
                var key = k;
                var b = Hud.Button(this, key, () => OnKey(key), key == "OK" ? Hud.Ok : Hud.Cyan, 20);
                b.Typeface = Hud.Light;
                b.Background = Hud.Panel(this, key == "OK" ? Hud.Ok : Hud.Cyan, 18, 30);
                var lp = Hud.Spaced(this, 0, 1);
                lp.Height = Hud.Dp(this, 58);
                lp.LeftMargin = lp.RightMargin = Hud.Dp(this, 6);
                row.AddView(b, lp);
            }
            col.AddView(row, Hud.Spaced(this, 10));
        }

        col.AddView(Hud.Button(this, "Zurück zum Homescreen", GoHome, Hud.Dim), Hud.Spaced(this, 20));
        col.AddView(Hud.Centered(Hud.Text(this, "REELS + VIDEOS GESPERRT · BILDER GEHEN WEITER", 9.5f, Hud.Dim, Hud.Medium, 0.3f)), Hud.Spaced(this, 12));

        var scroll = new ScrollView(this) { FillViewport = true, Background = Hud.Background() };
        scroll.AddView(col);
        SetContentView(scroll);

        UpdateDots();
    }

    void OnKey(string key)
    {
        if (IsInLockout(out _)) { ShowLockout(); return; }

        switch (key)
        {
            case "⌫":
                if (_pin.Length > 0) _pin.Length--;
                break;
            case "OK":
                Submit();
                return;
            default:
                if (_pin.Length < 6) _pin.Append(key);
                if (_pin.Length == 6) { UpdateDots(); Submit(); return; }
                break;
        }
        _message.Text = " ";
        UpdateDots();
    }

    void Submit()
    {
        if (_pin.Length != 6) { _message.Text = "6 ZIFFERN NÖTIG"; return; }

        if (BlockerState.CheckPin(_pin.ToString()))
        {
            BlockerState.UnlockForToday();
            _ring.Accent = Hud.Ok;
            _ring.Used = 0f;
            _ring.CenterText = "OK";
            _ring.SubText = "ZUGRIFF GEWÄHRT";
            _message.SetTextColor(Hud.Ok);
            _message.Text = "FREI BIS MITTERNACHT";
            _handler.PostDelayed(Finish, 1200);
            return;
        }

        BlockerState.RegisterFail();
        _pin.Clear();
        UpdateDots();
        if (IsInLockout(out _)) ShowLockout();
        else _message.Text = $"ZUGRIFF VERWEIGERT ({BlockerState.FailCount})";
    }

    bool IsInLockout(out long secondsLeft)
    {
        long ms = BlockerState.LockoutUntil - Java.Lang.JavaSystem.CurrentTimeMillis();
        secondsLeft = Math.Max(0, (ms + 999) / 1000);
        return ms > 0;
    }

    void ShowLockout()
    {
        if (!IsInLockout(out long s)) { _message.Text = " "; return; }
        _message.SetTextColor(Hud.Red);
        _message.Text = $"ZU VIELE VERSUCHE – WARTE {s}s";
        _handler.PostDelayed(ShowLockout, 1000);
    }

    void UpdateDots()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 6; i++) sb.Append(i < _pin.Length ? "◉ " : "○ ");
        _dots.Text = sb.ToString().TrimEnd();
    }

    void GoHome()
    {
        var home = new Intent(Intent.ActionMain);
        home.AddCategory(Intent.CategoryHome);
        home.AddFlags(ActivityFlags.NewTask);
        StartActivity(home);
        Finish();
    }

    public override void OnBackPressed() => GoHome();
}
