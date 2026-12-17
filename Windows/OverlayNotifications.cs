using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace SanctuaryTimers;

public partial class OverlayWindow
{
    internal NotificationOptions Alerts { get; private set; } = new();
    internal EventNotice[] History { get; private set; } = [];
    private Task pendingWrites = Task.CompletedTask;
    private readonly DispatcherTimer volumeSave = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly Queue<EventNotice> pendingNotices = new();
    private readonly DispatcherTimer nextCard = new(DispatcherPriority.Background);
    private Window? popup;
    private bool preview;
    private DateTimeOffset lastCheck = DateTimeOffset.UtcNow;
    private DateTimeOffset nextEvaluation;
    private DateTimeOffset lastClosure;
    private RecurringObservation[] priorBoss = [];
    private RecurringObservation[] priorLegion = [];
    private bool runningInBackground;
    private DateTimeOffset nextGameCheck;

    private void InitializeAlerts()
    {
        volumeSave.Tick += (_, _) => SaveOptions();
        Alerts = (Read<NotificationOptions>("notifications.json") ?? new()).Normalize();
        History = (Read<EventNotice[]>("history.json") ?? [])
            .Where(n => n?.Rule is { Valid: true }).Take(20).ToArray();
        priorBoss = Read<RecurringObservation[]>("recent-boss.json") ?? [];
        priorLegion = Read<RecurringObservation[]>("recent-legion.json") ?? [];
        nextCard.Tick += (_, _) =>
        {
            CloseCard();
            DeliverNext();
        };
    }

    private void RememberSpawn(EventKind kind, RecurringObservation? previous, RecurringObservation? current)
    {
        if (previous == null || current == null || previous.Start >= current.Start || !Alerts.Tracks(kind)) return;
        var boss = kind == EventKind.WorldBoss;
        var prior = boss ? priorBoss : priorLegion;
        var cutoff = DateTimeOffset.UtcNow.AddHours(-25);
        var recent = prior.Append(previous).Where(x => x != null && x.Start > cutoff).DistinctBy(x => x.Start).ToArray();
        if (boss) priorBoss = recent;
        else priorLegion = recent;
        SaveNotificationData(boss ? "recent-boss.json" : "recent-legion.json", recent);
    }

    // Queue immutable snapshots in order so file system latency cannot stall a game-facing window.
    private void SaveNotificationData<T>(string path, T snapshot)
    {
        pendingWrites = pendingWrites.ContinueWith(_ => Save(path, snapshot), TaskScheduler.Default);
    }

    private void SaveOptions()
    {
        volumeSave.Stop();
        SaveNotificationData("notifications.json", Alerts);
    }

    internal void SetVolume(int volume)
    {
        Alerts = Alerts with { Volume = Math.Clamp(volume, 0, 100) };
        volumeSave.Stop();
        volumeSave.Start();
    }

    internal void SetAlerts(NotificationOptions value)
    {
        Alerts = value.Normalize();
        SaveOptions();
        if (!Alerts.Enabled || !Alerts.Active.Contains(EventKind.Helltide) || !Alerts.LastMinute)
            StopHelltideEffects();
        lastCheck = DateTimeOffset.UtcNow;
        nextEvaluation = default;
        nextGameCheck = default;
        pendingNotices.Clear();
        CloseCard();
        UpdateActivity(lastCheck);
    }

    private bool CanNotify(DateTimeOffset now)
    {
        if (!Alerts.Enabled || !Alerts.Rules.Any(r => r.Enabled && Alerts.Active.Contains(r.Kind))) return false;
        if (gameFocused) return true;
        if (Alerts.Channel == AlertChannel.Overlay) return false;
        if (Alerts.OutsideGame) return true;
        if (now >= nextGameCheck)
        {
            runningInBackground = NativeWindow.FindGameWindow() != 0;
            nextGameCheck = now.AddSeconds(15);
        }
        return runningInBackground;
    }

    private void EvaluateReminders(DateTimeOffset now, bool available)
    {
        var since = lastCheck;
        if (!available || now < since)
        {
            lastCheck = now;
            nextEvaluation = default;
            return;
        }
        if (now < nextEvaluation) return;
        lastCheck = now;
        // Whole-minute offsets preserve the second of a reported start or closing time.
        var minute = now.AddTicks(-(now.UtcTicks % TimeSpan.TicksPerMinute));
        nextEvaluation = minute.AddMinutes(1);
        void Include(DateTimeOffset? timestamp)
        {
            if (timestamp == null) return;
            var offset = timestamp.Value.UtcTicks % TimeSpan.TicksPerMinute;
            var at = minute.AddTicks(offset);
            if (at > now && at < nextEvaluation) nextEvaluation = at;
        }
        Include(worldBoss?.Start);
        Include(worldBoss?.NextStart);
        Include(legion?.Start);
        Include(legion?.NextStart);
        foreach (var zone in regionObservations) Include(zone.End);
        foreach (var spawn in priorBoss) Include(spawn?.Start);
        foreach (var spawn in priorLegion) Include(spawn?.Start);
        foreach (var item in Reminders.Due(Alerts, since, now, regionObservations, worldBoss, legion, priorBoss, priorLegion))
        {
            if (History.Any(n => n.Key == item.Key) || pendingNotices.Any(n => n.Key == item.Key)) continue;
            pendingNotices.Enqueue(item);
        }
        DeliverNext();
    }

