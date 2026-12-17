using Android.App;
using Android.Content;
using Android.OS;
using Android.Text;
using Android.Views;
using Android.Widget;

namespace ReelsBlocker;

[Activity(
    Label = "Reels Blocker",
    MainLauncher = true,
    Theme = "@android:style/Theme.Material.NoActionBar",
    ScreenOrientation = Android.Content.PM.ScreenOrientation.Portrait)]
public class MainActivity : Activity
{
    TextView _status = null!;
    TextView _limit = null!;
    TextView _cursor = null!;
    Handler _handler = null!;
    bool _visible;
    bool _cursorOn;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Terminal.StyleWindow(this);
        _handler = new Handler(Looper.MainLooper!);

        var col = Terminal.Column(this);

        col.AddView(Terminal.Text(this,
            "╔══════════════════════╗\n" +
            "║   REELS_BLOCKER v1.0  ║\n" +
            "╚══════════════════════╝", 14, bold: true));

        col.AddView(Terminal.Text(this, "> system bereit.", 14, Terminal.Dim), Terminal.Spaced(this, 12));

        _status = Terminal.Text(this, "", 15);
        col.AddView(_status, Terminal.Spaced(this, 8));

        _cursor = Terminal.Text(this, "> _", 15);
        col.AddView(_cursor, Terminal.Spaced(this, 4));

        // ---- Zeitlimit ----
        col.AddView(Terminal.Text(this, "> TAGESLIMIT", 14, Terminal.Dim, true), Terminal.Spaced(this, 22));
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        row.AddView(Terminal.Button(this, "−5", () => ChangeLimit(-5)), Terminal.Spaced(this, 0, 1));
        row.AddView(Terminal.Button(this, "−1", () => ChangeLimit(-1)), Terminal.Spaced(this, 0, 1));
        _limit = Terminal.Text(this, "", 18, bold: true);
        _limit.Gravity = GravityFlags.Center;
        row.AddView(_limit, Terminal.Spaced(this, 0, 1.4f));
        row.AddView(Terminal.Button(this, "+1", () => ChangeLimit(+1)), Terminal.Spaced(this, 0, 1));
        row.AddView(Terminal.Button(this, "+5", () => ChangeLimit(+5)), Terminal.Spaced(this, 0, 1));
        col.AddView(row, Terminal.Spaced(this, 6));
        col.AddView(Terminal.Text(this, "  verkürzen: frei · verlängern: PIN nötig", 12, Terminal.Dim));

        // ---- Aktionen ----
        col.AddView(Terminal.Text(this, "> AKTIONEN", 14, Terminal.Dim, true), Terminal.Spaced(this, 22));
        col.AddView(Terminal.Button(this, "DIENST AKTIVIEREN", OpenAccessibilitySettings), Terminal.Spaced(this, 6));
        col.AddView(Terminal.Button(this, "PIN ÄNDERN", ChangePin), Terminal.Spaced(this, 8));
        col.AddView(Terminal.Button(this, "SCAN-LOG", ShowScanLog, Terminal.Dim), Terminal.Spaced(this, 8));

        col.AddView(Terminal.Text(this,
            "\n> überwacht: instagram reels · tiktok · youtube shorts\n" +
            "> limit erreicht -> app wird geschlossen\n" +
            "> richtige PIN -> frei bis mitternacht", 12, Terminal.Dim), Terminal.Spaced(this, 18));

        var scroll = new ScrollView(this) { FillViewport = true };
        scroll.SetBackgroundColor(Terminal.Bg);
        scroll.AddView(col);
        SetContentView(scroll);

