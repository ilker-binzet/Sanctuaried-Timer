<img align="right" src="docs/readme/icon-crimson-stopwatch.png" width="72" height="72" alt="Sanctuaried Timer app icon">

# Sanctuaried Timer

[English](README.md) · [Türkçe](README.tr.md)

A community-built Windows overlay for Diablo IV. It keeps Helltide, World Boss, and Legion countdowns visible in-game and shows the current and next base-game Helltide regions when data is available.

<p>
  <a href="https://github.com/ilker-binzet/Sanctuaried-Timer/releases/latest"><img src="docs/readme/badge-windows.png" height="26" alt="Download the latest Windows x64 ZIP"></a>
  <a href="#overlay-preview"><img src="docs/readme/badge-overlay-en.png" height="26" alt="View the Diablo IV overlay"></a>
  <a href="#develop-and-contribute"><img src="docs/readme/badge-dotnet.png" height="26" alt="Build from source with .NET 10 and WPF"></a>
</p>

## Overlay preview

![Eggplant overlay with the live Helltide in Kehjistan, the next region Hawezar, and World Boss and Legion countdowns](docs/readme/overlay-en.png)

*Patlıcan / Eggplant layout at Standard density, shown with sample event data.*

## Quick start

1. Get the [latest Windows x64 ZIP](https://github.com/ilker-binzet/Sanctuaried-Timer/releases/latest), extract it, and run `SanctuaryTimers.exe`. The package includes the .NET runtime.
2. Open Diablo IV in windowed fullscreen mode. A brief shortcut hint appears when `Diablo IV.exe` first comes to the foreground. The overlay hides when you switch away from the game.

| Action | Control |
| --- | --- |
| Show or hide the timers | <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>F8</kbd> |
| Open in-game settings | <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>F9</kbd> |
| Move the overlay | With settings open, drag the timer panel or settings header. The timer panel keeps its position when settings close. |

If a shortcut is taken, the app tries **Ctrl + Alt + F8/F9**. You can also choose **Settings on next game focus** from the notification area and return to Diablo IV. English is the default. Choose **Language → Türkçe** in the same menu for Turkish.

In the overlay settings, choose **Classic** or **Patlıcan / Eggplant** and **Standard**, **Compact**, or **Minimal** density. Adjust scale from **70% to 125%** and set the background opacity and color theme. **From layout** selects the layout’s own palette.

## Data and accuracy

- The app reads the public Helltides.com JSON feeds for [Helltide](https://helltides-7e530-r1.firebaseio.com/helltide.json), [World Boss](https://helltides-7e530-r1.firebaseio.com/world_boss.json), and [Legion](https://helltides-7e530-r1.firebaseio.com/legion.json) independently. While the countdown panel is visible, successful feeds refresh every minute in the background. A feed failure leaves the other feeds available.
- Countdown math uses UTC and clock times use the local Windows time zone. The app prefers published start times. If a feed and its cache have no upcoming timestamp, it calculates World Boss and Legion starts using the 210-minute and 25-minute cycles. The World Boss name and region appear for the matching published spawn. The Legion feed supplies times.
- The current Helltide region comes from a feed record with the same start time. The **Next** line uses a matching record or the base-game rotation. The panel shows the closing time when the feed publishes it. When the end timestamp is unavailable, the countdown uses the 55-minute cycle window.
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
