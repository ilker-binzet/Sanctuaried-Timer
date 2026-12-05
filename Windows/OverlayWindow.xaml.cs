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
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Media = System.Windows.Media;

namespace SanctuaryTimers;

public partial class OverlayWindow : Window
{
    private readonly DispatcherTimer ticker = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private readonly CancellationTokenSource lifetime = new();
    private readonly List<HelltideObservation> regionObservations = [];
    private readonly List<(Forms.ToolStripItem Item, string Key)> menuLabels = [];
    private readonly FeedPoll[] feeds;
    private readonly Forms.NotifyIcon tray;
    private readonly Icon? trayIcon;
    private readonly Forms.ToolStripMenuItem desktopItem;
    private readonly Forms.ToolStripMenuItem editItem;
    private readonly string storage = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SanctuaryTimers");
    private HwndSource? source;
    private nint hwnd;
    private nint lastForeground;
    private nint lastGame;
    private nint restoreFocus;
    private System.Drawing.Point dragOffset;
    private DateTimeOffset lastDraw;
    private RecurringObservation? worldBoss;
    private RecurringObservation? legion;
    private Position offsets = Position.Default;
    private Appearance appearance = Appearance.Default;
    private bool editing;
    private bool dragging;
    private bool moveWithinGame;
    private bool desktop;
    private bool editShortcut;

    public OverlayWindow()
    {
        InitializeComponent();
        offsets = Read<Position>("position.json") ?? offsets;
        appearance = Read<Appearance>("appearance.json") ?? appearance;
        if (!Enum.IsDefined(appearance.Theme))
            appearance = appearance with { Theme = Appearance.Default.Theme };
        if (appearance.Background is not (85 or 94 or 100))
            appearance = appearance with { Background = Appearance.Default.Background };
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
        if (Read<HelltideObservation[]>("regions.json") is { } cachedRegions)
            regionObservations.AddRange(cachedRegions);

        feeds =
        [
            new(async token =>
            {
                worldBoss = await HelltidesFeed.FetchWorldBossAsync(token);
                Save("world-boss.json", worldBoss);
            }),
            new(async token =>
            {
                legion = await HelltidesFeed.FetchLegionAsync(token);
                Save("legion.json", legion);
            }),
            new(UpdateHelltideAsync)
        ];

        var menu = new Forms.ContextMenuStrip();
        desktopItem = MenuItem("OnDesktop", (_, _) =>
        {
            desktop = !desktop;
            desktopItem!.Checked = desktop;
            FollowGame();
        });
        editItem = new Forms.ToolStripMenuItem(null, null, (_, _) => SetEditing(!editing));
        menu.Items.Add(desktopItem);
        menu.Items.Add(editItem);
        menu.Items.Add(MenuItem("ResetPosition", (_, _) =>
        {
            offsets = Position.Default with { Display = offsets.Display };
            Save("position.json", offsets);
            FollowGame();
        }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(AppearanceMenu("Theme",
            [("Charcoal", OverlayTheme.Charcoal), ("Ember", OverlayTheme.Ember), ("Night", OverlayTheme.Night)],
            () => appearance.Theme, theme => UpdateAppearance(appearance with { Theme = theme })));
        menu.Items.Add(AppearanceMenu("Background",
            [("85%", 85), ("94%", 94), ("100%", 100)],
            () => appearance.Background, alpha => UpdateAppearance(appearance with { Background = alpha })));
        var compactItem = MenuItem("Compact");
        compactItem.CheckOnClick = true;
        compactItem.Checked = appearance.Compact;
        compactItem.CheckedChanged += (_, _) => UpdateAppearance(appearance with { Compact = compactItem.Checked });
        menu.Items.Add(compactItem);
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
            Tick();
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
        tray.DoubleClick += (_, _) =>
        {
            desktop = !desktop;
            desktopItem.Checked = desktop;
            FollowGame();
        };

        ApplyLanguage();
        Loaded += OnLoaded;
        ticker.Tick += (_, _) => Tick();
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
        foreach (var key in new[] { "AppTitle", "MoveHint", "Helltide", "WorldBoss", "Legion" })
            Resources[key] = T(key);
        Title = tray.Text = T("AppTitle");
        editItem.Text = T(editing ? "FinishMoving" : "MoveOverlay");
        Draw(DateTimeOffset.UtcNow);
    }

    private void UpdateAppearance(Appearance value)
    {
        appearance = value;
        ApplyAppearance();
        Save("appearance.json", value);
        FollowGame();
    }

    private void ApplyAppearance()
    {
        var palette = OverlayPalette.For(appearance.Theme);
        Resources["PanelSurface"] = Brush(palette.Surface, (byte)Math.Round(255 * appearance.Background / 100.0));
        Resources["PanelText"] = Brush(palette.Text);
        Resources["PanelMuted"] = Brush(palette.Muted);
        Resources["PanelEdge"] = Brush(palette.Edge);
        Resources["PanelAccent"] = Brush(palette.Accent);

        var compact = appearance.Compact;
        Width = compact ? 322 : 340;
        HeaderRow.Height = new GridLength(compact ? 34 : 40);
        HelltideRow.Height = new GridLength(compact ? 63 : 72);
        BossRow.Height = new GridLength(compact ? 42 : 49);
        LegionRow.Height = new GridLength(compact ? 34 : 42);
        SourceRow.Height = new GridLength(compact ? 26 : 29);
        Height = compact ? 201 : 234;
        var caption = compact ? Visibility.Collapsed : Visibility.Visible;
        HelltideCaption.Visibility = BossCaption.Visibility = LegionCaption.Visibility = caption;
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
        editShortcut = NativeWindow.RegisterEdit(hwnd);
        NativeWindow.ClickThrough(hwnd, true);
        Tick();
        ticker.Start();
        tray.ShowBalloonTip(3500, T("AppTitle"), T("StartupHint"), Forms.ToolTipIcon.Info);
    }

    private void Tick()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var feed in feeds)
            if (!feed.Busy && now >= feed.NextPoll)
                _ = RefreshAsync(feed);
        if (now.ToUnixTimeSeconds() != lastDraw.ToUnixTimeSeconds())
            Draw(now);
        FollowGame();
    }

