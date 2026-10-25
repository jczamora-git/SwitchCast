namespace SwitchCast.Services;

/// <summary>
/// Provides pure mathematical helper methods for multi-monitor, DPI-aware window centering and bounding calculations.
/// </summary>
public static class WindowPositioningHelper
{
    /// <summary>
    /// Calculates the centered position and clamped dimensions for a window within a monitor's usable work area.
    /// Supports arbitrary monitor work-area offsets, including negative coordinates.
    /// </summary>
    /// <param name="workAreaLeft">Left coordinate of the monitor work area.</param>
    /// <param name="workAreaTop">Top coordinate of the monitor work area.</param>
    /// <param name="workAreaWidth">Width of the monitor work area.</param>
    /// <param name="workAreaHeight">Height of the monitor work area.</param>
    /// <param name="desiredWidth">Desired window width in physical pixels.</param>
    /// <param name="desiredHeight">Desired window height in physical pixels.</param>
    /// <returns>Calculated X, Y, Width, and Height in physical pixels.</returns>
    public static (int X, int Y, int Width, int Height) CalculateCenteredPosition(
        int workAreaLeft,
        int workAreaTop,
        int workAreaWidth,
        int workAreaHeight,
        int desiredWidth,
        int desiredHeight)
    {
        int clampedWidth = Math.Min(desiredWidth, workAreaWidth);
        int clampedHeight = Math.Min(desiredHeight, workAreaHeight);

        int centerX = workAreaLeft + (workAreaWidth - clampedWidth) / 2;
        int centerY = workAreaTop + (workAreaHeight - clampedHeight) / 2;

        return (centerX, centerY, clampedWidth, clampedHeight);
    }

    /// <summary>
    /// Calculates the centered position and clamped dimensions for a DIP-specified window given a DPI scale factor.
    /// </summary>
    /// <param name="workAreaLeft">Left coordinate of the monitor work area.</param>
    /// <param name="workAreaTop">Top coordinate of the monitor work area.</param>
    /// <param name="workAreaWidth">Width of the monitor work area.</param>
    /// <param name="workAreaHeight">Height of the monitor work area.</param>
    /// <param name="widthDip">Desired window width in device-independent pixels (DIPs).</param>
    /// <param name="heightDip">Desired window height in device-independent pixels (DIPs).</param>
    /// <param name="dpiScale">DPI scale factor (e.g., 1.0 for 100%, 1.25 for 125%, 1.5 for 150%).</param>
    /// <returns>Calculated X, Y, Width, and Height in physical pixels.</returns>
    public static (int X, int Y, int Width, int Height) CalculateDpiScaledCenteredPosition(
        int workAreaLeft,
        int workAreaTop,
        int workAreaWidth,
        int workAreaHeight,
        double widthDip,
        double heightDip,
        double dpiScale)
    {
        double effectiveScale = dpiScale > 0 ? dpiScale : 1.0;
        int pixelWidth = (int)Math.Round(widthDip * effectiveScale);
        int pixelHeight = (int)Math.Round(heightDip * effectiveScale);

        return CalculateCenteredPosition(workAreaLeft, workAreaTop, workAreaWidth, workAreaHeight, pixelWidth, pixelHeight);
    }
    /// <summary>
    /// Default width in DIPs for the primary SwitchCast application window.
    /// </summary>
    public const double DefaultMainWindowWidthDip = 1380.0;

    /// <summary>
    /// Default height in DIPs for the primary SwitchCast application window.
    /// </summary>
    public const double DefaultMainWindowHeightDip = 760.0;

    /// <summary>
    /// Minimum width in DIPs for the primary SwitchCast application window.
    /// Accommodates all page layouts without clipping or horizontal scrolling.
    /// </summary>
    public const double MinMainWindowWidthDip = 1000.0;

    /// <summary>
    /// Minimum height in DIPs for the primary SwitchCast application window.
    /// </summary>
    public const double MinMainWindowHeightDip = 620.0;

    /// <summary>
    /// Threshold width in DIPs below which the navigation pane automatically collapses to a compact icon-only rail.
    /// </summary>
    public const double CompactNavThresholdWidthDip = 1200.0;

