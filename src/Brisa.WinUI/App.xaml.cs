using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

public partial class App : Application
{
    MainWindow? window;
    Mutex? singleton;
    readonly UiFailureBudget uiFailures = new(TimeProvider.System);
    bool exiting;

    internal void RunUiAction(Action action)
    {
        if (exiting)
            return;
        try
        {
            action();
        }
        catch (Exception error) when (UiFailureBudget.IsRecoverable(error))
        {
            HandleUiActionFailure(error);
        }
    }

    internal async Task RunUiActionAsync(Func<Task> action)
    {
        if (exiting)
            return;
        try
        {
            await action();
        }
        catch (Exception error) when (UiFailureBudget.IsRecoverable(error))
        {
            HandleUiActionFailure(error);
        }
    }

    void HandleUiActionFailure(Exception error)
    {
        BackgroundDiagnostics.Record("ui-button", error);
        if (exiting || !uiFailures.Record())
            return;
        exiting = true;
        try
        {
            window?.FlushBeforeUiFailureExit();
        }
        finally
        {
            Exit();
        }
    }

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            try
            {
                DiagnosticFiles.Append(
                    "brisa-error.log",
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
            string dataDirectory = Path.Combine(AppContext.BaseDirectory, "qa-data");
            bool failureProbe = options.ReviewFixtures && options.Has("--check-ui-failure-budget");
            if (failureProbe)
                dataDirectory = Path.Combine(
                    dataDirectory,
                    "failure-probe",
                    Guid.NewGuid().ToString("N")
                );
            window = new MainWindow(dataDirectory);
            window.Title = "Brisa · Prueba visual";
            window.Activate();
            if (failureProbe)
            {
                var probe = window;
                probe.DispatcherQueue.TryEnqueue(() => RunFailureProbe(probe, dataDirectory));
            }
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

    void RunFailureProbe(MainWindow probe, string directory)
    {
        probe.QueueFailureProbeSettings();
        for (int attempt = 0; attempt < 4; attempt++)
        {
            RunUiAction(() => throw new InvalidOperationException("Fixture action failure."));
            if (exiting)
            {
                var saved = new SettingsStore(directory).Load();
                DiagnosticFiles.Append(
                    "brisa-ui-failure-check.jsonl",
                    System.Text.Json.JsonSerializer.Serialize(
                        new
                        {
                            Attempts = attempt + 1,
                            Persisted = saved.Note == MainWindow.FailureProbeNote,
                        }
                    ) + Environment.NewLine
                );
                return;
            }
        }
        Exit();
    }
}
