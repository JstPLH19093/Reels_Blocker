using Android.AccessibilityServices;
using Android.App;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Views.Accessibility;
using Android.Widget;

namespace ReelsBlocker;

/// <summary>
/// Läuft im Hintergrund und erkennt Kurzvideos:
///  - Instagram: Reels-Tab/Vollbild-Reels UND Videos/Reels im normalen Feed (Bilder zählen nicht)
///  - YouTube: Shorts
///  - TikTok: ganze App
/// Die Zeit zählt nur, solange ein Video zu sehen ist. Ist das Limit aufgebraucht:
///  - Instagram-Feed: Videos werden mit einem Sperr-Kasten überdeckt, Bilder bleiben sichtbar
///  - Instagram-Reels / YouTube-Shorts: man wird sofort zurückgeschickt
///  - TikTok: App wird geschlossen, PIN-Sperrbildschirm erscheint
/// </summary>
[Service(
    Name = "de.justin.reelsblocker.ReelsAccessibilityService",
    Label = "Reels Blocker",
    Exported = true,
    Permission = "android.permission.BIND_ACCESSIBILITY_SERVICE")]
[IntentFilter(new[] { "android.accessibilityservice.AccessibilityService" })]
[MetaData("android.accessibilityservice", Resource = "@xml/reels_accessibility_config")]
public class ReelsAccessibilityService : AccessibilityService
{
    const string Instagram = "com.instagram.android";
    const string YouTube = "com.google.android.youtube";

    static readonly HashSet<string> FullAppPackages = new()
    {
        "com.zhiliaoapp.musically",   // TikTok
        "com.ss.android.ugc.trill",   // TikTok (andere Region)
    };

    // Vollbild-Reels (Reels-Tab oder angetipptes Reel)
    static readonly string[] InstagramReelsViewer =
    {
        "clips_viewer_view_pager",
        "clips_viewer_container",
        "clips_ufi_component",
        "clips_author_info",
    };

    // Videos im normalen Feed. Treffer, wenn die View-ID eines dieser Wörter ENTHÄLT.
    static readonly string[] InstagramFeedVideo =
    {
        "video_container",
        "carousel_video_media_group",
        "clips_video_container",
        "clips_media",
        "video_view",
        "row_feed_video",
        "media_video",
    };

    // Diese IDs enthalten zwar "video"/"clips", sind aber keine Videos (Tabs, Kamera, Anrufe)
    static readonly string[] IgnoreIds = { "tab", "call", "camera", "creation", "button", "icon", "badge" };

    static readonly string[] YouTubeMarkers =
    {
        "reel_recycler",
        "reel_player_page_container",
        "reel_watch_player",
        "shorts_player",
    };

    const int MaxNodes = 2000;

    Handler? _handler;
    bool _running;
    long _lastBlockMs, _lastLogMs, _lastOverlayMs, _lastToastMs;
    readonly OverlayManager _overlays = new();
    int _screenW = 1080, _screenH = 2340;

    public static bool IsRunning { get; private set; }

    protected override void OnServiceConnected()
    {
        base.OnServiceConnected();
        IsRunning = true;
        _running = true;
        var dm = Resources!.DisplayMetrics!;
        _screenW = dm.WidthPixels;
        _screenH = dm.HeightPixels;
        _overlays.Init(this);
        _handler = new Handler(Looper.MainLooper!);
        _handler.PostDelayed(Tick, 1000);
    }

    public override void OnAccessibilityEvent(AccessibilityEvent? e)
    {
        // Beim Scrollen im Instagram-Feed die Sperr-Kästen schnell nachführen
        if (e == null || e.PackageName?.ToString() != Instagram) return;
        if (!BlockerState.IsLocked) return;
        long now = SystemClock.UptimeMillis();
        if (now - _lastOverlayMs < 60) return;
        _lastOverlayMs = now;
        try { Check(countTime: false); } catch { }
    }

    public override void OnInterrupt() { }

    public override void OnDestroy()
    {
        _running = false;
        IsRunning = false;
        _overlays.HideAll();
        base.OnDestroy();
    }

    void Tick()
    {
        if (!_running) return;
        try { Check(countTime: true); }
        catch (Exception ex) { Android.Util.Log.Warn("ReelsBlocker", ex.ToString()); }
        _handler?.PostDelayed(Tick, 1000);
    }

