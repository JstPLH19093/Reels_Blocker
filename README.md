# Reels Blocker

Android-App (C# / .NET 10 for Android), die nur den **Reels-Bereich** sperrt – nicht die ganze App.

- Überwacht: Instagram Reels, TikTok (ganze App, da nur Kurzvideos), YouTube Shorts
- Einstellbares Tageslimit (1–240 Minuten)
- Limit erreicht → App wird geschlossen, Sperrbildschirm erscheint
- Richtige 6-stellige PIN → frei bis Mitternacht
- Limit verlängern und PIN ändern nur mit PIN
- Nach 3 falschen PINs: Wartezeit (wird immer länger)
- Terminal-Design (schwarz/grün, Monospace)

## APK bekommen (ohne Visual Studio)

GitHub baut die APK bei jeder Änderung automatisch (Reiter **Actions**).
Die fertige Datei liegt danach unter **Releases → „Reels Blocker – neuester Build“ → ReelsBlocker.apk**.

## Installieren auf dem Handy

1. `ReelsBlocker.apk` auf dem Handy öffnen → Installation aus dieser Quelle erlauben.
2. App öffnen → 6-stellige PIN festlegen.
3. **[ DIENST AKTIVIEREN ]** → Bedienungshilfen → Installierte Apps → Reels Blocker → einschalten.
   - Schalter grau („Eingeschränkte Einstellung“)? → Einstellungen → Apps → Reels Blocker → ⋮ → „Eingeschränkte Einstellungen zulassen“.
4. Samsung: Einstellungen → Apps → Reels Blocker → Akku → **Nicht eingeschränkt**, sonst beendet das Handy den Dienst.

## Wenn Reels nicht erkannt werden

Instagram/YouTube ändern ab und zu ihre App. Dann: Reels öffnen, 10 s warten, in der App **[ SCAN-LOG ]** öffnen
und die angezeigten IDs in `ReelsAccessibilityService.cs` bei `InstagramMarkers` bzw. `YouTubeMarkers` ergänzen.

## Grenzen

Den Dienst in den Bedienungshilfen ausschalten oder die App deinstallieren kann Android nicht verhindern.
