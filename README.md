<!-- panel:header -->

<p align="right"><strong>English</strong>　/　<a href="README.tr.md" lang="tr">Türkçe</a></p>

<h1><img src="docs/readme/cover-en.svg" width="1080" alt="Sanctuaried Timer — Diablo IV event overlay for Windows"/></h1>

<p>Track Helltide, World Boss and Legion while you play. The overlay shows the current Helltide region when confirmed and the next base-game region alongside its start time.</p>

<p><a href="https://github.com/ilker-binzet/Sanctuaried-Timer/releases/latest"><img src="docs/readme/download-en.svg" height="32" alt="Download for Windows"/></a></p>

<p><a href="#quick-start"><img src="docs/readme/nav-keyboard.svg" width="16" height="16" alt=""/> Quick start</a>　·　<a href="#overlay-preview"><img src="docs/readme/nav-overlay.svg" width="16" height="16" alt=""/> Overlay preview</a>　·　<a href="#data-and-accuracy"><img src="docs/readme/nav-data.svg" width="16" height="16" alt=""/> Data and accuracy</a>　·　<a href="#develop-and-contribute"><img src="docs/readme/nav-code.svg" width="16" height="16" alt=""/> Develop and contribute</a></p>

<!-- /panel:header -->

## Overlay preview