    private async Task RefreshAsync(FeedPoll feed)
    {
        feed.Busy = true;
        try
        {
            await feed.Update(lifetime.Token);
            feed.LastSuccess = DateTimeOffset.UtcNow;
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
        }
    }

    private async Task UpdateHelltideAsync(CancellationToken cancellation)
    {
        var observed = await HelltidesFeed.FetchHelltideAsync(cancellation);
        var previous = regionObservations.Find(item => item.Start == observed.Start);
        observed = observed with { End = observed.End ?? previous?.End, Region = observed.Region ?? previous?.Region };
        if (previous == observed)
            return;
        regionObservations.RemoveAll(item => item.Start == observed.Start ||
            item.Start < DateTimeOffset.UtcNow.AddHours(-8));
        regionObservations.Add(observed);
        Save("regions.json", regionObservations.ToArray());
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
        lastDraw = now;
        var helltide = EventClock.BaseHelltideWindow(regionObservations, now);
        HelltideRegion.Text = helltide.IsActive
            ? RegionText(EventClock.RegionAt(helltide.Start, regionObservations, allowForecast: false))
            : T(helltide.EndReported ? "Changeover" : "EstimatedChangeover");
        NextHelltideRegion.Text = string.Format(T("NextRegion"),
            RegionText(EventClock.RegionAt(helltide.NextStart, regionObservations, allowForecast: true)));
        HelltideTime.Text = EventClock.Countdown(helltide.CountdownTarget, now);
        HelltideCaption.Text = helltide.IsActive
            ? T(helltide.EndReported ? "EndsIn" : "EstimatedEnd")
            : T("StartsIn");
        var boss = EventClock.NextRecurring(RecurringActivity.WorldBoss, worldBoss, now);
        var gathering = EventClock.NextRecurring(RecurringActivity.Legion, legion, now);
        BossTime.Text = EventClock.Countdown(boss.Start, now);
        BossDetail.Text = boss.Name ?? T(boss.Calculated ? "Calculated" : "NextSpawn");
        BossCaption.Text = T("StartsIn");
        LegionTime.Text = EventClock.Countdown(gathering.Start, now);
        LegionCaption.Text = T(gathering.Calculated ? "Calculated" : "StartsIn");
        Status.Text = editing ? T("DropHint") : FeedStatus(boss.Calculated || gathering.Calculated);
        DragHint.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
    }

    private string RegionText(RegionEstimate region) => region.Source switch
    {
        RegionSource.Feed => string.Format(T("RegionFeed"), region.Name),
        RegionSource.Forecast => string.Format(T("RegionForecast"), region.Name),
        _ => T("RegionUnknown")
    };

    private string FeedStatus(bool calculated)
    {
        if (feeds.All(feed => feed.LastSuccess is null && !feed.Failed))
            return T("Connecting");
        var live = feeds.Count(feed => !feed.Failed && feed.LastSuccess is not null);
        return live switch
        {
            0 => T("Offline"),
            3 when !calculated => string.Format(T("SourceBadge"), $"{feeds.Max(feed => feed.LastSuccess)!.Value.ToLocalTime():HH:mm}"),
            _ => string.Format(T("Partial"), live)
        };
    }

