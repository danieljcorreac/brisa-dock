using System.IO;
using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

public partial class App : Application
{
    MainWindow? window;
    Mutex? singleton;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            try
            {
                File.AppendAllText(
                    Path.Combine(AppContext.BaseDirectory, "brisa-error.log"),
                    DateTime.Now + " " + e.Exception + Environment.NewLine
                );
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // A failed log write must not mask the original unhandled exception.
                System.Diagnostics.Debug.WriteLine(error.GetType().FullName);
            }
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var options = LaunchOptions.Current;
        if (new StartupDiagnostics(Exit).TryDispatch(options))
            return;
        if (options.CheckVisual)
        {
            window = new MainWindow(Path.Combine(AppContext.BaseDirectory, "qa-data"));
            window.Title = "Brisa · Prueba visual";
            window.Activate();
            return;
        }
        singleton = new Mutex(true, "BrisaDock.WinUI.Local", out bool first);
        if (!first)
        {
            WindowsIntegration.RevealExisting();
            Exit();
            return;
        }
        window = new MainWindow();
        window.Activate();
    }
}
