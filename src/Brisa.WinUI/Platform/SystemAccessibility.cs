using System.Runtime.InteropServices;
using Brisa.Core;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Brisa.WinUI;

internal static unsafe class ContrastColors
{
    static uint GetSysColor(int index) => PInvoke.GetSysColor((SYS_COLOR_INDEX)index);

    static string Read(int index)
    {
        uint c = GetSysColor(index);
        return $"#{c & 255:X2}{c >> 8 & 255:X2}{c >> 16 & 255:X2}";
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Contrast
    {
        public uint Size,
            Flags;
        public nint Scheme;
    }

    public static bool Enabled
    {
        get
        {
            var value = new Contrast { Size = (uint)Marshal.SizeOf<Contrast>() };
            return PInvoke.SystemParametersInfo(
                    SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETHIGHCONTRAST,
                    value.Size,
                    &value,
                    0
                )
                && (value.Flags & 1) != 0;
        }
    }
    public static bool AnimationsEnabled
    {
        get
        {
            int value = 1;
            return !PInvoke.SystemParametersInfo(
                    SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETCLIENTAREAANIMATION,
                    0,
                    &value,
                    0
                )
                || value != 0;
        }
    }

    /// <summary>
    /// Fixed system colors that replace the Windows ones, set only by the review fixtures
    /// (<see cref="ContrastReview"/>); null reads the current Windows colors.
    /// </summary>
    public static ContrastPalette? Fixture { get; set; }

    public static string Background => Fixture?.Background ?? Read(5);
    public static string Foreground => Fixture?.Foreground ?? Read(8);
    public static string Highlight => Fixture?.Highlight ?? Read(13);
    public static string HighlightText => Fixture?.HighlightText ?? Read(14);
    public static string GrayText => Fixture?.GrayText ?? Read(17);
    public static bool Light
    {
        get
        {
            var color = Ui.Color(Background);
            return color.R + color.G + color.B > 382;
        }
    }
}

/// <summary>The system colors high contrast uses, as #RRGGBB strings.</summary>
internal sealed record ContrastPalette(
    string Background,
    string Foreground,
    string Highlight,
    string HighlightText,
    string GrayText
);

public sealed partial class MainWindow
{
    string systemAccessibilitySignature = "";

    string SystemAccessibilitySignature() =>
        $"{settings.FollowSystemAccessibility}:{settings.ReducedMotion}:{settings.Material}:{ContrastColors.Enabled}:{ContrastColors.AnimationsEnabled}:{ContrastColors.Background}:{ContrastColors.Foreground}:{ContrastColors.Highlight}:{ContrastColors.HighlightText}";

    void RefreshSystemAccessibility() =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (closing || SystemAccessibilitySignature() == systemAccessibilitySignature)
                return;
            ApplyPreferences();
            SetSurface();
            BuildDock();
            panel?.RefreshMaterial();
        });

    void ApplyAccessibilityPreferences()
    {
        bool animations = true,
            contrast = false;
        animations = ContrastColors.AnimationsEnabled;
        contrast = ContrastColors.Enabled;
        if (LaunchOptions.Current.CheckVisual && LaunchOptions.Current.Has("--review-contrast"))
            contrast = true;
        ContrastColors.Fixture = ContrastReview.Requested(LaunchOptions.Current);
        if (ContrastColors.Fixture != null)
            contrast = true;
        var mode = AccessibilityPolicy.Resolve(
            settings.ReducedMotion,
            settings.FollowSystemAccessibility,
            animations,
            contrast,
            settings.Material == Material.Translucent
        );
        Ui.HighContrast = mode.HighContrast;
        Ui.ReducedMotion = mode.ReducedMotion;
        Ui.Translucent = mode.Translucent;
        systemAccessibilitySignature = SystemAccessibilitySignature();
    }
}
