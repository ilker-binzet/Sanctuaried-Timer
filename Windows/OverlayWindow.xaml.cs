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
    private DateTimeOffset lastDraw;
    private DateTimeOffset refreshScheduleAt;
    private DateTimeOffset refreshRegionAt;
    private EventSchedule? schedule;
    private Position offsets = new(21, 36);
    private bool scheduleFailed;
    private bool gettingSchedule;
    private bool gettingRegion;
    private bool editing;
    private bool dragging;
    private bool desktop;
    private bool editShortcut;

    public OverlayWindow()
    {
        InitializeComponent();
        offsets = Read<Position>("position.json") ?? offsets;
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
        editItem = new Forms.ToolStripMenuItem("Panelin kilidini aç", null, (_, _) => ToggleEdit());
        menu.Items.Add(desktopItem);
        menu.Items.Add(editItem);
        menu.Items.Add("Konumu sıfırla", null, (_, _) =>
        {
            offsets = new Position(21, 36);
            Save("position.json", offsets);
            FollowGame();
        });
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
            if (regionObservations.Find(item => item.Start == observed.Start) != observed)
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
        var (current, next) = EventClock.BaseHelltide(schedule, now);
        HelltideRegion.Text = EventClock.RegionLabel(current, regionObservations);
        NextHelltideRegion.Text = "Sıradaki  " + EventClock.RegionLabel(next, regionObservations);
        HelltideTime.Text = EventClock.Countdown(next.Start, now);
        var boss = EventClock.Next(schedule?.WorldBoss, now);
        var legion = EventClock.Next(schedule?.Legion, now);
        BossTime.Text = boss is null ? "—" : EventClock.Countdown(boss.Start, now);
        BossDetail.Text = boss?.Boss ?? (boss is null ? "Takvim bekleniyor" : "Sonraki etkinlik");
        LegionTime.Text = legion is null ? "—" : EventClock.Countdown(legion.Start, now);
        LegionDetail.Text = legion is null ? "Takvim bekleniyor" : "Sonraki etkinlik";
        Status.Text = editing ? "Taşımak için başlığı sürükleyin" :
            schedule is null ? (scheduleFailed ? "Takvim alınamadı" : "Takvim yükleniyor") :
            !schedule.Covers(now) ? "Takvim güncellenemedi" :
            scheduleFailed ? "Son alınan takvim" : $"Helltides.com · {schedule.FetchedAt.ToLocalTime():HH:mm}";
        LockLabel.Text = editing ? "Taşıma açık" : "Kilitli";
        Shortcut.Text = editShortcut ? "CTRL + SHIFT + F8" : "Görev çubuğu menüsü";
        Shortcut.ToolTip = "Paneli taşıma veya fare tıklamalarına kapatma";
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
        NativeWindow.GetWindowRect(hwnd, out var window);
        var width = window.Right - window.Left;
        var height = window.Bottom - window.Top;
        var bounds = GetAnchorBounds(inGame || editing);
        var x = Clamp(bounds.Right - width - offsets.Right, bounds.Left, bounds.Right - width);
        var y = Clamp(bounds.Bottom - height - offsets.Bottom, bounds.Top, bounds.Bottom - height);
        if (window.Left != x || window.Top != y)
            NativeWindow.Place(hwnd, x, y);
        Opacity = 1;
    }

    private NativeWindow.Rect GetAnchorBounds(bool useGame)
    {
        if (useGame && lastGame != 0)
        {
            var bounds = NativeWindow.ClientBounds(lastGame);
            if (bounds.Right > bounds.Left && bounds.Bottom > bounds.Top && bounds.Left > -32000 && bounds.Top > -32000)
                return bounds;
        }
        var screen = Forms.Screen.FromHandle(hwnd).WorkingArea;
        return new NativeWindow.Rect(screen.Left, screen.Top, screen.Right, screen.Bottom);
    }

    private static int Clamp(int value, int min, int max) => Math.Clamp(value, min, Math.Max(min, max));

    private void ToggleEdit()
    {
        editing = !editing;
        NativeWindow.ClickThrough(hwnd, !editing);
        editItem.Text = editing ? "Paneli kilitle" : "Panelin kilidini aç";
        Draw(DateTimeOffset.UtcNow);
        FollowGame();
    }

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (!editing)
            return;
        e.Handled = true;
        dragging = true;
        var bounds = GetAnchorBounds(!desktop || NativeWindow.GetForegroundWindow() == lastGame);
        try { DragMove(); }
        catch (InvalidOperationException) { }
        finally { dragging = false; }
        if (NativeWindow.GetWindowRect(hwnd, out var window))
        {
            offsets = new Position(Math.Max(0, bounds.Right - window.Right), Math.Max(0, bounds.Bottom - window.Bottom));
            Save("position.json", offsets);
        }
    }

    private nint WindowMessage(nint handle, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeWindow.HotkeyMessage && wParam == 1)
        {
            ToggleEdit();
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

    private sealed record Position(int Right, int Bottom);
}
