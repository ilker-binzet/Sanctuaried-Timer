using System.Text.Json;
using SanctuaryTimers;

var now = DateTimeOffset.Parse("2026-12-05T13:32:39Z");
var boss = HelltidesFeed.ParseRecurring("""
{"startTime":"2026-12-05T14:30:00.000Z","nextTime":"2026-12-05T18:00:00.000Z","boss":"Wandering Death","zone":[{"boss":"Azmodan","name":"Skovos"},{"boss":"Wandering Death","name":"Scosglen"}]}
""");
var legion = HelltidesFeed.ParseRecurring("""
{"startTime":"2026-12-05T16:35:00+03:00","nextTime":"2026-12-05T14:00:00.000Z"}
""");
var region = HelltidesFeed.ParseHelltide("""
{"startTime":"2026-12-05T13:00:00.000Z","endTime":"2026-12-05T13:55:00.000Z","zone":"dry_steppes"}
""");
Check(legion.Start.Offset == TimeSpan.Zero && legion.Start.Minute == 35, "Normalize explicitly offset timestamps");
var liveBoss = EventClock.NextRecurring(RecurringActivity.WorldBoss, boss, now);
Check(!liveBoss.Calculated && liveBoss.Name == "Wandering Death" && liveBoss.Region == "Scosglen" && liveBoss.Start == boss.Start,
    "Use the location of the matching boss and start, even when other zones appear first in the feed");
var nextBoss = EventClock.NextRecurring(RecurringActivity.WorldBoss, boss, boss.Start);
Check(!nextBoss.Calculated && nextBoss.Name is null && nextBoss.Region is null && nextBoss.Start == boss.NextStart,
    "Do not carry the boss name or location to a different spawn");
Check(legion.Region is null, "Legion can publish a start without a location");
var reportedLegion = HelltidesFeed.ParseRecurring("""{"startTime":"2026-12-05T13:35:00Z","zone":"fractured_peaks"}""");
Check(reportedLegion.Region == "Fractured Peaks", "Use an explicit Legion region only when present");
var prefs = new NotificationOptions();
Check(prefs.Route(true, true) == (false, false), "Alerts are opt-in");
prefs = prefs with { Enabled = true };
Check(prefs.Route(true, true) == (true, false) && prefs.Route(false, true) == (false, true)
    && prefs.Route(false, false) == (false, false), "Smart routing follows focus and game lifetime");
Check((prefs with { OutsideGame = true }).Route(false, false) == (false, true), "Optional desktop alerts");
Check((prefs with { Channel = AlertChannel.Both }).Route(true, true) == (true, true), "Dual delivery");
var rules = prefs with { Rules = [new(EventKind.WorldBoss, false, -5), new(EventKind.WorldBoss, false, 2),
    new(EventKind.Helltide, true, 10), new(EventKind.Legion, false, 0)] };
EventNotice[] At(DateTimeOffset time) => Reminders.Due(rules, time.AddSeconds(-1), time, [region],
    boss, legion, [], []).ToArray();
Check(At(boss.Start.AddMinutes(-5)).Single(n => n.Rule.Kind == EventKind.WorldBoss).Region == "Scosglen", "Pre-spawn location");
Check(At(boss.Start.AddMinutes(2)).Single().Name == boss.Name, "Post-spawn identity");
var bothDue = At(boss.Start.AddMinutes(-5));
Check(bothDue.Length == 2 && bothDue.Select(n => n.Key).Distinct().Count() == 2, "Simultaneous boss and Legion alerts");
var laterBoss = new RecurringObservation(boss.NextStart!.Value, null, "Ashava", "Hawezar");
var afterStart = Reminders.Due(rules, boss.Start.AddSeconds(119), boss.Start.AddMinutes(2), [],
    laterBoss, null, [boss], []).Single(n => n.Rule.Kind == EventKind.WorldBoss);
