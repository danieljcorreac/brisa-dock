using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Brisa.WinUI.ThumbnailNativeMethods;

namespace Brisa.WinUI;

internal sealed class WindowThumbnail : Grid
{
    readonly Func<Window?> owner;
    readonly AppWindowInfo source;
    readonly TextBlock placeholder;
    readonly List<ScrollViewer> viewports = [];
    bool viewportChanged;

    void ViewChanged(object? sender, ScrollViewerViewChangedEventArgs args)
    {
        viewportChanged = true;
        Update();
    }

    nint thumbnail;
    PreviewRect? last;
    (int Width, int Height, PreviewRect Slot, PreviewRect Visible)? lastLayout;
    bool released;

    /// <summary>
    /// Stops drawing the preview for good, before the card that holds it fades out: DWM draws
    /// above the panel and does not follow XAML opacity.
    /// </summary>
    public void Release()
    {
        released = true;
        Disconnect();
        placeholder.Visibility = Visibility.Collapsed;
    }

    public WindowThumbnail(Func<Window?> owner, AppWindowInfo source)
    {
        this.owner = owner;
        this.source = source;
        Height = 142;
        Background = Ui.Brush(Ui.Palette.WindowPreviewBackground);
        CornerRadius = new CornerRadius(10);
        placeholder = Ui.Text("Vista previa no disponible", 11, Ui.MutedColor);
        placeholder.HorizontalAlignment = HorizontalAlignment.Center;
        Children.Add(placeholder);
        Loaded += (_, _) => Connect();
        Unloaded += (_, _) => Disconnect();
        LayoutUpdated += (_, _) => Update();
    }

    void Connect()
    {
        Disconnect();
        var window = owner();
        if (released || window == null || !DesktopWindows.MatchesWindow(source))
            return;
        if (
            DwmRegisterThumbnail(
                WinRT.Interop.WindowNative.GetWindowHandle(window),
                (nint)source.Handle,
                out thumbnail
            ) != 0
        )
            thumbnail = 0;
        if (window is PanelWindow panel)
        {
            viewports.Add(panel.PreviewViewport);
            panel.PreviewViewport.ViewChanged += ViewChanged;
        }
        for (
            DependencyObject? parent = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(this);
            parent != null;
            parent = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(parent)
        )
            if (parent is ScrollViewer viewport && !viewports.Contains(viewport))
            {
                viewports.Add(viewport);
                viewport.ViewChanged += ViewChanged;
            }
        Update();
    }

    void Disconnect()
    {
        foreach (var viewport in viewports)
            viewport.ViewChanged -= ViewChanged;
        viewports.Clear();
        if (thumbnail != 0)
            DwmUnregisterThumbnail(thumbnail);
        thumbnail = 0;
        last = null;
        lastLayout = null;
    }

    void Update()
    {
        var window = owner();
        if (thumbnail == 0 || window?.Content is not FrameworkElement root || XamlRoot == null)
            return;
        if (DwmQueryThumbnailSourceSize(thumbnail, out var size) != 0)
        {
            Disconnect();
            placeholder.Visibility = Visibility.Visible;
            return;
        }
        double dpi = Native.Dpi(window);
        PreviewRect Bounds(FrameworkElement element)
        {
            var rect = element
                .TransformToVisual(root)
                .TransformBounds(
                    new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight)
                );
            int x = (int)Math.Ceiling(rect.X * dpi),
                y = (int)Math.Ceiling(rect.Y * dpi);
            return new(
                x,
                y,
                Math.Max(0, (int)Math.Floor(rect.Right * dpi) - x),
                Math.Max(0, (int)Math.Floor(rect.Bottom * dpi) - y)
            );
        }
        var slot = Bounds(this);
        var visible = new PreviewRect(
            0,
            0,
            (int)(root.ActualWidth * dpi),
            (int)(root.ActualHeight * dpi)
        );
        foreach (var viewport in viewports)
        {
            var clip = Bounds(viewport);
            int x = Math.Max(visible.X, clip.X),
                y = Math.Max(visible.Y, clip.Y);
            visible = new(
                x,
                y,
                Math.Max(0, Math.Min(visible.X + visible.Width, clip.X + clip.Width) - x),
                Math.Max(0, Math.Min(visible.Y + visible.Height, clip.Y + clip.Height) - y)
            );
        }
        // LayoutUpdated fires for any layout pass in the panel: skip the fit and the DWM update
        // when neither the source size nor the slot and its visible area moved.
        var layout = (size.Width, size.Height, slot, visible);
        if (layout == lastLayout && !viewportChanged)
            return;
        lastLayout = layout;
        var fit = WindowPreviewLayout.Fit(size.Width, size.Height, slot, visible);
        if (viewportChanged && LaunchOptions.Current.Diagnostics)
            try
            {
                File.WriteAllText(
                    Path.Combine(AppContext.BaseDirectory, "brisa-thumbnail-scroll.json"),
                    System.Text.Json.JsonSerializer.Serialize(
                        new
                        {
                            Fit = fit,
                            Slot = slot,
                            Viewport = visible,
                            Scrolls = viewports.Select(v => new
                            {
                                v.VerticalOffset,
                                v.HorizontalOffset,
                                v.ZoomFactor,
                            }),
                        }
                    )
                );
            }
            catch (IOException) { }
        viewportChanged = false;
        if (fit == last)
            return;
        last = fit;
        var props = new Properties
        {
            Flags = 1 | 4 | 8 | 16,
            Opacity = 255,
            Visible = fit.HasValue ? 1 : 0,
            ClientOnly = 0,
        };
        if (fit is PreviewRect r)
            props.Destination = new()
            {
                Left = r.X,
                Top = r.Y,
                Right = r.X + r.Width,
                Bottom = r.Y + r.Height,
            };
        int result = DwmUpdateThumbnailProperties(thumbnail, ref props);
        bool success = result == 0;
        if (LaunchOptions.Current.Diagnostics)
            try
            {
                File.WriteAllText(
                    Path.Combine(AppContext.BaseDirectory, "brisa-thumbnail-check.json"),
                    System.Text.Json.JsonSerializer.Serialize(
                        new
                        {
                            Fit = fit,
                            Slot = slot,
                            Viewport = visible,
                            SourceWidth = size.Width,
                            SourceHeight = size.Height,
                            Dpi = dpi,
                            RootWidth = root.ActualWidth,
                            RootHeight = root.ActualHeight,
                            Result = result,
                        }
                    )
                );
            }
            catch (IOException) { }
        placeholder.Visibility =
            success && fit.HasValue ? Visibility.Collapsed : Visibility.Visible;
    }
}