Windows screens from [v0.8.1](https://github.com/ilker-binzet/Sanctuaried-Timer/releases/tag/v0.8.1). The in-game overlay shows sample event data. Select a screenshot to see it at full size.

| In-game overlay | Launch window |
| --- | --- |
| <a href="docs/readme/overlay-en.png"><img src="docs/readme/overlay-en.png" width="360" alt="Obsidian panel with the Helltide in Fractured Peaks, Dry Steppes next, and elapsed-time bars for all three events."></a> | <a href="docs/readme/launch-en.png"><img src="docs/readme/launch-en.png" width="360" alt="Overview waiting for Diablo IV, with the in-game keyboard shortcuts."></a> |

| Launcher settings | Tray guide |
| --- | --- |
| <a href="docs/readme/launch-settings-en.png"><img src="docs/readme/launch-settings-en.png" width="360" alt="Language, density, layout, theme, scale and opacity controls."></a> | <a href="docs/readme/tray-guide-en.png"><img src="docs/readme/tray-guide-en.png" width="360" alt="The Windows notification area with the timer icon above the hidden-icons arrow."></a> |

| Notifications | About and safety |
| --- | --- |
| <a href="docs/readme/alerts-en.png"><img src="docs/readme/alerts-en.png" width="360" alt="Notifications"></a> | <a href="docs/readme/about-en.png"><img src="docs/readme/about-en.png" width="360" alt="About and safety"></a> |

## Quick start

1. Get the [latest Windows x64 ZIP](https://github.com/ilker-binzet/Sanctuaried-Timer/releases/latest), extract it, and run `SanctuaryTimers.exe`. The package includes the .NET runtime.
2. The launch window shows whether Diablo IV is ready. When the game is running, choose **Open timers** to return to the game. Use **Settings** to change language and appearance.
3. Choose **Tray guide** to see where Windows keeps the icon, then **Minimize to tray**. Double-click the timer beside the Windows clock or launch the executable again to reopen this window. In windowed fullscreen, the overlay follows Diablo IV and hides when you switch away.

| Action | Control |
| --- | --- |
| Show or hide the timers | <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>F8</kbd> |
| Open in-game settings | <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>F9</kbd> |
| Move the overlay | With settings open, drag the timer panel or settings header. The timer panel keeps its position when settings close. |

If a shortcut is taken, the app tries **Ctrl + Alt + F8/F9**. You can also choose **Settings on next game focus** from the notification area and return to Diablo IV. English is the default. To switch to Turkish before opening the game, choose **Settings → Language → Türkçe** in the launch window.

In the overlay settings, choose **Classic** or **Obsidian** and **Standard**, **Compact**, or **Minimal** density. Adjust scale from **70% to 125%** and background opacity from **30% to 100%**. **Charcoal** and **Hellfire** each give the three events a distinct palette. **From layout** selects the layout’s own palette.

In **Settings → Tracked events**, select the events you want to see. Keep one, two or all three. Pin an event to keep it at the top and use the arrows to reorder events within each group. The panel fits the visible rows and remembers your choices.

The countdown uses Inter with fixed-width digits and a plain zero. The thin bar below each event fills from left to right as time passes. For an active Helltide it fills until closing. Between events it fills until the next start.

## Notifications

Notifications and event sounds start **off**. Press **Ctrl + Shift + F9 → Notifications** in game or open **Notifications** in the launcher. Both screens share the same settings. Check **Enable notifications** and choose a delivery channel.

[View the in-game notification settings](docs/readme/in-game-alerts-en.png)

Expand an event to add multiple reminders. Choose a preset or type 1–1,440 minutes before or after its start. Helltide also supports closing reminders, a final-minute pulse and a closing effect. Use the checkbox beside an event to pause its reminders.

**Smart** uses an overlay while Diablo IV has focus and Windows when you switch away. You can also choose **Overlay**, **Windows** or **Both**. For Windows alerts after the game closes, enable the separate desktop option and leave the app in the tray. Windows controls its own banners, duration and system sound. F8 and row visibility are independent of reminders.

Choose Mini, Compact or Standard and Minimal or Gothic. Set the position, scale and duration. The history lists the 20 most recent real notifications.

Turn on **Event sounds** and adjust the volume. Select a sample and click **Test notification**. A rising tone signals a Helltide start and a falling chime signals its end. A two-note horn announces a World Boss and two metallic strikes announce Legion. All four sounds are built in and last 1.35–1.82 seconds.

The overlay updates progress bars and the final-minute Helltide pulse with the countdown. When you move the game window, the panel follows on the next one-second tick.

A matching World Boss report can show the arena and a nearby waypoint in Standard view. The app has no information about which waypoints you have unlocked. Skovos shows the arena only. Legion reports currently provide times only.

## Safety and responsibility

Sanctuaried Timer is an independent community app by **Ilker Binzet**. It checks the foreground window and executable name using Windows APIs and draws its own WPF window. It does not modify game files, read or write gameplay memory, inject code or automate gameplay.

Blizzard Entertainment has not endorsed or approved this app. Third-party software policies can change. Account safety and freedom from sanctions cannot be guaranteed. You decide whether to use the app and accept the associated risks. Review the notice on first launch or if it changes. Reopen it under **About**. The app stores your choice, settings, event cache and notification history in `%LOCALAPPDATA%\SanctuaryTimers`. [Blizzard terms](https://www.blizzard.com/legal) · [Window detection](Windows/NativeWindow.cs) · [Event requests](Core/HelltidesFeed.cs)

## Data and accuracy

| Event | Region and timing |
| --- | --- |
| <img src="docs/readme/event-helltide.svg" width="24" height="24" alt=""> [Helltide](https://helltides-7e530-r1.firebaseio.com/helltide.json) | The current region comes from a feed record for the same start time. The next region uses a published record or the base-game rotation. A reported closing time takes precedence over the 55-minute fallback. |
| <img src="docs/readme/event-boss.svg" width="24" height="24" alt=""> [World Boss](https://helltides-7e530-r1.firebaseio.com/world_boss.json) | Name and region appear for a matching spawn. If the feed and cache lack a future start, the timer uses the 210-minute cycle. |
| <img src="docs/readme/event-legion.svg" width="24" height="24" alt=""> [Legion](https://helltides-7e530-r1.firebaseio.com/legion.json) | The feed supplies start times. When neither the feed nor cache has a future start, the timer uses the 25-minute cycle. |

Countdowns use UTC. Clock times follow the local Windows time zone. Helltide region forecasts cover the base game. Nahantu and Skovos follow separate expansion schedules.

Region names follow the interface language, including the current and next Helltide regions and the World Boss region. [Diablo IV map in Turkish](https://diablo4.th.gl/tr/db/waypoints_list)

While the panel is visible, each selected event’s Helltides.com feed refreshes independently. Complete records are cached for up to five minutes and refreshed at event boundaries. Incomplete records refresh within one minute. The app reuses recent disk records after a restart and skips disk writes for unchanged responses. Failed feeds retry after 2, 4, 8, then 10 minutes. A hidden panel requests data only for events with active reminders when their delivery channel is available.

[Arena and waypoint guide](https://blizzardwatch.com/2023/06/21/diablo-4-world-bosses) · [Helltides.com](https://helltides.com/) · [Community rotation research](https://github.com/RadMageIRL/d4-tracker/blob/main/data/rotations.json) · [Blizzard 3.3.0 notes](https://news.blizzard.com/en-us/article/24316980/diablo-iv-patch-notes)

## Develop and contribute

<!-- panel:stack -->

<p><a href="https://github.com/ilker-binzet/Sanctuaried-Timer/tree/main/Core"><img src="docs/readme/stack-csharp.svg" height="32" alt="C#"/></a> <a href="https://github.com/ilker-binzet/Sanctuaried-Timer/blob/main/Windows/SanctuaryTimers.csproj"><img src="docs/readme/stack-dotnet.svg" height="32" alt=".NET 10"/></a> <a href="https://github.com/ilker-binzet/Sanctuaried-Timer/blob/main/Windows/OverlayWindow.xaml"><img src="docs/readme/stack-wpf.svg" height="32" alt="WPF"/></a> </p>

<!-- /panel:stack -->

Use the .NET 10 SDK. The Windows overlay uses WPF. The event logic and verification program can also run on Linux or macOS.

```sh
dotnet run --project Verification
dotnet run --project Verification -- --live
dotnet build Windows/SanctuaryTimers.csproj -c Release
```

Use [GitHub Issues](https://github.com/ilker-binzet/Sanctuaried-Timer/issues) for reproducible bugs and feature requests. For timer discrepancies, include the time and time zone, game patch, event, displayed region, and what the in-game map showed. A focused pull request with a verification case is welcome. Update [README.tr.md](README.tr.md) and the Turkish resource file when changing user-facing behavior or text.

The [Windows release workflow](.github/workflows/windows-release.yml) builds and attaches a self-contained ZIP to GitHub Releases for version tags.

To rebuild the GitHub panel in both languages, run `npm ci` and `npm run build` in [docs/panel](docs/panel).
