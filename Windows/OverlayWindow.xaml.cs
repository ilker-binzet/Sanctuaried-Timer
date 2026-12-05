using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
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
    private readonly List<ScheduledEvent> regionObservations = [];
    private readonly Forms.NotifyIcon tray;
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
    private DateTimeOffset refreshScheduleAt;
    private DateTimeOffset refreshRegionAt;
    private EventSchedule? schedule;
    private Position offsets = Position.Default;
    private Appearance appearance = Appearance.Default;
    private bool scheduleFailed;
    private bool gettingSchedule;
    private bool gettingRegion;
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
        schedule = Read<EventSchedule>("schedule.json");
        if (Read<ScheduledEvent[]>("regions.json") is { } cachedRegions)
            regionObservations.AddRange(cachedRegions);

        var menu = new Forms.ContextMenuStrip();
        desktopItem = new Forms.ToolStripMenuItem("Paneli masaüstünde göster", null, (_, _) =>
        {
            desktop = !desktop;
            desktopItem!.Checked = desktop;
            FollowGame();
        });
        editItem = new Forms.ToolStripMenuItem("Paneli taşı", null, (_, _) => SetEditing(!editing));
        menu.Items.Add(desktopItem);
        menu.Items.Add(editItem);
        menu.Items.Add("Konumu sıfırla", null, (_, _) =>
        {
            offsets = Position.Default with { Display = offsets.Display };
            Save("position.json", offsets);
            FollowGame();
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(AppearanceMenu("Tema",
            [("Kömür", OverlayTheme.Charcoal), ("Kor", OverlayTheme.Ember), ("Gece", OverlayTheme.Night)],
            () => appearance.Theme, theme => UpdateAppearance(appearance with { Theme = theme })));
        menu.Items.Add(AppearanceMenu("Arka plan",
            [("%85", 85), ("%94", 94), ("%100", 100)],
            () => appearance.Background, alpha => UpdateAppearance(appearance with { Background = alpha })));
        var compactItem = new Forms.ToolStripMenuItem("Kompakt görünüm")
        {
            CheckOnClick = true,
            Checked = appearance.Compact
        };
        compactItem.CheckedChanged += (_, _) => UpdateAppearance(appearance with { Compact = compactItem.Checked });
        menu.Items.Add(compactItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Veriyi yenile", null, (_, _) =>
        {
            refreshScheduleAt = refreshRegionAt = DateTimeOffset.MinValue;
            Tick();
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => Close());
        tray = new Forms.NotifyIcon
        {
            Icon = SystemIcons.Information,
            ContextMenuStrip = menu,
            Text = "Sanctuary Sayaçları",
            Visible = true
        };
        tray.DoubleClick += (_, _) =>
        {
            desktop = !desktop;
            desktopItem.Checked = desktop;
            FollowGame();
        };

        Loaded += OnLoaded;
        ticker.Tick += (_, _) => Tick();
    }

    private static Forms.ToolStripMenuItem AppearanceMenu<T>(string title, (string Name, T Value)[] options,
        Func<T> current, Action<T> change)
    {
        var menu = new Forms.ToolStripMenuItem(title);
        foreach (var (name, value) in options)
        {
            var item = new Forms.ToolStripMenuItem(name, null, (_, _) => change(value));
            menu.DropDownOpening += (_, _) => item.Checked = EqualityComparer<T>.Default.Equals(current(), value);
            menu.DropDownItems.Add(item);
        }
        return menu;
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
        tray.ShowBalloonTip(3500, "Sanctuary Sayaçları",
            "Diablo IV öne geldiğinde panel açılır. Masaüstünde göstermek için bu simgeye sağ tıklayın.",
            Forms.ToolTipIcon.Info);
    }

    private void Tick()
    {
        var now = DateTimeOffset.UtcNow;
        if (now >= refreshScheduleAt && !gettingSchedule)
            _ = RefreshScheduleAsync();
        if (now >= refreshRegionAt && !gettingRegion)
            _ = RefreshRegionAsync();
        if (now.ToUnixTimeSeconds() != lastDraw.ToUnixTimeSeconds())
            Draw(now);
        FollowGame();
    }

    private async Task RefreshScheduleAsync()
    {
        gettingSchedule = true;
        try
        {
            schedule = await HelltidesSchedule.FetchAsync(lifetime.Token);
            scheduleFailed = false;
            Save("schedule.json", schedule);
            refreshScheduleAt = DateTimeOffset.UtcNow.AddMinutes(5);
        }
        catch (Exception ex) when (IsFeedError(ex))
        {
            scheduleFailed = true;
            refreshScheduleAt = DateTimeOffset.UtcNow.AddMinutes(2);
        }
        finally { gettingSchedule = false; }
    }

    private async Task RefreshRegionAsync()
    {
        gettingRegion = true;
        try
        {
            var observed = await HelltidesSchedule.FetchRegionAsync(lifetime.Token);
            var previous = regionObservations.Find(item => item.Start == observed.Start);
            observed = observed with { End = observed.End ?? previous?.End };
            if (previous != observed)
            {
                regionObservations.RemoveAll(item => item.Start == observed.Start ||
                    item.Start < DateTimeOffset.UtcNow.AddHours(-8));
                regionObservations.Add(observed);
                Save("regions.json", regionObservations.ToArray());
            }
        }
        catch (Exception ex) when (IsFeedError(ex)) { }
        finally
        {
            refreshRegionAt = DateTimeOffset.UtcNow.AddMinutes(1);
            gettingRegion = false;
        }
    }

    private static bool IsFeedError(Exception ex) =>
        ex is HttpRequestException or OperationCanceledException or IOException or JsonException or RegexMatchTimeoutException;

    private void Draw(DateTimeOffset now)
    {
        lastDraw = now;
        var helltide = EventClock.BaseHelltideWindow(schedule, regionObservations, now);
        HelltideRegion.Text = helltide.IsActive
            ? EventClock.RegionLabel(helltide.Current, regionObservations)
            : helltide.EndReported ? "Bölge geçişi" : "Bölge geçişi · tahmin";
        NextHelltideRegion.Text = "Sıradaki  " + EventClock.RegionLabel(helltide.Next, regionObservations);
        HelltideTime.Text = EventClock.Countdown(helltide.CountdownTarget, now);
        HelltideCaption.Text = helltide.IsActive
            ? helltide.EndReported ? "Bitişe" : "Tahmini bitişe"
            : "Başlangıca";
        var boss = EventClock.Next(schedule?.WorldBoss, now);
        var legion = EventClock.Next(schedule?.Legion, now);
        BossTime.Text = boss is null ? "—" : EventClock.Countdown(boss.Start, now);
        BossDetail.Text = boss?.Boss ?? (boss is null ? "Takvim bekleniyor" : "Sonraki etkinlik");
        LegionTime.Text = legion is null ? "—" : EventClock.Countdown(legion.Start, now);
        Status.Text = editing ? "Bıraktığınızda panel kilitlenir" :
            schedule is null ? (scheduleFailed ? "Takvim alınamadı" : "Takvim yükleniyor") :
            !schedule.Covers(now) ? "Takvim güncellenemedi" :
            scheduleFailed ? "Son alınan takvim" : $"Helltides.com · {schedule.FetchedAt.ToLocalTime():HH:mm}";
        DragHint.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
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
        editItem.Text = editing ? "Taşımayı bitir" : "Paneli taşı";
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
        base.OnClosed(e);
    }

    private sealed record Position(int Right, int Bottom, string? Display = null)
    {
        internal static Position Default { get; } = new(21, 36);
    }

    private sealed record Appearance(OverlayTheme Theme, int Background, bool Compact)
    {
        internal static Appearance Default { get; } = new(OverlayTheme.Charcoal, 94, false);
    }
}