    private void FollowGame()
    {
        if (dragging || hwnd == 0)
            return;

        var foreground = NativeWindow.GetForegroundWindow();
        if (foreground != lastForeground)
        {
            lastForeground = foreground;
            if (NativeWindow.IsDiabloWindow(foreground))
                lastGame = foreground;
        }

        var inGame = lastGame != 0 && foreground == lastGame;
        if (!inGame && !desktop && !editing)
        {
            if (IsVisible)
                Hide();
            return;
        }

        if (!IsVisible)
        {
            Show();
            NativeWindow.ClickThrough(hwnd, !editing);
        }
        if (!NativeWindow.GetWindowRect(hwnd, out var window))
            return;
        var width = window.Right - window.Left;
        var height = window.Bottom - window.Top;
        var bounds = (inGame || editing && moveWithinGame) && TryGameBounds(out var game)
            ? game : DesktopBounds(DesktopScreen());
        var x = Clamp(bounds.Right - width - offsets.Right, bounds.Left, bounds.Right - width);
        var y = Clamp(bounds.Bottom - height - offsets.Bottom, bounds.Top, bounds.Bottom - height);
        if (window.Left != x || window.Top != y)
            NativeWindow.Place(hwnd, x, y);
        Opacity = 1;
    }

    private bool TryGameBounds(out NativeWindow.Rect bounds)
    {
        bounds = lastGame == 0 ? default : NativeWindow.ClientBounds(lastGame);
        return bounds.Right > bounds.Left && bounds.Bottom > bounds.Top && bounds.Left > -32000 && bounds.Top > -32000;
    }

    private Forms.Screen DesktopScreen() =>
        Forms.Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName == offsets.Display)
        ?? Forms.Screen.FromHandle(hwnd);

    private static NativeWindow.Rect DesktopBounds(Forms.Screen display)
    {
        var area = display.WorkingArea;
        return new NativeWindow.Rect(area.Left, area.Top, area.Right, area.Bottom);
    }

    private static int Clamp(int value, int min, int max) => Math.Clamp(value, min, Math.Max(min, max));

    private void SetEditing(bool enabled)
    {
        if (enabled)
        {
            restoreFocus = NativeWindow.GetForegroundWindow();
            moveWithinGame = (!desktop || restoreFocus == lastGame) && TryGameBounds(out _);
        }

        editing = enabled;
        if (!enabled && dragging)
        {
            dragging = false;
            ReleaseMouseCapture();
        }
        NativeWindow.ClickThrough(hwnd, !editing);
        Cursor = editing ? Cursors.SizeAll : null;
        editItem.Text = T(editing ? "FinishMoving" : "MoveOverlay");
        if (!enabled && restoreFocus != 0 && NativeWindow.GetForegroundWindow() == hwnd)
            NativeWindow.SetForegroundWindow(restoreFocus);
        Draw(DateTimeOffset.UtcNow);
        FollowGame();
    }

    private void StartDrag(object sender, MouseButtonEventArgs e)
    {
        if (!editing || !NativeWindow.GetWindowRect(hwnd, out var window))
            return;
        var pointer = Forms.Cursor.Position;
        dragOffset = new System.Drawing.Point(pointer.X - window.Left, pointer.Y - window.Top);
        dragging = CaptureMouse();
        e.Handled = dragging;
    }

    private void MoveDrag(object sender, MouseEventArgs e)
    {
        if (!dragging)
            return;
        var pointer = Forms.Cursor.Position;
        NativeWindow.Place(hwnd, pointer.X - dragOffset.X, pointer.Y - dragOffset.Y);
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
        dragging = false;
        if (IsMouseCaptured)
            ReleaseMouseCapture();
        if (NativeWindow.GetWindowRect(hwnd, out var window))
        {
            var display = Forms.Screen.FromPoint(Forms.Cursor.Position);
            var useGame = TryGameBounds(out var game) && moveWithinGame;
            var bounds = useGame ? game : DesktopBounds(display);
            offsets = new Position(Math.Max(0, bounds.Right - window.Right),
                Math.Max(0, bounds.Bottom - window.Bottom), useGame ? offsets.Display : display.DeviceName);
            Save("position.json", offsets);
        }
        SetEditing(false);
    }

    private nint WindowMessage(nint handle, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeWindow.HotkeyMessage && wParam == 1)
        {
            SetEditing(!editing);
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
        ticker.Stop();
        lifetime.Cancel();
        lifetime.Dispose();
        if (editShortcut)
            NativeWindow.UnregisterEdit(hwnd);
        source?.RemoveHook(WindowMessage);
        tray.Visible = false;
        tray.ContextMenuStrip?.Dispose();
        tray.Dispose();
        trayIcon?.Dispose();
        base.OnClosed(e);
    }

    private sealed record Position(int Right, int Bottom, string? Display = null)
    {
        internal static Position Default { get; } = new(21, 36);
    }

    private sealed record Appearance(OverlayTheme Theme, int Background, bool Compact, bool Turkish = false)
    {
        internal static Appearance Default { get; } = new(OverlayTheme.Charcoal, 94, false);
    }

    private sealed record LegacySchedule(LegacyStart[]? WorldBoss, LegacyStart[]? Legion);
    private sealed record LegacyStart(DateTimeOffset Start, string? Boss);

    private sealed class FeedPoll(Func<CancellationToken, Task> update)
    {
        internal Func<CancellationToken, Task> Update { get; } = update;
        internal DateTimeOffset NextPoll { get; set; }
        internal DateTimeOffset? LastSuccess { get; set; }
        internal bool Busy { get; set; }
        internal bool Failed { get; set; }
    }
}
