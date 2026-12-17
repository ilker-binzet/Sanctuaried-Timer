using System;
using System.Threading;
using System.Windows;

namespace SanctuaryTimers;

public partial class App : Application
{
    private Mutex? instance;
    private EventWaitHandle? reopen;
    private RegisteredWaitHandle? reopenWait;

    protected override void OnStartup(StartupEventArgs e)
    {
        reopen = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\SanctuaryTimers.OpenLauncher");
        instance = new Mutex(false, @"Local\SanctuaryTimers.Overlay", out bool firstInstance);
        if (!firstInstance)
        {
            reopen.Set();
            Shutdown();
            return;
        }

        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var overlay = new OverlayWindow();
        if (!overlay.AcceptNotice())
        {
            overlay.Close();
            Shutdown();
            return;
        }
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        MainWindow = overlay;
        overlay.Show();
        overlay.OpenLauncher();
        reopenWait = ThreadPool.RegisterWaitForSingleObject(reopen, (_, _) =>
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!Dispatcher.HasShutdownStarted && MainWindow == overlay)
                    overlay.OpenLauncher();
            }));
        }, null, Timeout.Infinite, false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        reopenWait?.Unregister(null);
        reopen?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}