        if (!BlockerState.HasPin) SetupFirstPin();
    }

    protected override void OnResume()
    {
        base.OnResume();
        _visible = true;
        Refresh();
    }

    protected override void OnPause()
    {
        _visible = false;
        base.OnPause();
    }

    void Refresh()
    {
        if (!_visible) return;

        bool enabled = ReelsAccessibilityService.IsEnabled(this);
        int used = BlockerState.UsedSeconds;
        int limit = BlockerState.LimitMinutes * 60;

        string state = BlockerState.UnlockedToday ? "FREIGESCHALTET (heute)"
                     : BlockerState.IsLocked ? "GESPERRT"
                     : "AKTIV";

        _status.Text =
            $"> dienst:   {(enabled ? "AN" : "AUS  <- bitte aktivieren")}\n" +
            $"> status:   {state}\n" +
            $"> heute:    {BlockerState.Format(used)} / {BlockerState.Format(limit)}\n" +
            $"> rest:     {BlockerState.Format(BlockerState.RemainingSeconds)}\n" +
            $"  {Terminal.Bar(limit == 0 ? 1 : (double)used / limit)}";
        _status.SetTextColor(!enabled ? Terminal.Red
                           : BlockerState.IsLocked ? Terminal.Amber
                           : Terminal.Green);

        _limit.Text = $"{BlockerState.LimitMinutes} min";

        _cursorOn = !_cursorOn;
        _cursor.Text = _cursorOn ? "> _" : ">  ";

        _handler.PostDelayed(Refresh, 1000);
    }

    // ---------------- Zeitlimit ----------------
    void ChangeLimit(int delta)
    {
        int newValue = Math.Clamp(BlockerState.LimitMinutes + delta, BlockerState.MinLimit, BlockerState.MaxLimit);
        if (newValue == BlockerState.LimitMinutes) return;

        if (delta < 0 || !BlockerState.HasPin)
        {
            BlockerState.LimitMinutes = newValue;
            _limit.Text = $"{newValue} min";
            return;
        }

        AskPin("> PIN für längeres Limit", pin =>
        {
            if (BlockerState.CheckPin(pin))
            {
                BlockerState.LimitMinutes = newValue;
                _limit.Text = $"{newValue} min";
            }
            else Toast("ZUGRIFF VERWEIGERT");
        });
    }

    // ---------------- PIN ----------------
    void SetupFirstPin()
    {
        AskPin("> neue 6-stellige PIN festlegen", first =>
        {
            if (!BlockerState.IsValidPinFormat(first)) { Toast("PIN muss 6 Ziffern haben"); SetupFirstPin(); return; }
            AskPin("> PIN wiederholen", second =>
            {
                if (first != second) { Toast("PINs stimmen nicht überein"); SetupFirstPin(); return; }
                BlockerState.SetPin(first);
                Toast("PIN gespeichert");
            }, cancelable: false);
        }, cancelable: false);
    }

    void ChangePin()
    {
        if (!BlockerState.HasPin) { SetupFirstPin(); return; }
        AskPin("> aktuelle PIN", old =>
        {
            if (!BlockerState.CheckPin(old)) { Toast("ZUGRIFF VERWEIGERT"); return; }
            AskPin("> neue 6-stellige PIN", first =>
            {
                if (!BlockerState.IsValidPinFormat(first)) { Toast("PIN muss 6 Ziffern haben"); return; }
                AskPin("> PIN wiederholen", second =>
                {
                    if (first != second) { Toast("PINs stimmen nicht überein"); return; }
                    BlockerState.SetPin(first);
                    Toast("PIN geändert");
                });
            });
        });
    }

    void AskPin(string title, Action<string> onOk, bool cancelable = true)
    {
        var input = new EditText(this)
        {
            InputType = InputTypes.ClassNumber | InputTypes.NumberVariationPassword,
            Gravity = GravityFlags.Center,
            TextSize = 26,
        };
        input.SetFilters(new IInputFilter[] { new InputFilterLengthFilter(6) });
        input.SetTextColor(Terminal.Green);
        input.SetTypeface(Android.Graphics.Typeface.Monospace, Android.Graphics.TypefaceStyle.Bold);
        input.LetterSpacing = 0.4f;

        var box = Terminal.Column(this, 16);
        box.AddView(input);

        var dialog = new AlertDialog.Builder(this, Android.Resource.Style.ThemeDeviceDefaultDialogAlert)
            .SetTitle(title)!
            .SetView(box)!
            .SetCancelable(cancelable)!
            .SetPositiveButton("OK", (_, _) => onOk(input.Text ?? ""))!;
        if (cancelable) dialog.SetNegativeButton("Abbrechen", (_, _) => { });
        dialog.Show();
    }

    // ---------------- Sonstiges ----------------
    void OpenAccessibilitySettings()
    {
        new AlertDialog.Builder(this, Android.Resource.Style.ThemeDeviceDefaultDialogAlert)
            .SetTitle("> Dienst aktivieren")!
            .SetMessage(
                "1. Gleich öffnen sich die Bedienungshilfen.\n" +
                "2. „Installierte Apps“ → „Reels Blocker“ → einschalten.\n\n" +
                "Ist der Schalter grau („Eingeschränkte Einstellung“)?\n" +
                "→ Einstellungen → Apps → Reels Blocker → ⋮ oben rechts → „Eingeschränkte Einstellungen zulassen“. Danach nochmal versuchen.")!
            .SetPositiveButton("Öffnen", (_, _) =>
                StartActivity(new Intent(Android.Provider.Settings.ActionAccessibilitySettings)))!
            .SetNegativeButton("Abbrechen", (_, _) => { })!
            .Show();
    }

    void ShowScanLog()
    {
        var log = BlockerState.ScanLog;
        if (string.IsNullOrWhiteSpace(log))
            log = "noch leer.\nÖffne Instagram oder YouTube, warte 10 Sekunden und schau dann nochmal.";

        var tv = Terminal.Text(this, log, 12);
        tv.SetTextIsSelectable(true);
        var box = Terminal.Column(this, 16);
        box.AddView(tv);
        var scroll = new ScrollView(this);
        scroll.AddView(box);

        new AlertDialog.Builder(this, Android.Resource.Style.ThemeDeviceDefaultDialogAlert)
            .SetTitle("> SCAN-LOG")!
            .SetView(scroll)!
            .SetPositiveButton("OK", (_, _) => { })!
            .Show();
    }

    void Toast(string msg) => Android.Widget.Toast.MakeText(this, msg, ToastLength.Short)!.Show();
}