Check(afterStart.Region == "Scosglen" && afterStart.Name == "Wandering Death", "Post-start alert survives feed rotation");
Check(At(legion.Start).Single().Rule.Kind == EventKind.Legion, "Exact rollover");
Check(At(region.End!.Value.AddMinutes(10)).Any(n => n.Rule.End && n.Region == region.Region), "Close reminder crosses hour");
Check(!At(boss.Start.AddMinutes(-5).AddSeconds(1)).Any(), "No repeated wake");
Check(!Reminders.Due(rules, now, now.AddHours(4), [], boss, legion, [], []).Any(), "No stale catch-up on resume");
Check((rules with { Rules = [rules.Rules[0], rules.Rules[0], new(EventKind.Legion, true, 0)] }).Normalize().Rules.Length == 1,
    "Reject duplicates and unsupported Legion ends");
var offlineBoss = EventClock.NextRecurring(RecurringActivity.WorldBoss, null, now);
Check(offlineBoss.Calculated && offlineBoss.Start == boss.Start, "World Boss UTC phase");
var offlineLegion = EventClock.NextRecurring(RecurringActivity.Legion, null, now);
Check(offlineLegion.Calculated && offlineLegion.Start == legion.Start, "Legion UTC phase");
Check(EventClock.NextRecurring(RecurringActivity.Legion, legion, legion.Start).Start == legion.NextStart,
    "Use the published next Legion at the exact rollover");
var afterCachedTimes = DateTimeOffset.Parse("2026-12-05T14:01:00Z");
Check(EventClock.NextRecurring(RecurringActivity.Legion, legion, afterCachedTimes).Start ==
    DateTimeOffset.Parse("2026-12-05T14:25:00Z"), "Use the phase when both cached starts have elapsed");
var changedStart = boss with { Start = boss.Start.AddMinutes(1) };
Check(EventClock.NextRecurring(RecurringActivity.WorldBoss, changedStart, now).Start == changedStart.Start,
    "Use an explicit feed start when it disagrees with the local cycle");

var active = EventClock.BaseHelltideWindow([region], now);
var expectedEnd = DateTimeOffset.Parse("2026-12-05T13:55:00Z");
Check(active.IsActive && active.EndReported && active.CountdownTarget == expectedEnd, "Reported Helltide end");
Check(EventClock.RegionAt(active.Start, [region], allowForecast: false) == new RegionEstimate("Dry Steppes", RegionSource.Feed),
    "Use the timestamp-matched active Helltide region");
Check(EventClock.RegionAt(active.Start, [], allowForecast: false).Source == RegionSource.Unavailable,
    "Do not substitute a forecast for a missing active region");
Check(EventClock.RegionAt(active.NextStart, [region], allowForecast: true) == new RegionEstimate("Kehjistan", RegionSource.Forecast),
    "Mark the next region as a forecast");
var announced = new HelltideObservation(active.NextStart, "Fractured Peaks");
Check(EventClock.RegionAt(active.NextStart, [region, announced], allowForecast: true).Source == RegionSource.Feed,
    "A next-slot feed observation overrides the forecast");
var outlier = region with { Region = "Hawezar" };
Check(EventClock.RegionAt(active.NextStart, [outlier], allowForecast: true).Name == "Kehjistan",
    "An outlier does not shift the next region");
var gap = EventClock.BaseHelltideWindow([region], expectedEnd);
Check(!gap.IsActive && gap.EndReported && gap.CountdownTarget == active.NextStart, "Countdown switches at the end");
var fullHour = EventClock.BaseHelltideWindow([region with { End = active.NextStart }], expectedEnd);
Check(fullHour.IsActive && fullHour.EndReported, "A reported full hour overrides the estimate");
var invalidEnd = EventClock.BaseHelltideWindow([region with { End = active.NextStart.AddMinutes(1) }], expectedEnd);
Check(!invalidEnd.EndReported && invalidEnd.End == expectedEnd, "Reject end timestamps outside the event window");
var previousCache = JsonSerializer.Deserialize<HelltideObservation>(
    """{"Start":"2026-12-05T13:00:00+00:00","Boss":null,"Region":"Dry Steppes"}""")!;
