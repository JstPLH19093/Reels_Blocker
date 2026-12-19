using Android.App;
using Android.Content;
using Android.OS;
using Android.Text;
using Android.Views;
using Android.Graphics;
using Android.Widget;

namespace ReelsBlocker;

[Activity(
    Label = "Reels Blocker",
    MainLauncher = true,
    Theme = "@android:style/Theme.Material.NoActionBar",
    ScreenOrientation = Android.Content.PM.ScreenOrientation.Portrait)]
public class MainActivity : Activity
{
    HudRingView _ring = null!;
    Button _unlock = null!, _relock = null!;
    Button _modePhotos = null!, _modeClose = null!, _bonusRemove = null!;
    TextView _bonus = null!;
    TextView _today = null!;
    TextView _limit = null!;
    TextView _system = null!;
    Hud.Module _mDienst = null!, _mLimit = null!, _mPin = null!, _mStatus = null!;
    Handler _handler = null!;
    bool _visible;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Hud.StyleWindow(this);
        _handler = new Handler(Looper.MainLooper!);

        var col = Hud.Column(this, 20);

        col.AddView(Hud.Centered(Hud.Text(this, "INITIALIZING SYSTEM", 10, Hud.Dim, Hud.Medium, 0.45f)));
        col.AddView(Hud.Centered(Hud.Text(this, "REELS BLOCKER", 26, Color.White, Hud.Light, 0.28f)), Hud.Spaced(this, 6));
        _system = Hud.Centered(Hud.Text(this, "", 10, Hud.Cyan, Hud.Medium, 0.4f));
        col.AddView(_system, Hud.Spaced(this, 4));

