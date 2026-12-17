using Android.AccessibilityServices;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Views.Accessibility;

namespace ReelsBlocker;

/// <summary>
/// Läuft im Hintergrund, schaut jede Sekunde nach, ob gerade Reels / TikTok / Shorts offen sind,
/// zählt die Zeit und sperrt nach Ablauf des Limits.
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
    // ------------------------------------------------------------------
    // Welche Apps beobachtet werden
    // ------------------------------------------------------------------
    const string Instagram = "com.instagram.android";
    const string YouTube = "com.google.android.youtube";

    // TikTok besteht praktisch nur aus Kurzvideos -> die ganze App zählt
    static readonly HashSet<string> FullAppPackages = new()
    {
        "com.zhiliaoapp.musically",   // TikTok
        "com.ss.android.ugc.trill",   // TikTok (andere Region)
    };

    // View-IDs, an denen der Reels-/Shorts-Player erkannt wird.
    // Falls Instagram/YouTube etwas ändern: in der App unter [ SCAN-LOG ] nachsehen und hier ergänzen.
    static readonly string[] InstagramMarkers =
    {
        "clips_viewer_view_pager",
        "clips_viewer_container",
        "clips_video_container",
        "clips_ufi_component",
        "clips_author_info",
    };

    static readonly string[] YouTubeMarkers =
    {
        "reel_recycler",
        "reel_player_page_container",
        "reel_watch_player",
        "shorts_player",
    };

    const int MaxNodes = 1500;

    Handler? _handler;
    bool _running;
    long _lastBlockMs;
    long _lastLogMs;

    public static bool IsRunning { get; private set; }

    protected override void OnServiceConnected()
    {
        base.OnServiceConnected();
        IsRunning = true;
        _running = true;
        _handler = new Handler(Looper.MainLooper!);
        _handler.PostDelayed(Tick, 1000);
    }

    public override void OnAccessibilityEvent(AccessibilityEvent? e)
    {
        // Die eigentliche Arbeit macht Tick() – so wird auch erkannt, wenn man in Reels nur scrollt.
    }

    public override void OnInterrupt() { }

    public override void OnDestroy()
    {
        _running = false;
        IsRunning = false;
        base.OnDestroy();
    }

    void Tick()
    {
        if (!_running) return;
        try
        {
            Check();
        }
        catch (Exception ex)
        {
            Android.Util.Log.Warn("ReelsBlocker", ex.ToString());
        }
        _handler?.PostDelayed(Tick, 1000);
    }

    void Check()
    {
        var root = RootInActiveWindow;
        if (root == null) return;

        string pkg = root.PackageName?.ToString() ?? "";
        if (pkg == PackageName) return; // eigene App ignorieren

        bool inShortVideo;
        if (FullAppPackages.Contains(pkg))
            inShortVideo = true;
        else if (pkg == Instagram)
            inShortVideo = ContainsMarker(root, InstagramMarkers, pkg);
        else if (pkg == YouTube)
            inShortVideo = ContainsMarker(root, YouTubeMarkers, pkg);
        else
            return;

        if (!inShortVideo) return;

        if (BlockerState.UnlockedToday) return;

        if (BlockerState.RemainingSeconds > 0)
        {
            BlockerState.AddSeconds(1);
            if (BlockerState.RemainingSeconds > 0) return;
        }

        Block();
    }

    /// <summary>Sucht im Bildschirminhalt nach einer der Reels-View-IDs.</summary>
    bool ContainsMarker(AccessibilityNodeInfo root, string[] markers, string pkg)
    {
        var queue = new Queue<AccessibilityNodeInfo>();
        queue.Enqueue(root);
        int visited = 0;
        bool found = false;
        var seenIds = new HashSet<string>();

        while (queue.Count > 0 && visited < MaxNodes)
        {
            var node = queue.Dequeue();
            visited++;

            var id = node.ViewIdResourceName;
            if (!string.IsNullOrEmpty(id))
            {
                seenIds.Add(id);
                foreach (var m in markers)
                {
                    if (id.EndsWith("/" + m, StringComparison.Ordinal) || id.EndsWith(":id/" + m, StringComparison.Ordinal))
                    {
                        found = true;
                        break;
                    }
                }
                if (found) break;
            }

            for (int i = 0; i < node.ChildCount; i++)
            {
                var child = node.GetChild(i);
                if (child != null) queue.Enqueue(child);
            }
        }

        WriteScanLog(pkg, seenIds, found);
        return found;
    }

    /// <summary>Merkt sich alle 10 s die interessanten View-IDs, damit man die Erkennung anpassen kann.</summary>
    void WriteScanLog(string pkg, HashSet<string> ids, bool found)
    {
        long now = Java.Lang.JavaSystem.CurrentTimeMillis();
        if (now - _lastLogMs < 10_000) return;
        _lastLogMs = now;

        var interesting = ids
            .Select(i => i.Contains(":id/") ? i[(i.IndexOf(":id/", StringComparison.Ordinal) + 4)..] : i)
            .Where(i => i.Contains("clip") || i.Contains("reel") || i.Contains("short"))
            .Distinct()
            .Take(25);

        BlockerState.ScanLog =
            $"[{DateTime.Now:HH:mm:ss}] {pkg}\n" +
            $"reels erkannt: {(found ? "JA" : "nein")}\n" +
            string.Join("\n", interesting.Select(i => "  " + i));
    }

    /// <summary>Limit erreicht: App verlassen und PIN-Sperre anzeigen.</summary>
    void Block()
    {
        long now = Java.Lang.JavaSystem.CurrentTimeMillis();
        if (now - _lastBlockMs < 1500) return; // nicht mehrfach pro Sekunde auslösen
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