    /// <summary>
    /// Scales a DIP dimension by a DPI scale factor, rounding to the nearest physical pixel.
    /// </summary>
    public static int ScaleDipToPixels(double dip, double dpiScale)
    {
        double effectiveScale = dpiScale > 0 ? dpiScale : 1.0;
        return (int)Math.Round(dip * effectiveScale);
    }

    /// <summary>
    /// Clamps window dimensions (in physical pixels) so they do not exceed the monitor work area.
    /// </summary>
    public static (int Width, int Height) ClampToWorkArea(int width, int height, int workAreaWidth, int workAreaHeight)
    {
        int clampedWidth = Math.Min(width, Math.Max(0, workAreaWidth));
        int clampedHeight = Math.Min(height, Math.Max(0, workAreaHeight));
        return (clampedWidth, clampedHeight);
    }

    /// <summary>
    /// Calculates effective window dimensions in physical pixels from desired DIP dimensions,
    /// scaling by DPI and clamping to the usable monitor work area.
    /// </summary>
    public static (int Width, int Height) CalculateClampedDimensions(
        double widthDip,
        double heightDip,
        double dpiScale,
        int workAreaWidth,
        int workAreaHeight)
    {
        int pxW = ScaleDipToPixels(widthDip, dpiScale);
        int pxH = ScaleDipToPixels(heightDip, dpiScale);
        return ClampToWorkArea(pxW, pxH, workAreaWidth, workAreaHeight);
    }

    /// <summary>
    /// Calculates the effective minimum tracking size (ptMinTrackSize) in physical pixels for WM_GETMINMAXINFO,
    /// ensuring the minimum tracking size never exceeds the usable monitor work area.
    /// </summary>
    public static (int MinTrackWidth, int MinTrackHeight) CalculateEffectiveMinTrackSize(
        double minWidthDip,
        double minHeightDip,
        double dpiScale,
        int workAreaWidth,
        int workAreaHeight)
    {
        return CalculateClampedDimensions(minWidthDip, minHeightDip, dpiScale, workAreaWidth, workAreaHeight);
    }

    /// <summary>
    /// Calculates the effective minimum window dimensions in device-independent pixels (DIPs)
    /// based on the clamped physical pixel minimum tracking size.
    /// </summary>
    public static (double MinWidthDip, double MinHeightDip) CalculateEffectiveMinTrackSizeDip(
        double minWidthDip,
        double minHeightDip,
        double dpiScale,
        int workAreaWidth,
        int workAreaHeight)
    {
        double effectiveScale = dpiScale > 0 ? dpiScale : 1.0;
        var (minPxW, minPxH) = CalculateEffectiveMinTrackSize(minWidthDip, minHeightDip, effectiveScale, workAreaWidth, workAreaHeight);
        return (minPxW / effectiveScale, minPxH / effectiveScale);
    }

    /// <summary>
    /// Calculates the default window size in physical pixels:
    /// clamp(defaultWidthDip x defaultHeightDip in px, max 85% of work area per dimension, never below effective minimum).
    /// </summary>
    public static (int Width, int Height) CalculateDefaultWindowSize(
        double defaultWidthDip,
        double defaultHeightDip,
        double minWidthDip,
        double minHeightDip,
        double dpiScale,
        int workAreaWidth,
        int workAreaHeight)
    {
        var (minTrackW, minTrackH) = CalculateEffectiveMinTrackSize(minWidthDip, minHeightDip, dpiScale, workAreaWidth, workAreaHeight);

        int defaultPxW = ScaleDipToPixels(defaultWidthDip, dpiScale);
        int defaultPxH = ScaleDipToPixels(defaultHeightDip, dpiScale);

        int maxWorkArea85W = (int)Math.Floor(workAreaWidth * 0.85);
        int maxWorkArea85H = (int)Math.Floor(workAreaHeight * 0.85);

        int upperCapW = Math.Min(workAreaWidth, Math.Max(minTrackW, maxWorkArea85W));
        int upperCapH = Math.Min(workAreaHeight, Math.Max(minTrackH, maxWorkArea85H));

        int targetW = Math.Clamp(defaultPxW, minTrackW, upperCapW);
        int targetH = Math.Clamp(defaultPxH, minTrackH, upperCapH);

        return (targetW, targetH);
    }