Check(!EventClock.BaseHelltideWindow([previousCache], now).EndReported, "Keep compatibility with the old cache");
Check(EventClock.RegionAt(active.Start.AddMinutes(30), [], allowForecast: true).Source == RegionSource.Unavailable,
    "Do not predict a base region for expansion slots");
Check(EventClock.Countdown(active.NextStart, active.NextStart.AddMilliseconds(-10)) == "00:01",
    "Round remaining time up at the final fraction of a second");
Check(EventClock.Countdown(now.AddMinutes(95), now) == "1:35:00", "Display hours and minutes");

var checkedAt = DateTimeOffset.Parse("2026-12-05T13:40:00Z");
var spawn = new RecurringObservation(checkedAt.AddHours(1), null, "Avarice", "Kehjistan");
Check(FeedFreshness.Recurring(checkedAt, spawn, true) == checkedAt.AddMinutes(5), "Cache a complete boss record");
Check(FeedFreshness.Recurring(checkedAt, spawn with { Region = null }, true) == checkedAt.AddMinutes(1),
    "Retry missing boss metadata sooner");
Check(FeedFreshness.Recurring(checkedAt, new(checkedAt.AddHours(1), null), false) == checkedAt.AddMinutes(5),
    "The Legion schedule does not require boss metadata");
Check(FeedFreshness.Recurring(checkedAt, spawn with { Start = checkedAt.AddSeconds(2) }, true) == checkedAt.AddSeconds(2),
    "A fresh cached record expires at spawn even after restarting");
Check(FeedFreshness.Recurring(checkedAt, new(checkedAt.AddHours(-1), checkedAt.AddSeconds(3)), false) == checkedAt.AddSeconds(3),
    "Recheck the second published slot on time");
Check(FeedFreshness.Helltide(checkedAt, [region]) == checkedAt.AddMinutes(5), "Reuse the confirmed Helltide region");
Check(FeedFreshness.Helltide(expectedEnd.AddSeconds(-1), [region]) == expectedEnd, "Recheck at Helltide close");
Check(FeedFreshness.Helltide(active.NextStart.AddSeconds(-2), [region]) == active.NextStart, "Recheck at the next Helltide start");
Check(FeedFreshness.Helltide(checkedAt, []) == checkedAt.AddMinutes(1), "A missing region gets a shorter cache lifetime");
Check(Enumerable.Range(1, 6).Select(n => FeedFreshness.RetryAfter(n).TotalMinutes).SequenceEqual([2, 4, 8, 10, 10, 10]),
    "Offline retries use a capped independent backoff");

var overlay = new OverlaySession();
Check(overlay.Update(null, true) == OverlaySurface.Hidden, "The overlay stays hidden on the desktop");
Check(overlay.NextWake(OverlaySurface.Hidden, now, windowFallback: false) is null,
    "A hidden overlay with active window notifications has no periodic wake");
Check(overlay.NextWake(OverlaySurface.Hidden, now, windowFallback: true) == TimeSpan.FromMilliseconds(350),
    "Keep watching for the game when Windows notifications are unavailable");
overlay.TogglePanel();
Check(overlay.Update(42, true) == OverlaySurface.Hint, "A new Diablo process shows the startup shortcut");
Check(overlay.NextWake(OverlaySurface.Hint, now, windowFallback: false) is null,
    "The startup shortcut waits for acknowledgement without scheduling animation or timeout");
Check(overlay.Update(null, true) == OverlaySurface.Hidden, "Alt-tabbing hides the unacknowledged shortcut");
Check(overlay.Update(42, true) == OverlaySurface.Hint, "Returning to the game restores the unacknowledged shortcut");
overlay.TogglePanel();
Check(overlay.Update(42, true) == OverlaySurface.Panel, "The panel is opened with the shortcut in game");
Check(overlay.NextWake(OverlaySurface.Panel, now, windowFallback: false) == TimeSpan.FromSeconds(1) &&
    overlay.NextWake(OverlaySurface.Panel, now.AddMilliseconds(275), windowFallback: false) == TimeSpan.FromMilliseconds(725),
    "A visible countdown updates on UTC second boundaries even after a late tick");
