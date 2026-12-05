using System.Threading;
using System.Windows;

namespace SanctuaryTimers;

public partial class App : Application
{
    private Mutex? instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        instance = new Mutex(false, @"Local\SanctuaryTimers.Overlay", out bool firstInstance);
        if (!firstInstance)
        {
            MessageBox.Show("Sayaç zaten çalışıyor. Görev çubuğundaki simgesinden açabilirsiniz.",
                "Sanctuary Sayaçları");
            Shutdown();
            return;
        }
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        instance?.Dispose();
        base.OnExit(e);
    }
}
