using System.Linq;
using System.Threading;
using System.Windows;
using DeskHaven.Fences;

namespace DeskHaven;

public partial class App : Application
{
    Mutex? _mutex;
    bool _ownsMutex;
    FenceManager? _manager;
    TrayIcon? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Elevated helper run of the sort wizard: move items on the shared desktop, then quit.
        if (e.Args.Length == 2 && e.Args[0] == Sorting.ElevatedMover.Arg)
        {
            Sorting.ElevatedMover.Execute(e.Args[1]);
            Shutdown();
            return;
        }

        _mutex = new Mutex(true, @"Local\DeskHaven.SingleInstance", out _ownsMutex);
        if (!_ownsMutex)
        {
            L.SetLanguage(null);
            MessageBox.Show(L.T("DeskHaven läuft bereits (Symbol im Infobereich der Taskleiste)."), "DeskHaven",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, a) =>
        {
            Log.Error(a.Exception);
            a.Handled = true;
        };
        SessionEnding += (_, _) => _manager?.SaveNow();

        LegacyMigration.Run();
        _manager = new FenceManager();
        _manager.Start();
        _tray = new TrayIcon(_manager, () =>
        {
            _manager.PrepareExit();
            Shutdown();
        });
        if (e.Args.Contains("--sort")) _manager.OpenSortWizard();
        _ = Updater.RunAsync(
            () => Windows.OfType<Window>().Any(w => w.IsVisible && w is not FenceWindow),
            () => Autostart.IsEnabled(),
            () => { _manager.PrepareExit(); Shutdown(); });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DeskHaven.Extras.Fps.Stop();
        _tray?.Dispose();
        if (_ownsMutex) _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
