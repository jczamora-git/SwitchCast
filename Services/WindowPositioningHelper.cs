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
    /// Default minimum width in DIPs for the primary SwitchCast application window.
    /// </summary>
    public const double MinMainWindowWidthDip = 1380.0;

    /// <summary>
    /// Default minimum height in DIPs for the primary SwitchCast application window.
    /// </summary>
    public const double MinMainWindowHeightDip = 760.0;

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
        double effectiveWidthDip = Math.Max(desiredWidthDip, minWidthDip);
        double effectiveHeightDip = Math.Max(desiredHeightDip, minHeightDip);
        return CalculateClampedDimensions(effectiveWidthDip, effectiveHeightDip, dpiScale, workAreaWidth, workAreaHeight);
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