overlay.ToggleSettings();
Check(overlay.Update(42, true) == OverlaySurface.Settings, "Settings are opened in game");
Check(overlay.NextWake(OverlaySurface.Settings, now.AddMilliseconds(975), windowFallback: true) == TimeSpan.FromMilliseconds(25),
    "Fallback window checks do not delay a more urgent countdown tick");
Check(overlay.Update(null, true) == OverlaySurface.Hidden, "Alt-tabbing hides even open settings");
Check(overlay.Update(42, true) == OverlaySurface.Panel, "Returning to Diablo restores the click-through panel");
overlay.TogglePanel();
Check(overlay.Update(42, true) == OverlaySurface.Hidden, "The panel shortcut hides the panel");
overlay.RequestSettings();
Check(overlay.Update(null, true) == OverlaySurface.Hidden, "A tray settings request cannot show on the desktop");
Check(overlay.Update(42, true) == OverlaySurface.Settings, "A queued settings request opens only when Diablo is focused");
overlay.CloseSettings();
Check(overlay.Update(42, true) == OverlaySurface.Panel, "Closing settings restores the panel");
Check(overlay.Update(99, true) == OverlaySurface.Hint, "Relaunching Diablo starts a new overlay session");
Check(overlay.Update(99, false) == OverlaySurface.Panel, "A reserved hotkey leaves the game panel usable");

var tracking = TrackedEvents.Restore([null, new((EventKind)99), new(EventKind.Legion, false, true), new(EventKind.Legion)]);
Check(tracking.Length == 3 && tracking[0].Kind == EventKind.Legion && tracking[0].Pinned, "Restore saved order and repair invalid and duplicate entries");
tracking = TrackedEvents.SetVisible(tracking, EventKind.WorldBoss, false);
tracking = TrackedEvents.SetVisible(tracking, EventKind.Helltide, false);
Check(tracking.Count(r => r.Visible) == 1 && tracking.Single(r => r.Visible).Kind == EventKind.Helltide, "Keep one visible event");
Check(TrackedEvents.Restore(tracking.Select(r => r with { Visible = false })).Count(r => r.Visible) == 1, "Repair all-hidden saved state");
Check(!TrackedEvents.CanMove(tracking, 1, -1), "Pinned rows stay above unpinned rows");
Check(TrackedEvents.Move(tracking, EventKind.WorldBoss, -1)[1].Kind == EventKind.WorldBoss, "Reorder within a pin group");
Check(EventClock.ElapsedFraction(now, now.AddMinutes(2), now.AddMinutes(1)) == 0.5 &&
    EventClock.ElapsedFraction(now, now.AddMinutes(2), now.AddMinutes(3)) == 1 &&
    EventClock.ElapsedFraction(now, now.AddMinutes(2), now.AddMinutes(-1)) == 0, "Elapsed bars fill forward within bounds");
var nextLegion = now.AddMinutes(17);
Check(EventClock.ProgressStart(RecurringActivity.Legion, new(now, nextLegion), nextLegion) == now, "Use the actual published interval");
Check(EventClock.ProgressStart(RecurringActivity.WorldBoss, null, nextLegion) == nextLegion.AddMinutes(-210), "Use the calculated cycle when needed");

var launcherSession = new OverlaySession();
launcherSession.RequestPanel();
Check(launcherSession.Update(null, true) == OverlaySurface.Hidden, "Launching timers waits for game focus");
Check(launcherSession.Update(71, true) == OverlaySurface.Panel, "Launcher opens the timers on the first game focus");
launcherSession.TogglePanel();
Check(launcherSession.Update(71, true) == OverlaySurface.Hidden, "Launcher request is consumed once");