    private void DeliverNext()
    {
        if (nextCard.IsEnabled) return;
        while (pendingNotices.TryPeek(out var queued) && queued.Due < DateTimeOffset.UtcNow.AddSeconds(-65))
            pendingNotices.Dequeue();
        if (pendingNotices.Count == 0) return;
        var running = gameFocused || Alerts.OutsideGame || NativeWindow.FindGameWindow() != 0;
        var route = Alerts.Route(gameFocused, running);
        if (route == default)
        {
            pendingNotices.Clear();
            return;
        }
        var notice = pendingNotices.Dequeue();
        if (route.Windows) WindowsAlert(notice);
        if (route.Overlay && TryGameBounds(out var bounds)) ShowCard(notice, bounds);
        if (Alerts.Sound) EventSound.Play(notice.Rule, Alerts.Volume);
        History = [notice, .. History.Take(19)];
        SaveNotificationData("history.json", History);
        launcher?.UpdateHistory();
        if (AlertsHost.IsVisible && AlertsHost.Content is NotificationEditor editor) editor.RefreshHistory();
        WaitForNext();
    }

    internal void TestNotification(EventNotice notice, Window host)
    {
        CloseCard();
        preview = true;
        if (Alerts.Channel is AlertChannel.Windows or AlertChannel.Both) WindowsAlert(notice);
        if (Alerts.Channel != AlertChannel.Windows)
        {
            if (host == this && TryGameBounds(out var game))
                ShowCard(notice, game);
            else
            {
                var area = Forms.Screen.FromHandle(new WindowInteropHelper(host).Handle).WorkingArea;
                ShowCard(notice, new OverlayRect(area.Left, area.Top, area.Right, area.Bottom));
            }
        }
        if (Alerts.Sound) EventSound.Play(notice.Rule, Alerts.Volume);
        WaitForNext();
    }

    private void WindowsAlert(EventNotice notice)
    {
        var text = AlertText.Format(notice, appearance.Turkish);
        var title = preview ? AlertText.Join(T("TestLabel"), text.Title) : text.Title;
        tray.ShowBalloonTip(Alerts.Seconds * 1000, title, AlertText.Join(text.When, text.Time, text.Where, text.Route),
            Forms.ToolTipIcon.None);
    }

    private void WaitForNext()
    {
        nextCard.Interval = TimeSpan.FromSeconds(Alerts.Seconds);
        nextCard.Start();
    }

    private void CloseCard()
    {
        nextCard.Stop();
        popup?.Close();
        popup = null;
        preview = false;
    }

    private void ShowCard(EventNotice notice, OverlayRect area)
    {
        var card = new AlertCard();
        card.Display(notice, Alerts, appearance, true);
        if (preview) card.MarkPreview(T("TestLabel"));
        popup = new Window
        {
            WindowStyle = WindowStyle.None, ShowActivated = false, Focusable = false, Topmost = true,
            ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true,
            Background = Brushes.Transparent, SizeToContent = SizeToContent.WidthAndHeight, Content = card,
            Opacity = 0, IsHitTestVisible = false
        };
        var handle = new WindowInteropHelper(popup).EnsureHandle();
        if (HwndSource.FromHwnd(handle)?.CompositionTarget is { } target) target.RenderMode = RenderMode.SoftwareOnly;
        NativeWindow.ClickThrough(handle, true);
        NativeWindow.Place(handle, area.Left, area.Top);
        popup.Show();
        popup.UpdateLayout();
        PositionCard(area);
        popup.Opacity = 1;
    }

    private void PositionCard(OverlayRect area)
    {
        if (popup == null) return;
        var dpi = VisualTreeHelper.GetDpi(popup);
        var width = (int)Math.Ceiling(popup.ActualWidth * dpi.DpiScaleX);
        var height = (int)Math.Ceiling(popup.ActualHeight * dpi.DpiScaleY);
        var x = Alerts.Position switch
        {
            AlertPosition.TopLeft or AlertPosition.BottomLeft => area.Left + 22,
            AlertPosition.TopCenter or AlertPosition.BottomCenter => area.Left + (area.Width - width) / 2,
            _ => area.Right - width - 22
        };
        bool bottom = Alerts.Position is AlertPosition.BottomLeft or AlertPosition.BottomCenter or AlertPosition.BottomRight;
        var y = bottom ? area.Bottom - height - 22 : area.Top + 22;
        var fit = OverlayPlacement.Fit(area, x, y, width, height);
        NativeWindow.Place(new WindowInteropHelper(popup).Handle, fit.Left, fit.Top);
    }

    private void StopHelltideEffects()
    {
        HelltideTime.Opacity = 1;
        if (HelltideRow.HasAnimatedProperties) HelltideRow.BeginAnimation(OpacityProperty, null);
    }

    private void UpdateEffects(DateTimeOffset now)
    {
        var end = displayedHelltide.End;
        var effects = Alerts.Enabled && Alerts.Active.Contains(EventKind.Helltide) &&
            SystemParameters.ClientAreaAnimation && HelltideRow.IsVisible;
        // Pulse on countdown boundaries. A continuous opacity animation would redraw
        // the layered window on every frame for the entire last minute.
        var pulse = effects && Alerts.LastMinute && displayedHelltide.IsActive &&
            end - now <= TimeSpan.FromMinutes(1) && now.ToUnixTimeSeconds() % 2 == 1;
        var opacity = pulse ? .72 : 1;
        if (HelltideTime.Opacity != opacity) HelltideTime.Opacity = opacity;
        if (!effects) return;
        if (Alerts.ClosingFlash && !displayedHelltide.IsActive && now - end < TimeSpan.FromSeconds(2) && lastClosure != end)
        {
            lastClosure = end;
            var flash = new DoubleAnimation(.38, 1, TimeSpan.FromMilliseconds(550)) { FillBehavior = FillBehavior.Stop };
            Timeline.SetDesiredFrameRate(flash, 15);
            HelltideRow.BeginAnimation(OpacityProperty, flash);
        }
    }
}
