using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Media = System.Windows.Media;
using Size = System.Windows.Size;

namespace SanctuaryTimers;

public partial class OverlayWindow : Window
{
    private readonly DispatcherTimer wakeTimer = new(DispatcherPriority.Background);
    private readonly CancellationTokenSource lifetime = new();
    private readonly OverlaySession session = new();
    private readonly List<(Forms.ToolStripItem Item, string Key)> menuLabels = [];
    private readonly FeedPoll[] feeds;
    private readonly Forms.NotifyIcon tray;
    private readonly Icon? trayIcon;
    private readonly string storage;
    private HwndSource? source;
    private nint hwnd;
    private nint lastForeground;
    private uint lastForegroundProcess;
    private nint lastGame;
    private uint gameProcess;
    private nint foregroundHook;
    private OverlayRect lastBounds;
    private NativeWindow.WindowEventCallback? windowEventCallback;
    private DispatcherOperation? pendingFollow;
    private OverlaySurface surface;
    private string? panelShortcut;
    private string? settingsShortcut;
    private bool shortcutsRegistered;
    private bool gameFocused;
    private System.Drawing.Point dragOffset;
    private OverlayRect panelBounds;
    private bool detailsDirty = true;
    private DateTimeOffset lastDraw;
    private DateTimeOffset nextEventChange;
    private HelltideWindow displayedHelltide;
    private RecurringCountdown displayedBoss;
    private RecurringCountdown displayedLegion;
    private HelltideObservation[] regionObservations = [];
    private RecurringObservation? worldBoss;
    private RecurringObservation? legion;
    private OverlayOffset offsets = OverlayOffset.Default;
    private Appearance appearance = Appearance.Default;
    private bool dragging;
    private LauncherWindow? launcher;
    internal Appearance Preferences => appearance;
    internal EventRowOption[] EventChoices { get; private set; }

    private bool ShowsCountdowns => surface is OverlaySurface.Panel or OverlaySurface.Settings;
    private bool NeedsWindowFallback => foregroundHook == 0;

    public OverlayWindow() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SanctuaryTimers")) { }