var wideGame = new OverlayRect(-3840, 100, 0, 2260);
var startupHint = OverlayPlacement.StartupHint(wideGame, width: 600, height: 160);
Check(startupHint.Left == -2220 && startupHint.Top == 340 && startupHint.Right == -1620,
    "Center the startup shortcut near the top of a 4K secondary game window");

var game = new OverlayRect(-1280, 100, 0, 820);
const int panelWidth = 360;
const int panelHeight = 160;
const int settingsWidth = 410;
const int settingsHeight = 295;
const int gapPixels = 10;
foreach (var (x, y) in new[] { (game.Left - 1, game.Top - 1), (game.Right + 1, game.Top - 1),
    (game.Left - 1, game.Bottom + 1), (game.Right + 1, game.Bottom + 1) })
{
    var panel = OverlayPlacement.Fit(game, x, y, panelWidth, panelHeight);
    var settings = OverlayPlacement.Settings(game, panel, settingsWidth, settingsHeight, gapPixels);
    var frame = panel.Union(settings);
    Check(frame.Left >= game.Left && frame.Right <= game.Right && frame.Top >= game.Top && frame.Bottom <= game.Bottom,
        "An open settings card stays in the game client at all four edges");
    Check((panel.Left == game.Left || panel.Right == game.Right) && (panel.Top == game.Top || panel.Bottom == game.Bottom),
        "Drag constraints use the timer's size, including on a secondary monitor");
    var saved = OverlayOffset.FromPanel(game, panel);
    Check(OverlayPlacement.AnchoredPanel(game, saved, panelWidth, panelHeight) == panel,
        "Opening or closing settings preserves the timer's saved screen position");
    Check(panel.Top == game.Top ? settings.Top == panel.Bottom + gapPixels : settings.Bottom == panel.Top - gapPixels,
        "Settings flip from below to above when the timer reaches the bottom edge");
}
var shallowGame = new OverlayRect(0, 0, 960, 340);
var centered = OverlayPlacement.Fit(shallowGame, 0, 90, panelWidth, panelHeight);
Check(OverlayPlacement.Settings(shallowGame, centered, settingsWidth, settingsHeight, gapPixels).Left == centered.Right + gapPixels,
    "Settings can dock beside the panel in a short game window");
var smallGame = new OverlayRect(10, 20, 410, 340);
var smallPanel = OverlayPlacement.Fit(smallGame, 30, 90, 340, 170);
var smallSettings = OverlayPlacement.Settings(smallGame, smallPanel, 354, 260, gapPixels);
Check(smallPanel.Union(smallSettings) == new OverlayRect(16, 80, 370, 340),
    "Settings fit inside a small game window when there is no room to dock without overlap");

try
{
    HelltidesFeed.ParseRecurring("""{"startTime":"2026-12-05T14:30:00"}""");
    throw new Exception("A time without a timezone was accepted.");
}
catch (InvalidDataException) { }
Console.WriteLine("PASS: feed freshness, event timing, event locations, overlay session, redraw scheduling, and edge placement.");

if (args.Contains("--live"))
{
    var liveWorld = HelltidesFeed.FetchWorldBossAsync(CancellationToken.None);
    var liveLegion = HelltidesFeed.FetchLegionAsync(CancellationToken.None);
    var liveHelltide = HelltidesFeed.FetchHelltideAsync(CancellationToken.None);
    await Task.WhenAll(liveWorld, liveLegion, liveHelltide);
    Console.WriteLine($"PASS: live World Boss {(await liveWorld).Start:O}, Legion {(await liveLegion).Start:O}.");
    var observed = await liveHelltide;
    Console.WriteLine($"PASS: live Helltide {observed.Region} from {observed.Start:O} until {observed.End:O}.");
}

static void Check(bool condition, string description)
{
    if (!condition)
        throw new InvalidOperationException(description);
}
