namespace SanctuaryTimers;

public enum OverlaySurface { Hidden, Hint, Panel, Settings }

public sealed class OverlaySession
{
    private static readonly TimeSpan WindowFallbackInterval = TimeSpan.FromMilliseconds(350);
    private uint? process;
    private bool focused;
    private bool panelOpen;
    private bool settingsOpen;
    private OverlaySurface? requested;
    private bool hintPending;

    public OverlaySurface Update(uint? focusedDiabloProcess, bool canTogglePanel)
    {
        focused = focusedDiabloProcess.HasValue;
        if (!focused)
        {
            settingsOpen = false;
            return OverlaySurface.Hidden;
        }

        if (process != focusedDiabloProcess)
        {
            process = focusedDiabloProcess;
            panelOpen = false;
            settingsOpen = false;
            hintPending = true;
        }

        if (requested is { } target)
        {
            requested = null;
            settingsOpen = target == OverlaySurface.Settings;
            panelOpen = true;
            hintPending = false;
        }
        if (settingsOpen)
            return OverlaySurface.Settings;
        if (panelOpen || !canTogglePanel)
        {
            hintPending = false;
            return OverlaySurface.Panel;
        }
        return hintPending ? OverlaySurface.Hint : OverlaySurface.Hidden;
    }

    public void TogglePanel()
    {
        if (!focused)
            return;
        hintPending = false;
        settingsOpen = false;
        panelOpen = !panelOpen;
    }

    public void ToggleSettings()
    {
        if (!focused)
            return;
        hintPending = false;
        panelOpen = true;
        settingsOpen = !settingsOpen;
    }

    public void RequestPanel() => requested = OverlaySurface.Panel;
    public void RequestSettings() => requested = OverlaySurface.Settings;
    public void CloseSettings() => settingsOpen = false;

    public TimeSpan? NextWake(OverlaySurface surface, DateTimeOffset now, bool windowFallback)
    {
        TimeSpan? delay = surface switch
        {
            OverlaySurface.Hint or OverlaySurface.Panel or OverlaySurface.Settings =>
                TimeSpan.FromTicks(TimeSpan.TicksPerSecond - now.UtcTicks % TimeSpan.TicksPerSecond),
            _ => null
        };

        return windowFallback && (delay is null || delay > WindowFallbackInterval) ? WindowFallbackInterval : delay;
    }
}
