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
    private readonly string storage = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SanctuaryTimers");
    private HwndSource? source;
    private nint hwnd;
    private nint lastForeground;
    private uint lastForegroundProcess;
    private nint lastGame;
    private uint gameProcess;
    private nint foregroundHook;
    private nint gameWindowHook;
    private uint watchedProcess;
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

    private bool ShowsCountdowns => surface is OverlaySurface.Panel or OverlaySurface.Settings;
    private bool NeedsWindowFallback => foregroundHook == 0 || (surface != OverlaySurface.Hidden && gameWindowHook == 0);

    public OverlayWindow()
    {
        InitializeComponent();
        offsets = Read<OverlayOffset>("position.json") ?? offsets;
        appearance = Read<Appearance>("appearance.json") ?? appearance;
        if (!Enum.IsDefined(appearance.Theme))
            appearance = appearance with { Theme = Appearance.Default.Theme };
        if (appearance.Background is not (85 or 94 or 100))
            appearance = appearance with { Background = Appearance.Default.Background };
        if (!Enum.IsDefined(appearance.Layout))
            appearance = appearance with { Layout = OverlayLayout.Classic };
        if (appearance.Density is null && appearance.Theme == OverlayTheme.Charcoal)
            appearance = appearance with { Theme = OverlayTheme.LayoutDefault };
        if (!appearance.Density.HasValue || !Enum.IsDefined(appearance.Density.Value))
            appearance = appearance with { Density = appearance.Compact ? OverlayDensity.Compact : OverlayDensity.Standard };
        appearance = appearance with { Scale = Math.Clamp(appearance.Scale, 70, 125) };
        ApplyAppearance();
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

        feeds =
        [
            new(async token => worldBoss = await ReadAndCacheFeedAsync(
                "world-boss.json", worldBoss, HelltidesFeed.FetchWorldBossAsync, token)),
            new(async token => legion = await ReadAndCacheFeedAsync(
                "legion.json", legion, HelltidesFeed.FetchLegionAsync, token)),
            new(UpdateHelltideAsync)
        ];

        var menu = new Forms.ContextMenuStrip();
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
            Visible = true
        };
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
        foreach (var key in new[] { "AppTitle", "MoveHint", "NextPrefix", "WorldBoss", "Legion", "SpawnsIn", "StartsIn", "ShowPanel",
            "Settings", "Done", "Layout", "Density", "Theme", "Background", "Scale", "DecreaseScale",
            "IncreaseScale", "ResetPosition" })
            Resources[key] = T(key);
        Title = tray.Text = T("AppTitle");
        ApplyAppearance();
        RefreshShortcutLabels();
        detailsDirty = true;
        if (ShowsCountdowns)
            Draw(DateTimeOffset.UtcNow);
    }

    private void UpdateAppearance(Appearance value)
    {
        appearance = value;
        ApplyAppearance();
        detailsDirty = true;
        Save("appearance.json", value);
        FollowGame();
    }

    private void ApplyAppearance()
    {
        var palette = OverlayPalette.For(appearance.Theme, appearance.Layout);
        var alpha = (byte)Math.Round(255 * appearance.Background / 100.0);
        Resources["PanelSurface"] = Brush(palette.Surface, alpha);
        Resources["PanelText"] = Brush(palette.Text);
        Resources["PanelMuted"] = Brush(palette.Muted);
        Resources["PanelEdge"] = Brush(palette.Edge);
        Resources["PanelAccent"] = Brush(palette.Accent);
        Resources["PanelHeaderSurface"] = Brush(palette.Raised, 175);
        Resources["IconSurface"] = Brush(palette.Accent, 29);
        Resources["PanelCard"] = Brush(palette.Raised, 200);
        Resources["HintHalo"] = Brush(palette.Accent, 18);
        Resources["HintGlow"] = Brush(palette.Accent, 36);
        Resources["HintSurface"] = Brush(palette.Surface);

        var density = appearance.Density ?? OverlayDensity.Standard;
        var (width, title, detail, clock, clockWidth, paddingX, paddingY, iconSize) = density switch
        {
            OverlayDensity.Minimal => (252, 11.0, 10.0, 16.0, 64, 6, 2, 20.0),
            OverlayDensity.Compact => (310, 12.0, 11.0, 19.0, 77, 9, 5, 25.0),
            _ => (340, 14.0, 12.0, 23.0, 94, 11, 7, 29.0)
        };
        Resources["PanelTitleSize"] = title;
        Resources["PanelDetailSize"] = detail;
        Resources["PanelClockSize"] = clock;
        Resources["PanelClockWidth"] = new GridLength(clockWidth);
        Resources["EventIconSize"] = iconSize;
        PanelFrame.Width = width;
        PanelScale.ScaleX = PanelScale.ScaleY = appearance.Scale / 100.0;
        PanelHeader.MinHeight = density == OverlayDensity.Standard ? 36 : 27;
        PanelHeader.Visibility = density == OverlayDensity.Minimal ? Visibility.Collapsed : Visibility.Visible;
        var cards = appearance.Layout == OverlayLayout.Eggplant;
        var inset = density == OverlayDensity.Minimal ? 3 : 6;
        var space = density == OverlayDensity.Minimal ? 1 : 3;
        foreach (var row in new[] { HelltideRow, BossRow, LegionRow })
        {
            row.Padding = new Thickness(paddingX, paddingY, paddingX, paddingY);
            row.Margin = cards ? new Thickness(inset, space, inset, space) : default;
            row.BorderThickness = cards ? new Thickness(1) : new Thickness(0, 0, 0, row == LegionRow ? 0 : 1);
            row.CornerRadius = new CornerRadius(cards ? 5 : 0);
            row.Background = cards ? (Media.Brush)Resources["PanelCard"] : Media.Brushes.Transparent;
        }
        LayoutOption.Content = T(appearance.Layout.ToString());
        DensityOption.Content = T(density.ToString());
        ThemeOption.Content = T(appearance.Theme.ToString());
        BackgroundOption.Content = $"{appearance.Background}%";
        ScaleValue.Text = $"{appearance.Scale}%";
        DecreaseScaleButton.IsEnabled = appearance.Scale > 70;
        IncreaseScaleButton.IsEnabled = appearance.Scale < 125;
    }

    private void CycleLayout(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Layout = Next(appearance.Layout) });

    private void CycleDensity(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Density = Next(appearance.Density ?? OverlayDensity.Standard) });

    private void CycleTheme(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Theme = Next(appearance.Theme) });

    private void CycleBackground(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Background = appearance.Background switch { 85 => 94, 94 => 100, _ => 85 } });

    private void DecreaseScale(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Scale = Math.Max(70, appearance.Scale - 5) });

    private void IncreaseScale(object sender, RoutedEventArgs e) =>
        UpdateAppearance(appearance with { Scale = Math.Min(125, appearance.Scale + 5) });

    private static TEnum Next<TEnum>(TEnum current) where TEnum : struct, Enum
    {
        var values = Enum.GetValues<TEnum>();
        return values[(Array.IndexOf(values, current) + 1) % values.Length];
    }

    private void ResetPosition(object sender, RoutedEventArgs e)
    {
        offsets = OverlayOffset.Default;
        Save("position.json", offsets);
        FollowGame();
    }

    private void CloseSettings(object sender, RoutedEventArgs e)
    {
        session.CloseSettings();
        FollowGame();
    }

    private static Media.SolidColorBrush Brush(string hex, byte alpha = 255)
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
        hwnd = new WindowInteropHelper(this).Handle;
        source = HwndSource.FromHwnd(hwnd);
        source?.AddHook(WindowMessage);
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
        else if (hook == gameWindowHook && window == lastGame && NativeWindow.IsWindowChange(eventType, objectId, childId))
            QueueFollow(DispatcherPriority.Background);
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
        if (NeedsWindowFallback)
            FollowGame();
        else
            UpdateActivity(DateTimeOffset.UtcNow);
    }

    private void UpdateActivity(DateTimeOffset now)
    {
        if (hwnd == 0)
            return;
        if (ShowsCountdowns)
        {
            foreach (var feed in feeds)
                if (!feed.Busy && now >= feed.NextPoll)
                    _ = RefreshAsync(feed);

            if (detailsDirty || now.ToUnixTimeSeconds() != lastDraw.ToUnixTimeSeconds())
                Draw(now);
        }

        if (session.NextWake(surface, now, NeedsWindowFallback) is { } delay)
        {
            // Calculate the delay after updating the text so work doesn't shift the next tick.
            var elapsed = Math.Max(0, (DateTimeOffset.UtcNow - now).TotalMilliseconds);
            wakeTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, Math.Ceiling(delay.TotalMilliseconds - elapsed)));
            wakeTimer.Start();
        }
        else
            wakeTimer.Stop();
    }

    private async Task RefreshAsync(FeedPoll feed)
    {
        feed.Busy = true;
        try
        {
            await feed.Update(lifetime.Token);
            feed.Failed = false;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException
            or InvalidDataException or JsonException)
        {
            feed.Failed = true;
        }
        finally
        {
            feed.NextPoll = DateTimeOffset.UtcNow.AddMinutes(feed.Failed ? 2 : 1);
            feed.Busy = false;
            detailsDirty = true;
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

    private async Task UpdateHelltideAsync(CancellationToken cancellation)
    {
        var history = regionObservations;
        regionObservations = await ReadAndCacheFeedAsync("regions.json", history, async token =>
        {
            var observed = await HelltidesFeed.FetchHelltideAsync(token).ConfigureAwait(false);
            var previous = Array.Find(history, item => item.Start == observed.Start);
            observed = observed with { End = observed.End ?? previous?.End, Region = observed.Region ?? previous?.Region };
            if (previous == observed)
                return history;
            var cutoff = DateTimeOffset.UtcNow.AddHours(-8);
            return [.. history.Where(item => item.Start != observed.Start && item.Start >= cutoff), observed];
        }, cancellation);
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
        SetText(HelltideTime, EventClock.Countdown(displayedHelltide.CountdownTarget, now));
        SetText(BossTime, EventClock.Countdown(displayedBoss.Start, now));
        SetText(LegionTime, EventClock.Countdown(displayedLegion.Start, now));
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

        var current = EventClock.RegionAt(helltide.Start, regionObservations, allowForecast: false).Name;
        var upcoming = EventClock.RegionAt(helltide.NextStart, regionObservations, allowForecast: true).Name;
        LiveBadge.Visibility = helltide.IsActive && (helltide.EndReported || current is not null)
            ? Visibility.Visible : Visibility.Collapsed;
        SetText(HelltideTitle, T(helltide.IsActive && current is not null ? "HelltideIn" : "Helltide"));
        SetOptionalText(HelltideRegion, helltide.IsActive ? current : null);
        var nextHelltideTime = LocalTime(helltide.NextStart);
        NextHelltideValue.Text = upcoming ?? nextHelltideTime;
        NextHelltideStart.Text = upcoming is null ? string.Empty : $" · {nextHelltideTime}";
        SetText(HelltideCountdownLabel, T(helltide.IsActive ? "EndsIn" : "StartsIn"));
        SetOptionalText(HelltideCaption, helltide.IsActive && helltide.EndReported
            ? string.Format(T("ClosesAt"), LocalTime(helltide.End)) : null);
        SetOptionalText(BossDetail, boss.Name is { } name && boss.Region is { } region && appearance.Density != OverlayDensity.Minimal
            ? $"{region} · {name}" : boss.Region ?? boss.Name);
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
        gameFocused = (foreground == lastGame ||
            surface == OverlaySurface.Settings && NativeWindow.OwnsWindow(hwnd, foreground))
            && TryGameBounds(out bounds);
        UpdateShortcuts();
        var now = DateTimeOffset.UtcNow;
        var next = session.Update(gameFocused ? gameProcess : null, panelShortcut is not null);
        SetSurface(next, foreground, now);
        UpdateGameWatch(next == OverlaySurface.Hidden ? 0 : gameProcess);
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
            SettingsPanel.MaxHeight = available.Height;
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

    private void UpdateGameWatch(uint process)
    {
        if (watchedProcess == process)
            return;
        if (gameWindowHook != 0)
            NativeWindow.Unwatch(gameWindowHook);
        watchedProcess = process;
        gameWindowHook = process != 0 && windowEventCallback is { } callback
            ? NativeWindow.WatchGameWindow(process, callback) : 0;
    }

    private void SetSurface(OverlaySurface next, nint foreground, DateTimeOffset now)
    {
        if (next == surface && (next != OverlaySurface.Hidden || !IsVisible))
            return;
        if (surface == OverlaySurface.Settings && next != OverlaySurface.Settings)
        {
            CancelDrag();
            if (gameFocused && NativeWindow.OwnsWindow(hwnd, foreground))
                NativeWindow.SetForegroundWindow(lastGame);
        }
        surface = next;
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
            ? T("SettingsInTray") : string.Format(T("SettingsShortcut"), settingsShortcut);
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
        wakeTimer.Stop();
        pendingFollow?.Abort();
        lifetime.Cancel();
        lifetime.Dispose();
        if (foregroundHook != 0)
            NativeWindow.Unwatch(foregroundHook);
        UpdateGameWatch(0);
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

    private sealed record Appearance(OverlayTheme Theme, int Background, bool Compact = false, bool Turkish = false,
        OverlayLayout Layout = OverlayLayout.Classic, OverlayDensity? Density = null, int Scale = 100)
    {
        internal static Appearance Default { get; } = new(OverlayTheme.LayoutDefault, 94);
    }

    private sealed record LegacySchedule(LegacyStart[]? WorldBoss, LegacyStart[]? Legion);
    private sealed record LegacyStart(DateTimeOffset Start, string? Boss);

    private sealed class FeedPoll(Func<CancellationToken, Task> update)
    {
        internal Func<CancellationToken, Task> Update { get; } = update;
        internal DateTimeOffset NextPoll { get; set; }
        internal bool Busy { get; set; }
        internal bool Failed { get; set; }
    }
}