    internal OverlayWindow(string storage)
    {
        this.storage = storage;
        InitializeComponent();
        EventChoices = TrackedEvents.Restore(Read<EventRowOption[]>("events.json"));
        offsets = Read<OverlayOffset>("position.json") ?? offsets;
        appearance = Read<Appearance>("appearance.json") ?? appearance;
        if (!Enum.IsDefined(appearance.Theme))
            appearance = appearance with { Theme = Appearance.Default.Theme };
        if (appearance.Background is < 30 or > 100)
            appearance = appearance with { Background = Appearance.Default.Background };
        if (!Enum.IsDefined(appearance.Layout))
            appearance = appearance with { Layout = OverlayLayout.Obsidian };
        if (appearance.Density is null && appearance.Theme == OverlayTheme.Charcoal)
            appearance = appearance with { Theme = OverlayTheme.LayoutDefault };
        if (!appearance.Density.HasValue || !Enum.IsDefined(appearance.Density.Value))
            appearance = appearance with { Density = appearance.Compact ? OverlayDensity.Compact : OverlayDensity.Standard };
        appearance = appearance with { Scale = Math.Clamp(appearance.Scale, 70, 125) };
        worldBoss = Read<RecurringObservation>("world-boss.json");
        legion = Read<RecurringObservation>("legion.json");
        if (worldBoss is null || legion is null)
        {
            var legacy = Read<LegacySchedule>("schedule.json");
            var now = DateTimeOffset.UtcNow;
            worldBoss ??= MigrateSchedule(legacy?.WorldBoss, now);
            legion ??= MigrateSchedule(legacy?.Legion, now);
        }
        regionObservations = Read<HelltideObservation[]>("regions.json") ?? [];

        InitializeAlerts();
        feeds =
        [
            CreatePoll(EventKind.WorldBoss, "world-boss.json", worldBoss != null,
                at => FeedFreshness.Recurring(at, worldBoss, requireBossDetails: true), async token =>
                {
                    var previous = worldBoss;
                    worldBoss = await ReadAndCacheFeedAsync("world-boss.json", previous, HelltidesFeed.FetchWorldBossAsync, token);
                    RememberSpawn(EventKind.WorldBoss, previous, worldBoss);
                    return previous != worldBoss;
                }),
            CreatePoll(EventKind.Legion, "legion.json", legion != null,
                at => FeedFreshness.Recurring(at, legion, requireBossDetails: false), async token =>
                {
                    var previous = legion;
                    legion = await ReadAndCacheFeedAsync("legion.json", previous, HelltidesFeed.FetchLegionAsync, token);
                    RememberSpawn(EventKind.Legion, previous, legion);
                    return previous != legion;
                }),
            CreatePoll(EventKind.Helltide, "regions.json", regionObservations.Length > 0,
                at => FeedFreshness.Helltide(at, regionObservations), UpdateHelltideAsync)
        ];

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(MenuItem("OpenLauncher", (_, _) => OpenLauncher()));
        menu.Items.Add(MenuItem("QueueSettings", (_, _) =>
        {
            session.RequestSettings();
            FollowGame();
        }));
        menu.Items.Add(AppearanceMenu("Language", [("English", false), ("Türkçe", true)],
            () => appearance.Turkish, turkish =>
            {
                appearance = appearance with { Turkish = turkish };
                ApplyLanguage();
                Save("appearance.json", appearance);
            }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(MenuItem("Refresh", (_, _) =>
        {
            foreach (var feed in feeds)
                feed.NextPoll = DateTimeOffset.MinValue;
            UpdateActivity(DateTimeOffset.UtcNow);
        }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(MenuItem("Exit", (_, _) => Close()));
        trayIcon = Environment.ProcessPath is { } executable
            ? System.Drawing.Icon.ExtractIcon(executable, 0, Forms.SystemInformation.SmallIconSize.Width)
            : null;
        tray = new Forms.NotifyIcon
        {
            Icon = trayIcon ?? SystemIcons.Information,
            ContextMenuStrip = menu,
            Visible = false
        };
        tray.DoubleClick += (_, _) => OpenLauncher();
        ApplyLanguage();
        Loaded += OnLoaded;
        wakeTimer.Tick += (_, _) => Wake();
        SizeChanged += (_, _) =>
        {
            if (surface != OverlaySurface.Hidden)
                QueueFollow(DispatcherPriority.Background);
        };
        DpiChanged += (_, _) => QueueFollow(DispatcherPriority.Background);
    }

    internal bool AcceptNotice()
    {
        if (Read<string>("notice.json") == SafetyWindow.Revision) return true;
        var notice = new SafetyWindow(appearance.Turkish);
        if (notice.ShowDialog() != true) return false;
        UpdateAppearance(appearance with { Turkish = notice.Turkish });
        Save("notice.json", SafetyWindow.Revision);
        return true;
    }

    internal void OpenLauncher()
    {
        if (launcher is null)
        {
            launcher = new LauncherWindow(this);
            launcher.Closed += (_, _) => launcher = null;
        }
        if (!launcher.IsVisible) launcher.Show();
        launcher.Activate();
    }

    internal void OpenPanelInGame(nint game)
    {
        session.RequestPanel();
        NativeWindow.FocusGame(game);
        FollowGame();
    }

    private string T(string key) => UiText.Get(key, appearance.Turkish);

    private Forms.ToolStripMenuItem MenuItem(string key, EventHandler? click = null)
    {
        var item = new Forms.ToolStripMenuItem(key, null, click);
        menuLabels.Add((item, key));
        return item;
    }

    private Forms.ToolStripMenuItem AppearanceMenu<T>(string title, (string Name, T Value)[] options,
        Func<T> current, Action<T> change)
    {
        var menu = MenuItem(title);
        foreach (var (name, value) in options)
        {
            var item = MenuItem(name, (_, _) => change(value));
            menu.DropDownOpening += (_, _) => item.Checked = EqualityComparer<T>.Default.Equals(current(), value);
            menu.DropDownItems.Add(item);
        }
        return menu;
    }

    private void ApplyLanguage()
    {
        foreach (var (item, key) in menuLabels)
            item.Text = T(key);
        foreach (var key in new[] { "AppTitle", "Alerts", "Back", "MoveHint", "NextPrefix", "WorldBoss", "Legion", "SpawnsIn", "StartsIn", "ShowPanel",
            "Settings", "Done", "Layout", "Density", "Theme", "Background", "Scale", "DecreaseScale",
            "IncreaseScale", "ResetPosition", "StandardDensity", "AppearanceHeading", "WindowHeading", "Standard",
            "Compact", "Minimal", "Obsidian", "Classic", "LayoutDefault", "Charcoal", "Hellfire",
            "OpacityHelp", "LayoutHelp", "ScaleHelp", "ThemeHelp" })
            Resources[key] = T(key);
        Title = tray.Text = T("AppTitle");
        launcher?.RefreshPreferences();
        if (AlertsHost.Content is NotificationEditor editor) editor.LoadOptions(this);
        ApplyAppearance();
        detailsDirty = true;
        if (ShowsCountdowns)
            Draw(DateTimeOffset.UtcNow);
    }

    internal void UpdateAppearance(Appearance value)
    {
        if (appearance == value) return;
        var languageChanged = appearance.Turkish != value.Turkish;
        appearance = value;
        if (languageChanged)
            ApplyLanguage();
        else
            ApplyAppearance();
        detailsDirty = true;
        Save("appearance.json", value);
        FollowGame();
    }

    private void DecreaseScale(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Scale = Math.Max(70, appearance.Scale - 5) });

    private void IncreaseScale(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Scale = Math.Min(125, appearance.Scale + 5) });

    private void ResetPosition(object sender, RoutedEventArgs e)
    {
        offsets = OverlayOffset.Default;
        Save("position.json", offsets);
        FollowGame();
    }

    private void SwitchSettings(object sender, RoutedEventArgs e)
    {
        ShowAlertSettings(AlertsHost.Visibility != Visibility.Visible);
        FollowGame();
    }

    private void ShowAlertSettings(bool open)
    {
        if (open)
        {
            // Defer constructing the full editor until the first in-game visit.
            AlertsHost.Content ??= new NotificationEditor();
            ((NotificationEditor)AlertsHost.Content).LoadOptions(this);
        }
        AlertsHost.Visibility = VisibleIf(open);
        GeneralSettings.Visibility = VisibleIf(!open);
        AlertSwitch.SetResourceReference(ContentProperty, open ? "Back" : "Alerts");
        SettingsScroll.ScrollToTop();
    }

    private void CloseSettings(object sender, RoutedEventArgs e)
    {
        session.CloseSettings();
        FollowGame();
    }

    internal static Media.SolidColorBrush Brush(string hex, byte alpha = 255)
    {
        var color = (Media.Color)Media.ColorConverter.ConvertFromString(hex);
        color.A = alpha;
        var brush = new Media.SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        tray.Visible = true;
        hwnd = new WindowInteropHelper(this).Handle;
        source = HwndSource.FromHwnd(hwnd);
        source?.AddHook(WindowMessage);
        // Keep the small, transparent HUD off the game's hardware rendering queue.
        if (source?.CompositionTarget is { } target) target.RenderMode = RenderMode.SoftwareOnly;
        windowEventCallback = OnWindowEvent;
        foregroundHook = NativeWindow.WatchForeground(windowEventCallback);
        NativeWindow.ClickThrough(hwnd, true);
        FollowGame();
    }

    private void OnWindowEvent(nint hook, uint eventType, nint window, int objectId, int childId,
        uint threadId, uint eventTime)
    {
        if (hook == foregroundHook)
            QueueFollow(DispatcherPriority.Input);
    }

    private void QueueFollow(DispatcherPriority priority)
    {
        if (hwnd == 0)
            return;
        if (pendingFollow is { } pending)
        {
            if (priority > pending.Priority)
                pending.Priority = priority;
            return;
        }
        pendingFollow = Dispatcher.BeginInvoke(priority, new Action(() =>
        {
            pendingFollow = null;
            FollowGame();
        }));
    }

    private void Wake()
    {
        wakeTimer.Stop();
        // Sample the client rectangle on an existing wake instead of subscribing to
        // every accessibility event generated by the game, including mouse and UI activity.
        if (NeedsWindowFallback || (gameFocused && (surface != OverlaySurface.Hidden || popup != null)
            && (!TryGameBounds(out var bounds) || bounds != lastBounds)))
        {
            FollowGame();
            return;
        }
        UpdateActivity(DateTimeOffset.UtcNow);
    }

    private void UpdateActivity(DateTimeOffset now)
    {
        if (hwnd == 0)
            return;
        var notify = CanNotify(now);
        if (ShowsCountdowns || notify)
        {
            foreach (var feed in feeds)
                if (!feed.Busy && now >= feed.NextPoll &&
                    (ShowsCountdowns && feed.Enabled || notify && Alerts.Tracks(feed.Kind)))
                    _ = RefreshAsync(feed);

            if (ShowsCountdowns && (detailsDirty || now.ToUnixTimeSeconds() != lastDraw.ToUnixTimeSeconds()))
                Draw(now);
        }

        EvaluateReminders(now, notify);
        var nextWake = session.NextWake(surface, now, NeedsWindowFallback);
        if (nextWake == null && Alerts.Enabled && Alerts.Active.Any(Alerts.Tracks) &&
            (notify || Alerts.Channel != AlertChannel.Overlay))
        {
            // Hidden panels sleep to the minute boundary, with a bounded game-lifetime check.
            var ticks = nextEvaluation > now ? (nextEvaluation - now).Ticks
                : TimeSpan.TicksPerMinute - now.UtcTicks % TimeSpan.TicksPerMinute;
            nextWake = TimeSpan.FromTicks(Math.Min(ticks, TimeSpan.TicksPerSecond * 15));
        }
        if (gameFocused && popup != null && (nextWake == null || nextWake > TimeSpan.FromSeconds(1)))
            nextWake = TimeSpan.FromSeconds(1);
        if (nextWake is { } delay)
        {
            // Calculate the delay after updating the text so work doesn't shift the next tick.
            var elapsed = Math.Max(0, (DateTimeOffset.UtcNow - now).TotalMilliseconds);
            wakeTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, Math.Ceiling(delay.TotalMilliseconds - elapsed)));
            wakeTimer.Start();
        }
        else
            wakeTimer.Stop();
    }