        _ring = new HudRingView(this) { TopText = "HEUTE FREI" };
        var ringLp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = Hud.Dp(this, 8),
            LeftMargin = Hud.Dp(this, 18),
            RightMargin = Hud.Dp(this, 18),
        };
        col.AddView(_ring, ringLp);

        _today = Hud.Centered(Hud.Text(this, "", 12, Hud.Dim, Hud.Medium, 0.2f));
        col.AddView(_today, Hud.Spaced(this, 4));

        // ---- Statusmodule ----
        var modules = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _mDienst = new Hud.Module(this, "DIENST");
        _mLimit = new Hud.Module(this, "LIMIT");
        _mPin = new Hud.Module(this, "PIN");
        _mStatus = new Hud.Module(this, "STATUS");
        foreach (var m in new[] { _mDienst, _mLimit, _mPin, _mStatus })
        {
            var lp = Hud.Spaced(this, 0, 1);
            lp.LeftMargin = lp.RightMargin = Hud.Dp(this, 4);
            modules.AddView(m.View, lp);
        }
        col.AddView(modules, Hud.Spaced(this, 18));

        // ---- Zeitlimit ----
        col.AddView(Hud.SectionTitle(this, "Tageslimit"), Hud.Spaced(this, 24));
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        void Add(View v, float weight)
        {
            var lp = Hud.Spaced(this, 0, weight);
            lp.LeftMargin = lp.RightMargin = Hud.Dp(this, 3);
            row.AddView(v, lp);
        }
        Add(Hud.Button(this, "−5", () => ChangeLimit(-5)), 1);
        Add(Hud.Button(this, "−1", () => ChangeLimit(-1)), 1);
        _limit = Hud.Centered(Hud.Text(this, "", 20, Color.White, Hud.Light, 0.05f));
        Add(_limit, 1.5f);
        Add(Hud.Button(this, "+1", () => ChangeLimit(+1)), 1);
        Add(Hud.Button(this, "+5", () => ChangeLimit(+5)), 1);
        col.AddView(row, Hud.Spaced(this, 10));
        col.AddView(Hud.Centered(Hud.Text(this, "verkürzen frei · verlängern nur mit PIN", 11, Hud.Dim, Hud.Medium, 0.05f)), Hud.Spaced(this, 6));

        // ---- Bonuszeit ----
        col.AddView(Hud.SectionTitle(this, "Bonuszeit heute"), Hud.Spaced(this, 24));
        var brow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        foreach (var m in new[] { 5, 15, 30 })
        {
            int mins = m;
            var lp = Hud.Spaced(this, 0, 1);
            lp.LeftMargin = lp.RightMargin = Hud.Dp(this, 3);
            brow.AddView(Hud.Button(this, $"+{mins} min", () => AddBonus(mins)), lp);
        }
        col.AddView(brow, Hud.Spaced(this, 10));
        _bonus = Hud.Centered(Hud.Text(this, "", 12, Hud.Dim, Hud.Medium, 0.1f));
        col.AddView(_bonus, Hud.Spaced(this, 8));
        _bonusRemove = Hud.Button(this, "Bonuszeit entfernen", RemoveBonus, Hud.Amber);
        col.AddView(_bonusRemove, Hud.Spaced(this, 8));

        // ---- Modus ----
        col.AddView(Hud.SectionTitle(this, "Wenn Limit erreicht"), Hud.Spaced(this, 24));
        var mrow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _modePhotos = Hud.Button(this, "Nur Bilder", () => SetMode(BlockerState.Mode.PhotosOnly));
        _modeClose = Hud.Button(this, "App schließen", () => SetMode(BlockerState.Mode.CloseApp));
        foreach (var b in new[] { _modePhotos, _modeClose })
        {
            var lp = Hud.Spaced(this, 0, 1);
            lp.LeftMargin = lp.RightMargin = Hud.Dp(this, 3);
            mrow.AddView(b, lp);
        }
        col.AddView(mrow, Hud.Spaced(this, 10));
        col.AddView(Hud.Centered(Hud.Text(this,
            "Nur Bilder: Videos werden überdeckt, Bilder bleiben\nApp schließen: Instagram/Shorts werden ganz zugemacht",
            11, Hud.Dim, Hud.Medium, 0.03f)), Hud.Spaced(this, 6));

        // ---- Aktionen ----
        col.AddView(Hud.SectionTitle(this, "Steuerung"), Hud.Spaced(this, 24));
        _unlock = Hud.Button(this, "Mit PIN freischalten", () =>
            StartActivity(new Intent(this, typeof(LockActivity))), Hud.Amber);
        col.AddView(_unlock, Hud.Spaced(this, 10));
        _relock = Hud.Button(this, "Freischaltung aufheben", () =>
        {
            BlockerState.RelockToday();
            Toast("Limit gilt wieder");
        }, Hud.Amber);
        col.AddView(_relock, Hud.Spaced(this, 10));
        col.AddView(Hud.Button(this, "Statistik", () =>
            StartActivity(new Intent(this, typeof(StatsActivity)))), Hud.Spaced(this, 10));
        col.AddView(Hud.Button(this, "Dienst aktivieren", OpenAccessibilitySettings), Hud.Spaced(this, 10));
        col.AddView(Hud.Button(this, "PIN ändern", ChangePin), Hud.Spaced(this, 10));
        col.AddView(Hud.Button(this, "Scan-Log", ShowScanLog, Hud.Dim), Hud.Spaced(this, 10));

        col.AddView(Hud.Centered(Hud.Text(this,
            "ZÄHLT: REELS + FEED-VIDEOS · TIKTOK · SHORTS\nBILDER ZÄHLEN NICHT", 9.5f, Hud.Dim, Hud.Medium, 0.15f)), Hud.Spaced(this, 22));

        var scroll = new ScrollView(this) { FillViewport = true, Background = Hud.Background() };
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
        int limit = BlockerState.TotalLimitSeconds;
        bool unlocked = BlockerState.UnlockedToday;
        bool locked = BlockerState.IsLocked;

        _ring.Used = limit == 0 ? 1 : (float)used / limit;
        _ring.CenterText = unlocked ? "FREI" : BlockerState.Format(BlockerState.RemainingSeconds);
        _ring.SubText = unlocked ? "BIS MITTERNACHT" : locked ? "GESPERRT" : "VERBLEIBEND";
        _ring.TopText = enabled ? "REELS-ZEIT" : "DIENST AUS";
        _ring.Accent = !enabled ? Hud.Red : locked ? Hud.Amber : unlocked ? Hud.Ok : Hud.Cyan;

        int pct = limit == 0 ? 100 : Math.Min(100, used * 100 / limit);
        _today.Text = $"HEUTE {BlockerState.Format(used)} / {BlockerState.Format(limit)}  ·  {pct}%";

        _system.Text = enabled ? "● SYSTEM ONLINE" : "● SYSTEM OFFLINE – DIENST AKTIVIEREN";
        _system.SetTextColor(enabled ? Hud.Ok : Hud.Red);

        _mDienst.Set(enabled ? "AN" : "AUS", enabled ? Hud.Ok : Hud.Red);
        int bonus = BlockerState.BonusMinutes;
        _mLimit.Set(bonus > 0 ? $"{BlockerState.LimitMinutes}+{bonus}" : $"{BlockerState.LimitMinutes} MIN", Hud.Cyan);
        _bonus.Text = bonus > 0 ? $"HEUTE +{bonus} MIN BONUS" : "KEINE BONUSZEIT";
        _bonusRemove.Visibility = bonus > 0 ? ViewStates.Visible : ViewStates.Gone;
        bool photos = BlockerState.BlockMode == BlockerState.Mode.PhotosOnly;
        _modePhotos.Background = Hud.Panel(this, photos ? Hud.Cyan : Hud.Dim, photos ? 70 : 10);
        _modePhotos.SetTextColor(photos ? Color.White : Hud.Dim);
        _modeClose.Background = Hud.Panel(this, !photos ? Hud.Cyan : Hud.Dim, !photos ? 70 : 10);
        _modeClose.SetTextColor(!photos ? Color.White : Hud.Dim);
        _mPin.Set(BlockerState.HasPin ? "GESETZT" : "FEHLT", BlockerState.HasPin ? Hud.Ok : Hud.Red);
        _mStatus.Set(unlocked ? "FREI" : locked ? "SPERRE" : "AKTIV",
                     unlocked ? Hud.Ok : locked ? Hud.Amber : Hud.Cyan);

        _limit.Text = $"{BlockerState.LimitMinutes} min";
        _unlock.Visibility = locked ? ViewStates.Visible : ViewStates.Gone;
        _relock.Visibility = unlocked ? ViewStates.Visible : ViewStates.Gone;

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

        AskPin("PIN für längeres Limit", pin =>
        {
            if (BlockerState.CheckPin(pin))
            {
                BlockerState.LimitMinutes = newValue;
                _limit.Text = $"{newValue} min";
            }
            else Toast("ZUGRIFF VERWEIGERT");
        });
    }

    // ---------------- Bonuszeit ----------------
    void AddBonus(int minutes)
    {
        void Do()
        {
            BlockerState.BonusMinutes += minutes;
            Toast($"+{minutes} Minuten für heute");
        }
        if (!BlockerState.HasPin) { Do(); return; }
        AskPin($"PIN für +{minutes} Minuten", pin =>
        {
            if (BlockerState.CheckPin(pin)) Do();
            else Toast("ZUGRIFF VERWEIGERT");
        });
    }

    void RemoveBonus()
    {
        BlockerState.BonusMinutes = 0;
        Toast("Bonuszeit entfernt");
    }

    // ---------------- Modus ----------------
    void SetMode(BlockerState.Mode mode)
    {
        if (mode == BlockerState.BlockMode) return;
        // strenger werden geht immer, lockerer nur mit PIN
        if (mode == BlockerState.Mode.CloseApp || !BlockerState.HasPin)
        {
            BlockerState.BlockMode = mode;
            return;
        }
        AskPin("PIN für Modus „Nur Bilder“", pin =>
        {
            if (BlockerState.CheckPin(pin)) BlockerState.BlockMode = mode;
            else Toast("ZUGRIFF VERWEIGERT");
        });
    }

    // ---------------- PIN ----------------
    void SetupFirstPin()
    {
        AskPin("Neue 6-stellige PIN festlegen", first =>
        {
            if (!BlockerState.IsValidPinFormat(first)) { Toast("PIN muss 6 Ziffern haben"); SetupFirstPin(); return; }
            AskPin("PIN wiederholen", second =>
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
        AskPin("Aktuelle PIN", old =>
        {
            if (!BlockerState.CheckPin(old)) { Toast("ZUGRIFF VERWEIGERT"); return; }
            AskPin("Neue 6-stellige PIN", first =>
            {
                if (!BlockerState.IsValidPinFormat(first)) { Toast("PIN muss 6 Ziffern haben"); return; }
                AskPin("PIN wiederholen", second =>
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
        input.SetTextColor(Hud.Cyan);
        input.Typeface = Hud.Light;
        input.LetterSpacing = 0.4f;

        var box = Hud.Column(this, 16);
        box.AddView(input);

        var dialog = new AlertDialog.Builder(this, Android.Resource.Style.ThemeMaterialDialogAlert)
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
        new AlertDialog.Builder(this, Android.Resource.Style.ThemeMaterialDialogAlert)
            .SetTitle("Dienst aktivieren")!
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

        var tv = Hud.Text(this, log, 12);
        tv.SetTextIsSelectable(true);
        var box = Hud.Column(this, 16);
        box.AddView(tv);
        var scroll = new ScrollView(this);
        scroll.AddView(box);

        new AlertDialog.Builder(this, Android.Resource.Style.ThemeMaterialDialogAlert)
            .SetTitle("Scan-Log")!
            .SetView(scroll)!
            .SetPositiveButton("OK", (_, _) => { })!
            .Show();
    }

    void Toast(string msg) => Android.Widget.Toast.MakeText(this, msg, ToastLength.Short)!.Show();
}
