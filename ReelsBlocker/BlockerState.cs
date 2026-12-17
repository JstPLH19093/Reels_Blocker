using System.Security.Cryptography;
using System.Text;
using Android.Content;

namespace ReelsBlocker;

/// <summary>
/// Alle gespeicherten Werte an einer Stelle: Zeitlimit, genutzte Zeit, PIN (als Hash), Tages-Freischaltung.
/// Alles wird automatisch um Mitternacht zurückgesetzt.
/// </summary>
public static class BlockerState
{
    const string PrefsName = "reels_blocker";
    const string KeyDay = "day";
    const string KeyUsed = "used_seconds";
    const string KeyLimit = "limit_minutes";
    const string KeyPinHash = "pin_hash";
    const string KeyUnlockedDay = "unlocked_day";
    const string KeyScanLog = "scan_log";
    const string KeyFailCount = "fail_count";
    const string KeyLockoutUntil = "lockout_until";
    const string KeyBonus = "bonus_minutes";
    const string KeyMode = "block_mode";

    public const int MinLimit = 1;
    public const int MaxLimit = 240;
    public const int DefaultLimit = 15;

    static ISharedPreferences Prefs =>
        Android.App.Application.Context.GetSharedPreferences(PrefsName, FileCreationMode.Private)!;

    static string Today => DateTime.Now.ToString("yyyy-MM-dd");

    /// <summary>Setzt den Zähler zurück, wenn ein neuer Tag begonnen hat.</summary>
    static void EnsureToday()
    {
        if (Prefs.GetString(KeyDay, "") != Today)
        {
            Prefs.Edit()!
                .PutString(KeyDay, Today)
                .PutInt(KeyUsed, 0)
                .PutInt(KeyFailCount, 0)
                .PutInt(KeyBonus, 0)
                .Apply();
        }
    }

    // ---------- Zeit ----------
    public static int UsedSeconds
    {
        get { EnsureToday(); return Prefs.GetInt(KeyUsed, 0); }
    }

    public static void AddSeconds(int seconds)
    {
        EnsureToday();
        Prefs.Edit()!.PutInt(KeyUsed, UsedSeconds + seconds).Apply();
    }

    public static int LimitMinutes
    {
        get => Prefs.GetInt(KeyLimit, DefaultLimit);
        set => Prefs.Edit()!.PutInt(KeyLimit, Math.Clamp(value, MinLimit, MaxLimit)).Apply();
    }

    /// <summary>Zusätzliche Minuten nur für heute (um Mitternacht wieder 0).</summary>
    public static int BonusMinutes
    {
        get { EnsureToday(); return Prefs.GetInt(KeyBonus, 0); }
        set { EnsureToday(); Prefs.Edit()!.PutInt(KeyBonus, Math.Clamp(value, 0, 600)).Apply(); }
    }

    public static int TotalLimitSeconds => (LimitMinutes + BonusMinutes) * 60;

    public static int RemainingSeconds => Math.Max(0, TotalLimitSeconds - UsedSeconds);

    // ---------- Was passiert, wenn das Limit erreicht ist ----------
    public enum Mode { PhotosOnly = 0, CloseApp = 1 }

    public static Mode BlockMode
    {
        get => (Mode)Prefs.GetInt(KeyMode, (int)Mode.PhotosOnly);
        set => Prefs.Edit()!.PutInt(KeyMode, (int)value).Apply();
    }

    // ---------- Sperre / Freischaltung ----------
    public static bool UnlockedToday => Prefs.GetString(KeyUnlockedDay, "") == Today;

    public static bool IsLocked => !UnlockedToday && RemainingSeconds <= 0;

    public static void RelockToday() => Prefs.Edit()!.Remove(KeyUnlockedDay).Apply();

    public static void UnlockForToday() =>
        Prefs.Edit()!.PutString(KeyUnlockedDay, Today).PutInt(KeyFailCount, 0).Apply();

    // ---------- PIN ----------
    public static bool HasPin => !string.IsNullOrEmpty(Prefs.GetString(KeyPinHash, null));

    public static bool IsValidPinFormat(string? pin) =>
        pin is { Length: 6 } && pin.All(char.IsDigit);

    public static void SetPin(string pin) =>
        Prefs.Edit()!.PutString(KeyPinHash, Hash(pin)).Apply();

    public static bool CheckPin(string pin) =>
        HasPin && Prefs.GetString(KeyPinHash, "") == Hash(pin);

    static string Hash(string pin)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes("rb-salt-v1:" + pin));
        return Convert.ToHexString(bytes);
    }

    // ---------- Schutz gegen Durchprobieren ----------
    public static int FailCount => Prefs.GetInt(KeyFailCount, 0);

    public static long LockoutUntil => Prefs.GetLong(KeyLockoutUntil, 0);

    public static void RegisterFail()
    {
        int fails = FailCount + 1;
        var edit = Prefs.Edit()!.PutInt(KeyFailCount, fails);
        if (fails % 3 == 0) // nach jeweils 3 Fehlversuchen: Wartezeit, die immer länger wird
        {
            long waitMs = 30_000L * (fails / 3);
            edit.PutLong(KeyLockoutUntil, Java.Lang.JavaSystem.CurrentTimeMillis() + waitMs);
        }
        edit.Apply();
    }

    // ---------- Scan-Log (zum Anpassen, falls Instagram/YouTube ihre App ändern) ----------
    public static string ScanLog
    {
        get => Prefs.GetString(KeyScanLog, "") ?? "";
        set => Prefs.Edit()!.PutString(KeyScanLog, value).Apply();
    }

    public static string Format(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";
}
