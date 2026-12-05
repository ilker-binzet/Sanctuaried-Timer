namespace SanctuaryTimers;

public enum OverlaySurface { Hidden, Hint, Panel, Settings }

public sealed class OverlaySession
{
    private static readonly TimeSpan WindowFallbackInterval = TimeSpan.FromMilliseconds(350);
    private uint? process;
    private bool focused;
    private bool panelOpen;
    private bool settingsOpen;
    private bool settingsRequested;
    private DateTimeOffset hintUntil;

    public OverlaySurface Update(uint? focusedDiabloProcess, DateTimeOffset now, bool canTogglePanel)
    {
        focused = focusedDiabloProcess.HasValue;
        if (!focused)
        {
            settingsOpen = false;
            hintUntil = default;
            return OverlaySurface.Hidden;
        }

        if (process != focusedDiabloProcess)
        {
            process = focusedDiabloProcess;
            panelOpen = false;
            settingsOpen = false;
            hintUntil = now.AddSeconds(6);
        }

        if (settingsRequested)
        {
            settingsRequested = false;
            settingsOpen = true;
            panelOpen = true;
        }
        if (settingsOpen)
            return OverlaySurface.Settings;
        if (panelOpen || !canTogglePanel)
            return OverlaySurface.Panel;
        return now < hintUntil ? OverlaySurface.Hint : OverlaySurface.Hidden;
    }

    public void TogglePanel()
    {
        if (!focused)
            return;
        hintUntil = default;
        settingsOpen = false;
        panelOpen = !panelOpen;
    }

    public void ToggleSettings()
    {
        if (!focused)
            return;
        hintUntil = default;
        panelOpen = true;
        settingsOpen = !settingsOpen;
    }

    public void RequestSettings() => settingsRequested = true;
    public void CloseSettings() => settingsOpen = false;

    public TimeSpan? NextWake(OverlaySurface surface, DateTimeOffset now, bool windowFallback)
    {
        TimeSpan? delay = surface switch
        {
            OverlaySurface.Hint => hintUntil - now,
            OverlaySurface.Panel or OverlaySurface.Settings =>
                TimeSpan.FromTicks(TimeSpan.TicksPerSecond - now.UtcTicks % TimeSpan.TicksPerSecond),
            _ => null
        };

        return windowFallback && (delay is null || delay > WindowFallbackInterval) ? WindowFallbackInterval : delay;
    }
}