    private FeedPoll CreatePoll(EventKind kind, string file, bool hasData, Func<DateTimeOffset, DateTimeOffset> expires,
        Func<CancellationToken, Task<bool>> update)
    {
        var feed = new FeedPoll(kind, update, expires);
        if (!hasData)
            return feed;
        // The atomic data file's write time is a conservative validation time after a restart.
        // An unchanged server response renews the in-memory lease without touching the disk.
        try
        {
            var path = Path.Combine(storage, file);
            if (File.Exists(path))
            {
                DateTimeOffset written = File.GetLastWriteTimeUtc(path);
                if (written <= DateTimeOffset.UtcNow)
                {
                    feed.NextPoll = expires(written);
                    feed.Succeeded = feed.NextPoll > DateTimeOffset.UtcNow;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return feed;
    }

    private async Task RefreshAsync(FeedPoll feed)
    {
        feed.Busy = true;
        var wasHealthy = feed.Succeeded && !feed.Failed;
        // Base freshness on request start so a response spanning a spawn cannot extend the old slot.
        var started = DateTimeOffset.UtcNow;
        try
        {
            var changed = await feed.Update(lifetime.Token);
            feed.Succeeded = true;
            feed.Failures = 0;
            feed.NextPoll = feed.Expires(started);
            if (changed) nextEvaluation = default;
            detailsDirty |= changed || !wasHealthy;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException
            or InvalidDataException or JsonException)
        {
            feed.Failures = Math.Min(feed.Failures + 1, 4);
            feed.NextPoll = DateTimeOffset.UtcNow + FeedFreshness.RetryAfter(feed.Failures);
            detailsDirty |= wasHealthy;
        }
        finally
        {
            feed.Busy = false;
        }
    }

    private Task<T> ReadAndCacheFeedAsync<T>(string file, T? previous,
        Func<CancellationToken, Task<T>> fetch, CancellationToken cancellation) where T : class => Task.Run(async () =>
    {
        var current = await fetch(cancellation).ConfigureAwait(false);
        cancellation.ThrowIfCancellationRequested();
        if (!EqualityComparer<T>.Default.Equals(previous, current))
            Save(file, current);
        return current;
    }, cancellation);

    private async Task<bool> UpdateHelltideAsync(CancellationToken cancellation)
    {
        var history = regionObservations;
        regionObservations = await ReadAndCacheFeedAsync("regions.json", history, async token =>
        {
            var observed = await HelltidesFeed.FetchHelltideAsync(token).ConfigureAwait(false);
            var previous = Array.Find(history, item => item.Start == observed.Start);
            observed = observed with { End = observed.End ?? previous?.End, Region = observed.Region ?? previous?.Region };
            if (previous == observed)
                return history;
            var cutoff = DateTimeOffset.UtcNow.AddHours(-26);
            return [.. history.Where(item => item.Start != observed.Start && item.Start >= cutoff), observed];
        }, cancellation);
        return !ReferenceEquals(regionObservations, history);
    }

    private static RecurringObservation? MigrateSchedule(LegacyStart[]? entries, DateTimeOffset now)
    {
        var next = entries?.Where(entry => entry.Start > now).OrderBy(entry => entry.Start).Take(2).ToArray();
        return next is { Length: > 0 }
            ? new RecurringObservation(next[0].Start, next.Length > 1 ? next[1].Start : null, next[0].Boss)
            : null;
    }

    private void Draw(DateTimeOffset now)
    {
        if (detailsDirty || now >= nextEventChange || now < lastDraw)
            DrawEventDetails(now);
        lastDraw = now;
        if (HelltideRow.Visibility == Visibility.Visible)
        {
            UpdateEffects(now);
            SetText(HelltideTime, EventClock.Countdown(displayedHelltide.CountdownTarget, now));
            HelltideProgress.Update(displayedHelltide.IsActive ? displayedHelltide.Start : displayedHelltide.End,
                displayedHelltide.CountdownTarget, now);
        }
        if (BossRow.Visibility == Visibility.Visible)
        {
            SetText(BossTime, EventClock.Countdown(displayedBoss.Start, now));
            BossProgress.Update(EventClock.ProgressStart(RecurringActivity.WorldBoss, worldBoss, displayedBoss.Start), displayedBoss.Start, now);
        }
        if (LegionRow.Visibility == Visibility.Visible)
        {
            SetText(LegionTime, EventClock.Countdown(displayedLegion.Start, now));
            LegionProgress.Update(EventClock.ProgressStart(RecurringActivity.Legion, legion, displayedLegion.Start), displayedLegion.Start, now);
        }
    }

    private void DrawEventDetails(DateTimeOffset now)
    {
        var helltide = EventClock.BaseHelltideWindow(regionObservations, now);
        var boss = EventClock.NextRecurring(RecurringActivity.WorldBoss, worldBoss, now);
        var gathering = EventClock.NextRecurring(RecurringActivity.Legion, legion, now);
        displayedHelltide = helltide;
        displayedBoss = boss;
        displayedLegion = gathering;
        nextEventChange = helltide.CountdownTarget;
        if (boss.Start < nextEventChange)
            nextEventChange = boss.Start;
        if (gathering.Start < nextEventChange)
            nextEventChange = gathering.Start;
        detailsDirty = false;

        var current = UiText.Region(EventClock.RegionAt(helltide.Start, regionObservations, allowForecast: false).Name, appearance.Turkish);
        var upcoming = UiText.Region(EventClock.RegionAt(helltide.NextStart, regionObservations, allowForecast: true).Name, appearance.Turkish);
        LiveBadge.Visibility = helltide.IsActive && (helltide.EndReported || current is not null)
            ? Visibility.Visible : Visibility.Collapsed;
        var standard = Density == OverlayDensity.Standard;
        var minimal = Density == OverlayDensity.Minimal;
        var region = helltide.IsActive ? current : null;
        var title = minimal ? region ?? T("Helltide")
            : !standard && region != null ? $"Helltide · {region}"
            : T(ClassicRows && standard ? "HelltideIn" : "Helltide");
        SetText(HelltideTitle, title);
        SetOptionalText(HelltideRegion, standard ? region : null);
        var nextTime = LocalTime(helltide.NextStart);
        var forecast = T("NextPrefix") + (upcoming is null ? nextTime : $"{upcoming} · {nextTime}");
        var closes = helltide.IsActive && helltide.EndReported
            ? string.Format(T("ClosesAt"), LocalTime(helltide.End)) : null;
        SetText(Forecast, ClassicRows && standard && closes != null ? $"{forecast} · {closes}" : forecast);
        SetOptionalText(HelltideCaption, minimal || (ClassicRows && standard) ? null : standard ? closes
            : helltide.EndReported && helltide.IsActive ? LocalTime(helltide.End) : null);
        SetText(HelltideCountdownLabel, T(helltide.IsActive ? "EndsIn" : "StartsIn"));
        FeedDot.Visibility = VisibleIf(Featured && feeds.All(feed => !feed.Enabled || feed.Succeeded && !feed.Failed));
        var bossRegion = UiText.Region(boss.Region, appearance.Turkish);
        SetText(BossTitle, minimal ? bossRegion ?? boss.Name ?? T("WorldBoss") : (standard ? T("NextPrefix") : "") + T("WorldBoss"));
        SetOptionalText(BossDetail, minimal ? null : boss.Name != null && bossRegion != null
            ? $"{bossRegion} · {boss.Name}" : bossRegion ?? boss.Name);
        SetText(LegionTitle, (standard ? T("NextPrefix") : "") + T("Legion"));
        SetOptionalText(LegionDetail, minimal ? null : UiText.Region(gathering.Region, appearance.Turkish) ?? T(standard ? "LegionCycle" : "LegionCycleShort"));
        SetText(BossCountdownLabel, T("SpawnsIn"));
        SetText(LegionCountdownLabel, T("StartsIn"));
        SetText(BossCaption, LocalTime(boss.Start));
        SetText(LegionCaption, LocalTime(gathering.Start));
        QueueFollow(DispatcherPriority.Background);
    }

    private static void SetText(TextBlock element, string value)
    {
        if (element.Text != value)
            element.Text = value;
    }

    private static void SetOptionalText(TextBlock element, string? value)
    {
        SetText(element, value ?? string.Empty);
        element.Visibility = string.IsNullOrWhiteSpace(value) ? Visibility.Collapsed : Visibility.Visible;
    }

    private static string LocalTime(DateTimeOffset time) => $"{time.ToLocalTime():HH:mm}";

    private void FollowGame()
    {
        if (hwnd == 0)
            return;

        var foreground = NativeWindow.GetForegroundWindow();
        var process = NativeWindow.ProcessId(foreground);
        if (foreground != lastForeground || process != lastForegroundProcess)
        {
            lastForeground = foreground;
            lastForegroundProcess = process;
            if (NativeWindow.IsDiabloExecutable(process))
            {
                lastGame = foreground;
                gameProcess = process;
            }
        }

        var bounds = default(OverlayRect);
        var wasFocused = gameFocused;
        gameFocused = (foreground == lastGame ||
            surface == OverlaySurface.Settings && NativeWindow.OwnsWindow(hwnd, foreground))
            && TryGameBounds(out bounds);
        if (wasFocused != gameFocused)
        {
            nextGameCheck = default;
            if (Alerts.Channel == AlertChannel.Overlay) lastCheck = DateTimeOffset.UtcNow;
        }
        if (!gameFocused && !preview && popup != null)
        {
            CloseCard();
        }
        if (gameFocused && !preview && bounds != lastBounds) PositionCard(bounds);
        lastBounds = bounds;
        UpdateShortcuts();
        var now = DateTimeOffset.UtcNow;
        var next = session.Update(gameFocused ? gameProcess : null, panelShortcut is not null);
        SetSurface(next, foreground, now);
        if (next != OverlaySurface.Hidden)
            PlaceOverlay(bounds);
        UpdateActivity(now);
    }

    private void PlaceOverlay(OverlayRect game)
    {
        var dpi = Media.VisualTreeHelper.GetDpi(this);
        var available = new Size(game.Width / dpi.DpiScaleX, game.Height / dpi.DpiScaleY);
        var isHint = surface == OverlaySurface.Hint;
        FrameworkElement main = isHint ? HintPanel : PanelFrame;
        var scale = isHint ? Math.Clamp(available.Width / 1600, 1, 1.6) : PanelScale.ScaleX;
        if (isHint)
            HintScale.ScaleX = HintScale.ScaleY = scale;
        main.MaxWidth = available.Width / scale;
        main.MaxHeight = available.Height / scale;
        var (width, height) = MeasurePixels(main, dpi);
        if (dragging)
        {
            var pointer = Forms.Cursor.Position;
            panelBounds = OverlayPlacement.Fit(game, pointer.X - dragOffset.X, pointer.Y - dragOffset.Y, width, height);
        }
        else if (isHint)
            panelBounds = OverlayPlacement.StartupHint(game, width, height);
        else
            panelBounds = OverlayPlacement.AnchoredPanel(game, offsets, width, height);

        var frame = panelBounds;
        if (surface == OverlaySurface.Settings)
        {
            SettingsPanel.MaxWidth = available.Width;
            SettingsPanel.MaxHeight = Math.Min(available.Height, 630);
            var (settingsWidth, settingsHeight) = MeasurePixels(SettingsPanel, dpi);
            var settings = OverlayPlacement.Settings(game, panelBounds, settingsWidth, settingsHeight,
                (int)Math.Ceiling(8 * dpi.DpiScaleY));
            frame = panelBounds.Union(settings);
            PlaceChild(SettingsPanel, settings, frame, dpi);
        }
        PlaceChild(main, panelBounds, frame, dpi);

        SurfaceRoot.Width = frame.Width / dpi.DpiScaleX;
        SurfaceRoot.Height = frame.Height / dpi.DpiScaleY;
        if (!SurfaceRoot.IsArrangeValid)
            UpdateLayout();
        if (!NativeWindow.GetWindowRect(hwnd, out var window) || window.Left != frame.Left || window.Top != frame.Top)
            NativeWindow.Place(hwnd, frame.Left, frame.Top);
        if (Opacity == 0)
            Opacity = 1;
    }

    private static (int Width, int Height) MeasurePixels(FrameworkElement element, DpiScale dpi)
    {
        element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return ((int)Math.Ceiling(element.DesiredSize.Width * dpi.DpiScaleX),
            (int)Math.Ceiling(element.DesiredSize.Height * dpi.DpiScaleY));
    }

    private static void PlaceChild(FrameworkElement element, OverlayRect bounds, OverlayRect frame, DpiScale dpi)
    {
        Canvas.SetLeft(element, (bounds.Left - frame.Left) / dpi.DpiScaleX);
        Canvas.SetTop(element, (bounds.Top - frame.Top) / dpi.DpiScaleY);
    }

    private void SetSurface(OverlaySurface next, nint foreground, DateTimeOffset now)
    {
        if (next == surface && (next != OverlaySurface.Hidden || !IsVisible))
            return;
        if (surface == OverlaySurface.Settings && next != OverlaySurface.Settings)
        {
            CancelDrag();
            if (AlertsHost.Visibility == Visibility.Visible) ShowAlertSettings(false);
            if (gameFocused && NativeWindow.OwnsWindow(hwnd, foreground))
                NativeWindow.SetForegroundWindow(lastGame);
        }
        surface = next;
        if (!ShowsCountdowns) StopHelltideEffects();
        if (next == OverlaySurface.Hidden)
        {
            Opacity = 0;
            if (IsVisible)
                Hide();
            return;
        }

        HintPanel.Visibility = next == OverlaySurface.Hint ? Visibility.Visible : Visibility.Collapsed;
        PanelFrame.Visibility = next is OverlaySurface.Panel or OverlaySurface.Settings
            ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = next == OverlaySurface.Settings ? Visibility.Visible : Visibility.Collapsed;
        PanelFrame.Cursor = next == OverlaySurface.Settings ? Cursors.SizeAll : null;
        if (!IsVisible)
            Show();
        NativeWindow.ClickThrough(hwnd, next != OverlaySurface.Settings);
        if (ShowsCountdowns)
        {
            detailsDirty = true;
            Draw(now);
        }
    }

    private bool TryGameBounds(out OverlayRect bounds)
    {
        bounds = NativeWindow.IsActiveWindow(lastGame, gameProcess) ? NativeWindow.ClientBounds(lastGame) : default;
        return bounds.Right > bounds.Left && bounds.Bottom > bounds.Top && bounds.Left > -32000 && bounds.Top > -32000;
    }

    private void UpdateShortcuts()
    {
        if (gameFocused == shortcutsRegistered)
            return;
        shortcutsRegistered = gameFocused;
        if (gameFocused)
        {
            panelShortcut = NativeWindow.RegisterShortcut(hwnd, NativeWindow.PanelHotkey, 0x77);
            settingsShortcut = NativeWindow.RegisterShortcut(hwnd, NativeWindow.SettingsHotkey, 0x78);
        }
        else
        {
            NativeWindow.UnregisterShortcut(hwnd, NativeWindow.PanelHotkey);
            NativeWindow.UnregisterShortcut(hwnd, NativeWindow.SettingsHotkey);
            panelShortcut = settingsShortcut = null;
        }
        RefreshShortcutLabels();
    }

    private void RefreshShortcutLabels()
    {
        LaunchKey.Text = panelShortcut?.Replace("+", " + ") ?? string.Empty;
        PanelShortcut.Text = settingsShortcut is null
            ? T("SettingsInTray") : Density == OverlayDensity.Compact ? settingsShortcut.Split('+')[^1]
            : ThemeHeader ? settingsShortcut : string.Format(T("SettingsShortcut"), settingsShortcut);
        ShortcutFrame.ToolTip = settingsShortcut;
        CloseShortcut.Text = settingsShortcut ?? string.Empty;
        FooterShortcut.Text = SettingsFooterShortcut.Text = panelShortcut == null ? string.Empty
            : $"{panelShortcut} · {T("ShowHide")}";
    }

    private void StartDrag(object sender, MouseButtonEventArgs e)
    {
        if (surface != OverlaySurface.Settings || (!DragHeader.IsMouseOver && !PanelFrame.IsMouseOver))
            return;
        var pointer = Forms.Cursor.Position;
        dragOffset = new System.Drawing.Point(pointer.X - panelBounds.Left, pointer.Y - panelBounds.Top);
        dragging = CaptureMouse();
        e.Handled = dragging;
    }

    private void MoveDrag(object sender, MouseEventArgs e)
    {
        if (!dragging || !TryGameBounds(out var bounds))
            return;
        PlaceOverlay(bounds);
        e.Handled = true;
    }

    private void FinishDrag(object sender, MouseButtonEventArgs e)
    {
        if (!dragging)
            return;
        e.Handled = true;
        SaveDragPosition();
    }

    private void OnLostDragCapture(object sender, MouseEventArgs e)
    {
        if (dragging && Mouse.Captured != this)
            SaveDragPosition();
    }

    private void SaveDragPosition()
    {
        CancelDrag();
        if (TryGameBounds(out var bounds))
        {
            offsets = OverlayOffset.FromPanel(bounds, panelBounds);
            Save("position.json", offsets);
        }
        FollowGame();
    }

    private void CancelDrag()
    {
        dragging = false;
        if (IsMouseCaptured)
            ReleaseMouseCapture();
    }

    private nint WindowMessage(nint handle, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeWindow.HotkeyMessage && (wParam == NativeWindow.PanelHotkey || wParam == NativeWindow.SettingsHotkey))
        {
            FollowGame();
            if (wParam == NativeWindow.PanelHotkey)
                session.TogglePanel();
            else
                session.ToggleSettings();
            FollowGame();
            handled = true;
        }
        return 0;
    }

    private T? Read<T>(string file) where T : class
    {
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(storage, file))); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private void Save<T>(string file, T value)
    {
        try
        {
            Directory.CreateDirectory(storage);
            var path = Path.Combine(storage, file);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(value));
            File.Move(path + ".tmp", path, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    protected override void OnClosed(EventArgs e)
    {
        CloseCard();
        launcher?.Close();
        wakeTimer.Stop();
        pendingFollow?.Abort();
        if (volumeSave.IsEnabled) SaveOptions();
        pendingWrites.GetAwaiter().GetResult();
        lifetime.Cancel();
        lifetime.Dispose();
        if (foregroundHook != 0)
            NativeWindow.Unwatch(foregroundHook);
        gameFocused = false;
        UpdateShortcuts();
        source?.RemoveHook(WindowMessage);
        hwnd = 0;
        tray.Visible = false;
        tray.ContextMenuStrip?.Dispose();
        tray.Dispose();
        trayIcon?.Dispose();
        base.OnClosed(e);
    }

    internal sealed record Appearance(OverlayTheme Theme, int Background, bool Compact = false, bool Turkish = false,
        OverlayLayout Layout = OverlayLayout.Obsidian, OverlayDensity? Density = null, int Scale = 100)
    {
        internal static Appearance Default { get; } = new(OverlayTheme.LayoutDefault, 85);
    }

    private sealed record LegacySchedule(LegacyStart[]? WorldBoss, LegacyStart[]? Legion);
    private sealed record LegacyStart(DateTimeOffset Start, string? Boss);

    private sealed class FeedPoll(EventKind kind, Func<CancellationToken, Task<bool>> update, Func<DateTimeOffset, DateTimeOffset> expires)
    {
        internal EventKind Kind { get; } = kind;
        internal bool Enabled { get; set; } = true;
        internal Func<CancellationToken, Task<bool>> Update { get; } = update;
        internal Func<DateTimeOffset, DateTimeOffset> Expires { get; } = expires;
        internal DateTimeOffset NextPoll { get; set; }
        internal bool Busy { get; set; }
        internal bool Succeeded { get; set; }
        internal int Failures { get; set; }
        internal bool Failed => Failures > 0;
    }
}