    void Check(bool countTime)
    {
        var root = RootInActiveWindow;
        string pkg = root?.PackageName?.ToString() ?? "";
        if (root == null || pkg == PackageName) { _overlays.HideAll(); return; }

        bool locked = BlockerState.IsLocked;

        // ---------- TikTok ----------
        if (FullAppPackages.Contains(pkg))
        {
            _overlays.HideAll();
            if (countTime) Count();
            if (BlockerState.IsLocked) CloseAppAndShowLock();
            return;
        }

        // ---------- YouTube Shorts ----------
        if (pkg == YouTube)
        {
            _overlays.HideAll();
            var yt = Scan(root, pkg, YouTubeMarkers, null);
            if (!yt.FullscreenViewer) return;
            if (countTime) Count();
            if (BlockerState.IsLocked) LeaveViewer("Shorts gesperrt");
            return;
        }

        // ---------- Instagram ----------
        if (pkg == Instagram)
        {
            var ig = Scan(root, pkg, InstagramReelsViewer, InstagramFeedVideo);
            bool anyVideo = ig.FullscreenViewer || ig.Videos.Count > 0;

            if (countTime && anyVideo) Count();
            locked = BlockerState.IsLocked;

            if (!locked) { _overlays.HideAll(); return; }

            if (ig.FullscreenViewer)
            {
                _overlays.HideAll();
                LeaveViewer("Reels gesperrt – Bilder gehen weiter");
                return;
            }
            _overlays.Show(ig.Videos);
            return;
        }

        _overlays.HideAll();
    }

    void Count()
    {
        if (BlockerState.UnlockedToday || BlockerState.RemainingSeconds <= 0) return;
        BlockerState.AddSeconds(1);
    }

    // ------------------------------------------------------------------
    // Bildschirm durchsuchen
    // ------------------------------------------------------------------
    sealed class ScanResult
    {
        public bool FullscreenViewer;
        public readonly List<Rect> Videos = new();
    }

    ScanResult Scan(AccessibilityNodeInfo root, string pkg, string[] viewerMarkers, string[]? videoMarkers)
    {
        var res = new ScanResult();
        var queue = new Queue<AccessibilityNodeInfo>();
        queue.Enqueue(root);
        int visited = 0;
        var log = new List<string>();
        var r = new Rect();

        while (queue.Count > 0 && visited < MaxNodes)
        {
            var node = queue.Dequeue();
            visited++;

            string id = ShortId(node.ViewIdResourceName);
            if (id.Length > 0)
            {
                if (viewerMarkers.Any(m => id == m)) res.FullscreenViewer = true;

                if (videoMarkers != null && node.VisibleToUser
                    && videoMarkers.Any(m => id.Contains(m))
                    && !IgnoreIds.Any(x => id.Contains(x)))
                {
                    node.GetBoundsInScreen(r);
                    // nur große Flächen zählen (das eigentliche Video, nicht kleine Symbole)
                    if (r.Width() > _screenW * 0.5f && r.Height() > _screenH * 0.12f)
                        AddRect(res.Videos, new Rect(r));
                }

                if (log.Count < 40 && (id.Contains("video") || id.Contains("clip") || id.Contains("reel")
                                       || id.Contains("media") || id.Contains("short")))
                {
                    node.GetBoundsInScreen(r);
                    log.Add($"  {id} [{r.Width()}x{r.Height()}]");
                }
            }

            for (int i = 0; i < node.ChildCount; i++)
            {
                var child = node.GetChild(i);
                if (child != null) queue.Enqueue(child);
            }
        }

        WriteScanLog(pkg, res, log);
        return res;
    }

