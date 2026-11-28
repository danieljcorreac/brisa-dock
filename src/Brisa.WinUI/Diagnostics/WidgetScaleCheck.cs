using System.Diagnostics;
using System.Text.Json;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Brisa.WinUI;

internal sealed partial class StartupDiagnostics
{
    sealed class FixtureTiles : IDockTiles
    {
        public Button Tile(UIElement content, string name, Action action, double width)
        {
            var button = Ui.Button(content, name, action);
            button.Width = width;
            button.Height = Ui.DockTileHeight;
            return button;
        }
    }

    void CheckWidgetScale()
    {
        try
        {
            _ = MeasureWidgets(28);
            _ = MeasureWidgets(200);
            var runs = Enumerable
                .Range(0, 3)
                .SelectMany(_ => new[] { MeasureWidgets(28), MeasureWidgets(200) })
                .ToArray();
            DiagnosticFiles.Append(
                "brisa-widget-scale.jsonl",
                JsonSerializer.Serialize(new { Passed = true, Runs = runs }) + Environment.NewLine
            );
        }
        catch (Exception error) when (UiFailureBudget.IsRecoverable(error))
        {
            BackgroundDiagnostics.Record("widget-scale-probe", error);
            DiagnosticFiles.Append(
                "brisa-widget-scale.jsonl",
                JsonSerializer.Serialize(new { Passed = false, Error = error.GetType().Name })
                    + Environment.NewLine
            );
        }
        finally
        {
            exit();
        }
    }

    sealed record ScaleResult(int Count, double BuildMs, double TickMsPerTile);

    static ScaleResult MeasureWidgets(int count)
    {
        var catalog = Enumerable
            .Range(1, count)
            .Select(i => new WidgetDefinition(
                $"fixture-{i}",
                "Fixture",
                "Fixture",
                "",
                "\uE787",
                80
            ))
            .ToArray();
        using var registry = new WidgetRegistry(catalog);
        var tiles = new FixtureTiles();
        foreach (var descriptor in catalog)
            registry.Register(descriptor.Id, () =>
                new SimpleWidget(
                    tiles,
                    descriptor,
                    () => { },
                    now => new($"{now.Second:00}", "Fixture")
                )
            );
        registry.ValidateRegistration();
        var row = Ui.Stack(4, horizontal: true);
        long start = Stopwatch.GetTimestamp();
        registry.BeginRebuild();
        foreach (var descriptor in catalog)
            row.Children.Add(registry.BuildTile(descriptor));
        registry.EndRebuild();
        row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        row.Arrange(new Rect(0, 0, row.DesiredSize.Width, row.DesiredSize.Height));
        double buildMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        const int rounds = 20;
        var epoch = DateTimeOffset.UnixEpoch;
        registry.Tick(epoch, immediate: true);
        start = Stopwatch.GetTimestamp();
        for (int i = 1; i <= rounds; i++)
            registry.Tick(epoch.AddSeconds(i), immediate: true);
        double perTile = Stopwatch.GetElapsedTime(start).TotalMilliseconds / (rounds * count);
        var health = registry.CaptureTickHealth();
        if (
            row.Children.Count != count
            || health.Count != count
            || health.Values.Any(v => v.Count != rounds + 1 || v.Disabled)
        )
            throw new InvalidOperationException(
                "The scale fixture did not build and tick every tile."
            );
        return new(count, buildMs, perTile);
    }
}
