using System.Text.Json;
using System.Text.Json.Serialization;
using Android.Content;

namespace ReelsBlocker;

/// <summary>
/// Speichert pro Tag, wie lange du Kurzvideos geschaut hast (getrennt nach App)
/// und wie oft gesperrt wurde. Es werden die letzten 90 Tage aufgehoben.
/// </summary>
public static class Stats
{
    public enum App { Instagram, TikTok, YouTube }

    public class Day
    {
        public int Ig { get; set; }
        public int Tt { get; set; }
        public int Yt { get; set; }
        public int Blocks { get; set; }
        public int LimitMin { get; set; }
        public int Total => Ig + Tt + Yt;
    }

    const string PrefsName = "reels_blocker_stats";
    const string Key = "days";
    const int KeepDays = 90;

    static Dictionary<string, Day>? _cache;
    static long _lastSave;

    static ISharedPreferences Prefs =>
        Android.App.Application.Context.GetSharedPreferences(PrefsName, FileCreationMode.Private)!;

    static string DayKey(DateTime d) => d.ToString("yyyy-MM-dd");

    static Dictionary<string, Day> Data
    {
        get
        {
            if (_cache != null) return _cache;
            try
            {
                var json = Prefs.GetString(Key, null);
                _cache = string.IsNullOrEmpty(json)
                    ? new Dictionary<string, Day>()
                    : JsonSerializer.Deserialize(json, StatsJson.Default.DictionaryStringDay) ?? new();
            }
            catch { _cache = new Dictionary<string, Day>(); }
            return _cache;
        }
    }

    static Day TodayEntry()
    {
        var k = DayKey(DateTime.Today);
        if (!Data.TryGetValue(k, out var d))
        {
            d = new Day();
            Data[k] = d;
            Cleanup();
        }
        d.LimitMin = BlockerState.LimitMinutes + BlockerState.BonusMinutes;
        return d;
    }

    public static void AddSecond(App app)
    {
        var d = TodayEntry();
        switch (app)
        {
            case App.Instagram: d.Ig++; break;
            case App.TikTok: d.Tt++; break;
            case App.YouTube: d.Yt++; break;
        }
        Save(false);
    }

    public static void AddBlock()
    {
        TodayEntry().Blocks++;
        Save(true);
    }

    static void Save(bool force)
    {
        long now = Java.Lang.JavaSystem.CurrentTimeMillis();
        if (!force && now - _lastSave < 5000) return; // höchstens alle 5 s schreiben
        _lastSave = now;
        try { Prefs.Edit()!.PutString(Key, JsonSerializer.Serialize(Data, StatsJson.Default.DictionaryStringDay)).Apply(); } catch { }
    }

    public static void Flush() => Save(true);

    static void Cleanup()
    {
        var cutoff = DayKey(DateTime.Today.AddDays(-KeepDays));
        foreach (var k in Data.Keys.Where(k => string.CompareOrdinal(k, cutoff) < 0).ToList())
            Data.Remove(k);
    }

    public static Day Get(DateTime date) =>
        Data.TryGetValue(DayKey(date.Date), out var d) ? d : new Day();

    /// <summary>Die letzten n Tage, ältester zuerst, heute zuletzt.</summary>
    public static List<(DateTime Date, Day Day)> LastDays(int n) =>
        Enumerable.Range(0, n).Select(i => DateTime.Today.AddDays(-(n - 1 - i)))
                  .Select(d => (d, Get(d))).ToList();

    /// <summary>Tage am Stück (bis gestern) unter dem Limit.</summary>
    public static int Streak()
    {
        int streak = 0;
        for (int i = 1; i <= KeepDays; i++)
        {
            var date = DateTime.Today.AddDays(-i);
            if (!Data.TryGetValue(DayKey(date), out var d)) break;
            int limit = d.LimitMin > 0 ? d.LimitMin : BlockerState.LimitMinutes;
            if (d.Total > limit * 60) break;
            streak++;
        }
        return streak;
    }

    public static string Fmt(int seconds)
    {
        if (seconds < 60) return $"{seconds}s";
        int m = seconds / 60;
        return m < 60 ? $"{m} min" : $"{m / 60}h {m % 60:00}m";
    }
}

/// <summary>JSON ohne Reflection (nötig, weil die Release-APK verkleinert wird).</summary>
[JsonSerializable(typeof(Dictionary<string, Stats.Day>))]
internal partial class StatsJson : JsonSerializerContext { }