    /// <summary>Verschachtelte Treffer zusammenfassen: nur die äußerste Fläche behalten.</summary>
    static void AddRect(List<Rect> list, Rect r)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Contains(r)) return;
            if (r.Contains(list[i])) { list[i] = r; return; }
        }
        list.Add(r);
    }

    static string ShortId(string? full)
    {
        if (string.IsNullOrEmpty(full)) return "";
        int i = full.IndexOf(":id/", StringComparison.Ordinal);
        return i >= 0 ? full[(i + 4)..] : full;
    }

    void WriteScanLog(string pkg, ScanResult res, List<string> ids)
    {
        long now = Java.Lang.JavaSystem.CurrentTimeMillis();
        if (now - _lastLogMs < 5_000) return;
        _lastLogMs = now;

        BlockerState.ScanLog =
            $"[{DateTime.Now:HH:mm:ss}] {pkg}\n" +
            $"vollbild-reels: {(res.FullscreenViewer ? "JA" : "nein")}\n" +
            $"videos im feed: {res.Videos.Count}\n" +
            string.Join("\n", ids.Distinct());
    }

    // ------------------------------------------------------------------
    // Sperren
    // ------------------------------------------------------------------
    void LeaveViewer(string message)
    {
        long now = SystemClock.UptimeMillis();
        if (now - _lastBlockMs < 800) return;
        _lastBlockMs = now;
        PerformGlobalAction(GlobalAction.Back);
        if (now - _lastToastMs > 4000)
        {
            _lastToastMs = now;
            Toast.MakeText(this, "⛔ " + message, ToastLength.Short)!.Show();
        }
    }

    void CloseAppAndShowLock()
    {
        long now = SystemClock.UptimeMillis();
        if (now - _lastBlockMs < 1500) return;
        _lastBlockMs = now;

        PerformGlobalAction(GlobalAction.Back);
        PerformGlobalAction(GlobalAction.Home);

        var intent = new Intent(this, typeof(LockActivity));
        intent.AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTop | ActivityFlags.SingleTop);
        StartActivity(intent);
    }

    /// <summary>Prüft, ob der Dienst in den Bedienungshilfen eingeschaltet ist.</summary>
    public static bool IsEnabled(Context ctx)
    {
        var enabled = Android.Provider.Settings.Secure.GetString(
            ctx.ContentResolver, Android.Provider.Settings.Secure.EnabledAccessibilityServices);
        return enabled != null && enabled.Contains(ctx.PackageName + "/", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Legt schwarze „REEL GESPERRT“-Kästen über Videos im Instagram-Feed.
/// Die Kästen lassen Berührungen durch, man kann also normal weiterscrollen.
/// </summary>
public class OverlayManager
{
    const int MaxOverlays = 3;
    AccessibilityService? _svc;
    IWindowManager? _wm;
    readonly List<View> _views = new();
    readonly List<bool> _shown = new();

    public void Init(AccessibilityService svc)
    {
        _svc = svc;
        _wm = svc.GetSystemService(Context.WindowService)!.JavaCast<IWindowManager>();
        for (int i = 0; i < MaxOverlays; i++)
        {
            _views.Add(CreateView(svc));
            _shown.Add(false);
        }
    }

    static View CreateView(Context c)
    {
        var box = new LinearLayout(c) { Orientation = Orientation.Vertical };
        box.SetGravity(GravityFlags.Center);
        var bg = new Android.Graphics.Drawables.GradientDrawable();
        bg.SetColor(Color.Argb(250, 3, 8, 18));
        bg.SetStroke(Hud.Dp(c, 2), Hud.Cyan);
        box.Background = bg;

        var title = Hud.Centered(Hud.Text(c, "⛔ REEL GESPERRT", 18, Hud.Cyan, Hud.Medium, 0.2f));
        var sub = Hud.Centered(Hud.Text(c, "Tageslimit erreicht · Bilder gehen weiter", 12, Hud.Dim, Hud.Medium, 0.05f));
        var hint = Hud.Centered(Hud.Text(c, "Freischalten: Reels-Blocker-App öffnen", 11, Hud.Dim, Hud.Light, 0.05f));
        box.AddView(title);
        box.AddView(sub, Hud.Spaced(c, 6));
        box.AddView(hint, Hud.Spaced(c, 4));
        return box;
    }

    WindowManagerLayoutParams Params(Rect r)
    {
        var lp = new WindowManagerLayoutParams(
            r.Width(), r.Height(),
            WindowManagerTypes.AccessibilityOverlay,
            WindowManagerFlags.NotFocusable | WindowManagerFlags.NotTouchable
                | WindowManagerFlags.LayoutInScreen | WindowManagerFlags.LayoutNoLimits,
            Format.Translucent)
        {
            Gravity = GravityFlags.Top | GravityFlags.Left,
            X = r.Left,
            Y = r.Top,
        };
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
            lp.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.Always;
        return lp;
    }

    public void Show(List<Rect> rects)
    {
        if (_wm == null) return;
        for (int i = 0; i < MaxOverlays; i++)
        {
            try
            {
                if (i < rects.Count)
                {
                    var lp = Params(rects[i]);
                    if (_shown[i]) _wm.UpdateViewLayout(_views[i], lp);
                    else { _wm.AddView(_views[i], lp); _shown[i] = true; }
                }
                else if (_shown[i])
                {
                    _wm.RemoveView(_views[i]);
                    _shown[i] = false;
                }
            }
            catch (Exception ex)
            {
                Android.Util.Log.Warn("ReelsBlocker", "Overlay: " + ex.Message);
            }
        }
    }

    public void HideAll() => Show(new List<Rect>());
}
