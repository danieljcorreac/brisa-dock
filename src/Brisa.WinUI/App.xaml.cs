using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

public partial class App : Application
{
    MainWindow? window;
    Mutex? singleton;

    // One budget for UI actions and the global handler, so a failure is counted once.
    readonly TimeProvider clock = TimeProvider.System;
    readonly UiFailureBudget uiFailures;
    bool exiting;
    FailureProbe? failureProbe;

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
        if (!exiting && uiFailures.Handle(error) == UiFailureResponse.Exit)
            ExitAfterUiFailures();
    }

    void ExitAfterUiFailures()
    {
        exiting = true;
        try
        {
            window?.FlushBeforeUiFailureExit();
        }
        finally
        {
            failureProbe?.Report();
            Exit();
        }
    }

    void HandleUnhandledException(Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        try
        {
            DiagnosticFiles.Append(
                "brisa-error.log",
                clock.GetLocalNow().DateTime + " " + e.Exception + Environment.NewLine
            );
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A failed log write must not mask the original unhandled exception.
            System.Diagnostics.Debug.WriteLine(error.GetType().FullName);
        }
        if (e.Exception is not { } failure)
            return;
        failureProbe?.CountUnhandled(failure);
        // Corrupting failures stay unhandled and end the process, as before.
        var response = exiting
            ? UiFailureBudget.IsRecoverable(failure)
                ? UiFailureResponse.Continue
                : UiFailureResponse.Terminate
            : uiFailures.Handle(failure);
        if (response == UiFailureResponse.Terminate)
            return;
        e.Handled = true;
        if (response == UiFailureResponse.Exit)
            ExitAfterUiFailures();
    }

    public App()
    {
        uiFailures = new(clock);
        InitializeComponent();
        UnhandledException += (_, e) => HandleUnhandledException(e);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var options = LaunchOptions.Current;
        if (new StartupDiagnostics(Exit).TryDispatch(options))
            return;
        if (options.CheckVisual)
        {
            string dataDirectory = Path.Combine(AppContext.BaseDirectory, "qa-data");
            bool runFailureProbe =
                options.ReviewFixtures && options.Has("--check-ui-failure-budget");
            if (runFailureProbe)
                dataDirectory = Path.Combine(
                    dataDirectory,
                    "failure-probe",
                    Guid.NewGuid().ToString("N")
                );
            window = new MainWindow(dataDirectory);
            window.Title = "Brisa · Prueba visual";
            window.Activate();
            if (runFailureProbe)
            {
                var probe = new FailureProbe(this, window, dataDirectory);
                failureProbe = probe;
                window.DispatcherQueue.TryEnqueue(probe.Start);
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

    // Injects two failures through RunUiAction and two that reach the global handler from a
    // timer tick. The fourth failure must exhaust the shared budget and flush the queued note.
    sealed class FailureProbe(App app, MainWindow window, string directory)
    {
        const int ActionFailures = 2;
        const int MaxAttempts = 8;
        const string UnhandledMessage = "Fixture unhandled failure.";
        int attempts;
        int unhandled;
        bool reported;

        public void Start()
        {
            window.QueueFailureProbeSettings();
            for (int i = 0; i < ActionFailures && !app.exiting; i++)
            {
                attempts++;
                app.RunUiAction(() =>
                    throw new InvalidOperationException("Fixture action failure.")
                );
            }
            ScheduleUnhandledFailure();
        }

        // A timer that throws from Tick does not tick again, so each injection uses its own.
        void ScheduleUnhandledFailure()
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                if (app.exiting)
                    return;
                if (attempts >= MaxAttempts)
                {
                    // The global handler did not exit in time; report and stop the fixture.
                    Report();
                    app.Exit();
                    return;
                }
                attempts++;
                ScheduleUnhandledFailure();
                throw new InvalidOperationException(UnhandledMessage);
            };
            timer.Start();
        }

        // The exception may cross the WinRT boundary as a new object, so match its message.
        public void CountUnhandled(Exception failure)
        {
            if (failure.Message.Contains(UnhandledMessage, StringComparison.Ordinal))
                unhandled++;
        }

        public void Report()
        {
            if (reported)
                return;
            reported = true;
            var saved = new SettingsStore(directory).Load();
            DiagnosticFiles.Append(
                "brisa-ui-failure-check.jsonl",
                System.Text.Json.JsonSerializer.Serialize(
                    new
                    {
                        Attempts = attempts,
                        Persisted = saved.Note == MainWindow.FailureProbeNote,
                        Unhandled = unhandled,
                        Exited = app.exiting,
                    }
                ) + Environment.NewLine
            );
        }
    }
}