    /// <summary>
    /// Calculates the default window size in device-independent pixels (DIPs)
    /// based on the clamped physical pixel default size.
    /// </summary>
    public static (double WidthDip, double HeightDip) CalculateDefaultWindowSizeDip(
        double defaultWidthDip,
        double defaultHeightDip,
        double minWidthDip,
        double minHeightDip,
        double dpiScale,
        int workAreaWidth,
        int workAreaHeight)
    {
        double effectiveScale = dpiScale > 0 ? dpiScale : 1.0;
        var (defaultPxW, defaultPxH) = CalculateDefaultWindowSize(
            defaultWidthDip, defaultHeightDip, minWidthDip, minHeightDip, effectiveScale, workAreaWidth, workAreaHeight);
        return (defaultPxW / effectiveScale, defaultPxH / effectiveScale);
    }

    /// <summary>
    /// Calculates the effective window dimensions in physical pixels for a saved DIP window size,
    /// clamping the size to [effective minimum, work area].
    /// </summary>
    public static (int Width, int Height) CalculateSavedWindowSize(
        double savedWidthDip,
        double savedHeightDip,
        double minWidthDip,
        double minHeightDip,
        double dpiScale,
        int workAreaWidth,
        int workAreaHeight)
    {
        var (minTrackW, minTrackH) = CalculateEffectiveMinTrackSize(minWidthDip, minHeightDip, dpiScale, workAreaWidth, workAreaHeight);

        int savedPxW = ScaleDipToPixels(savedWidthDip, dpiScale);
        int savedPxH = ScaleDipToPixels(savedHeightDip, dpiScale);

        int targetW = Math.Clamp(savedPxW, minTrackW, Math.Max(minTrackW, workAreaWidth));
        int targetH = Math.Clamp(savedPxH, minTrackH, Math.Max(minTrackH, workAreaHeight));

        return (targetW, targetH);
    }

    /// <summary>
    /// Calculates the effective window dimensions in physical pixels for startup or restored placement,
    /// ensuring the size is at least the specified minimum DIP size, scaled by DPI, and clamped to the work area.
    /// </summary>
    public static (int Width, int Height) CalculateStartupSize(
        double desiredWidthDip,
        double desiredHeightDip,
        double minWidthDip,
        double minHeightDip,
        double dpiScale,
        int workAreaWidth,
        int workAreaHeight)
    {
        return CalculateSavedWindowSize(desiredWidthDip, desiredHeightDip, minWidthDip, minHeightDip, dpiScale, workAreaWidth, workAreaHeight);
    }

    /// <summary>
    /// Calculates the position and dimensions in physical pixels for window startup or repositioning.
    /// If saved coordinates are provided, clamps them so the window stays completely within the visible work area;
    /// otherwise, centers the window in the work area.
    /// </summary>
    public static (int X, int Y, int Width, int Height) CalculateStartupBounds(
        int workAreaLeft,
        int workAreaTop,
        int workAreaWidth,
        int workAreaHeight,
        int width,
        int height,
        int? savedX = null,
        int? savedY = null)
    {
        var (clampedW, clampedH) = ClampToWorkArea(width, height, workAreaWidth, workAreaHeight);

        if (savedX.HasValue && savedY.HasValue)
        {
            int maxX = Math.Max(workAreaLeft, workAreaLeft + workAreaWidth - clampedW);
            int maxY = Math.Max(workAreaTop, workAreaTop + workAreaHeight - clampedH);
            int clampedX = Math.Clamp(savedX.Value, workAreaLeft, maxX);
            int clampedY = Math.Clamp(savedY.Value, workAreaTop, maxY);
            return (clampedX, clampedY, clampedW, clampedH);
        }

        return CalculateCenteredPosition(workAreaLeft, workAreaTop, workAreaWidth, workAreaHeight, clampedW, clampedH);
    }
}
