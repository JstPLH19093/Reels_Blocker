using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace ReelsBlocker;

/// <summary>Sperrbildschirm, der erscheint, wenn das Tageslimit aufgebraucht ist.</summary>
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
    TextView _dots = null!;
    TextView _message = null!;
    Handler _handler = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Terminal.StyleWindow(this);
        _handler = new Handler(Looper.MainLooper!);

        var col = Terminal.Column(this, 24);
        col.SetGravity(GravityFlags.CenterHorizontal);

        col.AddView(Terminal.Text(this,
            "> ZEITLIMIT ERREICHT\n" +
            $"> heute: {BlockerState.Format(BlockerState.UsedSeconds)} geschaut\n" +
            "> reels gesperrt bis mitternacht.", 15, Terminal.Amber, true), Terminal.Spaced(this, 24));

        col.AddView(Terminal.Text(this, "> PIN eingeben zum Freischalten:", 14, Terminal.Dim), Terminal.Spaced(this, 28));

        _dots = Terminal.Text(this, "", 30, bold: true);
        _dots.Gravity = GravityFlags.Center;
        col.AddView(_dots, Terminal.Spaced(this, 14));

        _message = Terminal.Text(this, " ", 14, Terminal.Red, true);
        _message.Gravity = GravityFlags.Center;
        col.AddView(_message, Terminal.Spaced(this, 6));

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
                var b = Terminal.Button(this, key, () => OnKey(key));
                b.Text = key;
                b.TextSize = 22;
                var lp = Terminal.Spaced(this, 0, 1);
                lp.Height = Terminal.Dp(this, 64);
                lp.LeftMargin = lp.RightMargin = Terminal.Dp(this, 5);
                row.AddView(b, lp);
            }
            col.AddView(row, Terminal.Spaced(this, 10));
        }

        col.AddView(Terminal.Button(this, "ZURÜCK ZUM HOMESCREEN", GoHome, Terminal.Dim), Terminal.Spaced(this, 26));

        var scroll = new ScrollView(this) { FillViewport = true };
        scroll.SetBackgroundColor(Terminal.Bg);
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
        if (_pin.Length != 6) { _message.Text = "6 ziffern nötig"; return; }

        if (BlockerState.CheckPin(_pin.ToString()))
        {
            BlockerState.UnlockForToday();
            _message.SetTextColor(Terminal.Green);
            _message.Text = "ZUGRIFF GEWÄHRT";
            _handler.PostDelayed(Finish, 700);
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
        _message.SetTextColor(Terminal.Red);
        _message.Text = $"zu viele versuche – warte {s}s";
        _handler.PostDelayed(ShowLockout, 1000);
    }

    void UpdateDots()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 6; i++) sb.Append(i < _pin.Length ? "● " : "_ ");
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
