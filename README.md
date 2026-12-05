# Sanctuaried Timer

<img src="Windows/Assets/SanctuariedTimer.png" width="64" height="64" alt="Sanctuaried Timer app icon">

[English](README.md) · [Türkçe](README.tr.md)

A community-built Windows overlay for Diablo IV. It keeps Helltide, World Boss, and Legion countdowns visible in-game and shows the current and next base-game Helltide regions when data is available.

## Download

Download the **Windows x64 ZIP** from [GitHub Releases](https://github.com/ilker-binzet/Sanctuaried-Timer/releases), extract it, and run `SanctuaryTimers.exe`. The package includes the .NET runtime.

1. Open Diablo IV in windowed fullscreen mode. A brief shortcut hint appears when `Diablo IV.exe` first comes to the foreground. The overlay hides when you switch away from the game.
2. Press **Ctrl + Shift + F8** to show or hide the timers. Press **Ctrl + Shift + F9** to open the in-game settings. Drag the settings header to move the overlay and save its position. If the shortcuts are reserved, the app tries **Ctrl + Alt + F8/F9**. You can also use **Settings on next game focus** in the notification area and return to the game.
3. In the overlay settings, choose the **Classic** or **Patlıcan / Eggplant** layout and the **Standard**, **Compact**, or **Minimal** density. Set the scale from **70% to 125%**, then choose the color theme and background opacity. The **From layout** theme uses the layout’s own palette.

English is the default. Choose **Language → Türkçe** in the notification area menu for Turkish.

## Data and accuracy

- The app reads the public Helltides.com JSON feeds for [Helltide](https://helltides-7e530-r1.firebaseio.com/helltide.json), [World Boss](https://helltides-7e530-r1.firebaseio.com/world_boss.json), and [Legion](https://helltides-7e530-r1.firebaseio.com/legion.json) independently. While the countdown panel is visible, successful feeds refresh every minute in the background. A feed failure leaves the other feeds available.
- Countdown math uses UTC. The app prefers published start times. If a feed and its cache have no upcoming timestamp, it calculates World Boss and Legion starts using the verified 210-minute and 25-minute cycles. It labels calculated times and shows a boss name only when the name belongs to the displayed spawn.
- The current Helltide region comes from a feed record with the same start time. The next region uses a matching record when available and otherwise carries a **forecast** label. When the end timestamp is unavailable, the app uses a 55-minute estimate and counts toward the next start after the event ends.
- Helltide forecasts cover base-game regions. Nahantu and Skovos run on separate expansion timing.

[Helltides.com](https://helltides.com/) · [Community rotation research](https://github.com/RadMageIRL/d4-tracker/blob/main/data/rotations.json) · [Blizzard 3.3.0 notes](https://news.blizzard.com/en-us/article/24316980/diablo-iv-patch-notes)

## Develop and contribute

Use the .NET 10 SDK. The Windows overlay uses WPF. The event logic and verification program can also run on Linux or macOS.

```sh
dotnet run --project Verification
dotnet run --project Verification -- --live
dotnet build Windows/SanctuaryTimers.csproj -c Release
```

Open an issue for a reproducible bug or a feature request. For timer discrepancies, include the time and time zone, game patch, event, displayed region, and what the in-game map showed. A focused pull request with a verification case is welcome. Update [README.tr.md](README.tr.md) and the Turkish resource file when changing user-facing behavior or text.

The [Windows release workflow](.github/workflows/windows-release.yml) builds and attaches a self-contained ZIP to GitHub Releases for version tags.
