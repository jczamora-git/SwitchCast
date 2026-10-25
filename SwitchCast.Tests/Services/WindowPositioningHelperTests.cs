using SwitchCast.Services;
using Xunit;

namespace SwitchCast.Tests.Services;

public class WindowPositioningHelperTests
{
    [Fact]
    public void CalculateCenteredPosition_PrimaryMonitor1080p_TaskbarBottom_CalculatesCorrectCenter()
    {
        // 1920x1080 with 40px taskbar at bottom: WorkArea 1920x1040
        int workAreaLeft = 0;
        int workAreaTop = 0;
        int workAreaWidth = 1920;
        int workAreaHeight = 1040;
        int windowWidth = 1280;
        int windowHeight = 720;

        var (x, y, w, h) = WindowPositioningHelper.CalculateCenteredPosition(
            workAreaLeft, workAreaTop, workAreaWidth, workAreaHeight, windowWidth, windowHeight);

        Assert.Equal(320, x);  // 0 + (1920 - 1280) / 2
        Assert.Equal(160, y);  // 0 + (1040 - 720) / 2
        Assert.Equal(1280, w);
        Assert.Equal(720, h);

        // Verification of boundary containment
        Assert.True(x >= workAreaLeft);
        Assert.True(y >= workAreaTop);
        Assert.True(x + w <= workAreaLeft + workAreaWidth);
        Assert.True(y + h <= workAreaTop + workAreaHeight);
    }

    [Fact]
    public void CalculateCenteredPosition_SecondaryMonitorLeft_NegativeCoordinates_CentersCorrectly()
    {
        // Secondary monitor positioned to the left: Left=-1920, Top=0, Width=1920, Height=1080
        int workAreaLeft = -1920;
        int workAreaTop = 0;
        int workAreaWidth = 1920;
        int workAreaHeight = 1080;
        int windowWidth = 1280;
        int windowHeight = 720;

        var (x, y, w, h) = WindowPositioningHelper.CalculateCenteredPosition(
            workAreaLeft, workAreaTop, workAreaWidth, workAreaHeight, windowWidth, windowHeight);

        Assert.Equal(-1600, x); // -1920 + (1920 - 1280) / 2 = -1920 + 320 = -1600
        Assert.Equal(180, y);   // 0 + (1080 - 720) / 2 = 180
        Assert.Equal(1280, w);
        Assert.Equal(720, h);

        Assert.True(x >= workAreaLeft);
        Assert.True(y >= workAreaTop);
        Assert.True(x + w <= workAreaLeft + workAreaWidth);
        Assert.True(y + h <= workAreaTop + workAreaHeight);
    }

    [Fact]
    public void CalculateCenteredPosition_SecondaryMonitorAbove_NegativeTop_CentersCorrectly()
    {
        // Secondary monitor positioned above: Left=0, Top=-1080, Width=1920, Height=1080
        int workAreaLeft = 0;
        int workAreaTop = -1080;
        int workAreaWidth = 1920;
        int workAreaHeight = 1080;
        int windowWidth = 1280;
        int windowHeight = 720;

        var (x, y, w, h) = WindowPositioningHelper.CalculateCenteredPosition(
            workAreaLeft, workAreaTop, workAreaWidth, workAreaHeight, windowWidth, windowHeight);

        Assert.Equal(320, x);  // 0 + (1920 - 1280) / 2
        Assert.Equal(-900, y); // -1080 + (1080 - 720) / 2 = -1080 + 180 = -900
        Assert.Equal(1280, w);
        Assert.Equal(720, h);

        Assert.True(x >= workAreaLeft);
        Assert.True(y >= workAreaTop);
        Assert.True(x + w <= workAreaLeft + workAreaWidth);
        Assert.True(y + h <= workAreaTop + workAreaHeight);
    }

    [Fact]
    public void CalculateCenteredPosition_LowResolution1366x768_FitsCorrectly()
    {
        int workAreaLeft = 0;
        int workAreaTop = 0;
        int workAreaWidth = 1366;
        int workAreaHeight = 728; // Taskbar at 40px
        int windowWidth = 1280;
        int windowHeight = 720;

        var (x, y, w, h) = WindowPositioningHelper.CalculateCenteredPosition(
            workAreaLeft, workAreaTop, workAreaWidth, workAreaHeight, windowWidth, windowHeight);

        Assert.Equal(43, x); // (1366 - 1280) / 2 = 86 / 2 = 43
        Assert.Equal(4, y);  // (728 - 720) / 2 = 8 / 2 = 4
        Assert.Equal(1280, w);
        Assert.Equal(720, h);

        Assert.True(x >= workAreaLeft);
        Assert.True(y >= workAreaTop);
        Assert.True(x + w <= workAreaLeft + workAreaWidth);
        Assert.True(y + h <= workAreaTop + workAreaHeight);
    }

    [Fact]
    public void CalculateCenteredPosition_WhenWindowLargerThanWorkArea_ClampsToWorkArea()
    {
        // Work area smaller than requested size (e.g. 1024x600)
        int workAreaLeft = 0;
        int workAreaTop = 0;
        int workAreaWidth = 1024;
        int workAreaHeight = 600;
        int windowWidth = 1280;
        int windowHeight = 720;

        var (x, y, w, h) = WindowPositioningHelper.CalculateCenteredPosition(
            workAreaLeft, workAreaTop, workAreaWidth, workAreaHeight, windowWidth, windowHeight);

        Assert.Equal(0, x);
        Assert.Equal(0, y);
        Assert.Equal(1024, w);
        Assert.Equal(600, h);
    }

    [Theory]
    [InlineData(1.0, 1280, 720, 320, 160, 1280, 720)]
    [InlineData(1.25, 1600, 900, 160, 70, 1600, 900)]
    public void CalculateDpiScaledCenteredPosition_AppliesDpiScalingCorrectly(
        double scale,
        int expectedPixelWidth,
        int expectedPixelHeight,
        int expectedX,
        int expectedY,
        int expectedW,
        int expectedH)
    {
        int workAreaLeft = 0;
        int workAreaTop = 0;
        int workAreaWidth = 1920;
        int workAreaHeight = 1040;

        var (x, y, w, h) = WindowPositioningHelper.CalculateDpiScaledCenteredPosition(
            workAreaLeft, workAreaTop, workAreaWidth, workAreaHeight, 1280.0, 720.0, scale);

        Assert.Equal(expectedPixelWidth, w);
        Assert.Equal(expectedPixelHeight, h);
        Assert.Equal(expectedX, x);
        Assert.Equal(expectedY, y);
        Assert.Equal(expectedW, w);
        Assert.Equal(expectedH, h);
    }

    [Fact]
    public void CalculateDpiScaledCenteredPosition_On1440pWith125Dpi_CentersProperly()
    {
        // 2560x1440 with 40px taskbar -> 2560x1400 work area at 125% DPI scale
        int workAreaLeft = 0;
        int workAreaTop = 0;
        int workAreaWidth = 2560;
        int workAreaHeight = 1400;

        var (x, y, w, h) = WindowPositioningHelper.CalculateDpiScaledCenteredPosition(
            workAreaLeft, workAreaTop, workAreaWidth, workAreaHeight, 1280.0, 720.0, 1.25);

        // 1280 * 1.25 = 1600, 720 * 1.25 = 900
        Assert.Equal(1600, w);
        Assert.Equal(900, h);
        Assert.Equal(480, x); // (2560 - 1600) / 2 = 960 / 2 = 480
        Assert.Equal(250, y); // (1400 - 900) / 2 = 500 / 2 = 250
    }

    [Fact]
    public void Constants_HaveExpectedMinMainWindowDimensions()
    {
        Assert.Equal(1380.0, WindowPositioningHelper.DefaultMainWindowWidthDip);
        Assert.Equal(760.0, WindowPositioningHelper.DefaultMainWindowHeightDip);
        Assert.Equal(1000.0, WindowPositioningHelper.MinMainWindowWidthDip);
        Assert.Equal(620.0, WindowPositioningHelper.MinMainWindowHeightDip);
        Assert.Equal(1200.0, WindowPositioningHelper.CompactNavThresholdWidthDip);
    }

    [Theory]
    [InlineData(1380.0, 1.0, 1380)]
    [InlineData(760.0, 1.0, 760)]
    [InlineData(1380.0, 1.25, 1725)]
    [InlineData(760.0, 1.25, 950)]
    [InlineData(1380.0, 1.5, 2070)]
    [InlineData(760.0, 1.5, 1140)]
    [InlineData(1380.0, 0.0, 1380)] // Non-positive falls back to 1.0
    public void ScaleDipToPixels_ScalesAndRoundsCorrectly(double dip, double scale, int expectedPixels)
    {
        int result = WindowPositioningHelper.ScaleDipToPixels(dip, scale);
        Assert.Equal(expectedPixels, result);
    }

    [Fact]
    public void ClampToWorkArea_WithinBounds_ReturnsOriginalDimensions()
    {
        var (w, h) = WindowPositioningHelper.ClampToWorkArea(1380, 760, 1920, 1040);
        Assert.Equal(1380, w);
        Assert.Equal(760, h);
    }

    [Fact]
    public void ClampToWorkArea_ExceedingBounds_ClampsToWorkArea()
    {
        var (w, h) = WindowPositioningHelper.ClampToWorkArea(2070, 1140, 1920, 1040);
        Assert.Equal(1920, w);
        Assert.Equal(1040, h);
    }

    [Fact]
    public void CalculateEffectiveMinTrackSize_SmallMonitor_ClampsMinTrackSizeToWorkArea()
    {
        // On a scaled display, min size 1000x620 at 150% DPI = 1500x930, which exceeds 1366x728 work area.
        var (minW, minH) = WindowPositioningHelper.CalculateEffectiveMinTrackSize(
            WindowPositioningHelper.MinMainWindowWidthDip,
            WindowPositioningHelper.MinMainWindowHeightDip,
            1.5,
            1366,
            728);

        Assert.Equal(1366, minW);
        Assert.Equal(728, minH);
    }

    [Fact]
    public void CalculateStartupSize_SavedSizeSmallerThanMinimum_ClampsUpToMinimum()
    {
        // User had saved an old small size like 800x500 at 100% scale
        var (w, h) = WindowPositioningHelper.CalculateStartupSize(
            desiredWidthDip: 800.0,
            desiredHeightDip: 500.0,
            minWidthDip: 1000.0,
            minHeightDip: 620.0,
            dpiScale: 1.0,
            workAreaWidth: 1920,
            workAreaHeight: 1040);

        Assert.Equal(1000, w);
        Assert.Equal(620, h);
    }

    [Theory]
    // 1920x1040 (Full HD)
    [InlineData(1920, 1040, 1.0, 1380, 760, 1380.0, 760.0, 1000, 620, 1000.0, 620.0)]
    [InlineData(1920, 1040, 1.25, 1632, 884, 1305.6, 707.2, 1250, 775, 1000.0, 620.0)]
    [InlineData(1920, 1040, 1.5, 1632, 930, 1088.0, 620.0, 1500, 930, 1000.0, 620.0)]
    [InlineData(1920, 1040, 1.75, 1750, 1040, 1000.0, 594.2857142857143, 1750, 1040, 1000.0, 594.2857142857143)]
    // 1366x728
    [InlineData(1366, 728, 1.0, 1161, 620, 1161.0, 620.0, 1000, 620, 1000.0, 620.0)]
    [InlineData(1366, 728, 1.25, 1250, 728, 1000.0, 582.4, 1250, 728, 1000.0, 582.4)]
    [InlineData(1366, 728, 1.5, 1366, 728, 910.6666666666666, 485.3333333333333, 1366, 728, 910.6666666666666, 485.3333333333333)]
    [InlineData(1366, 728, 1.75, 1366, 728, 780.5714285714286, 416.0, 1366, 728, 780.5714285714286, 416.0)]
    // 1280x720
    [InlineData(1280, 720, 1.0, 1088, 620, 1088.0, 620.0, 1000, 620, 1000.0, 620.0)]
    [InlineData(1280, 720, 1.25, 1250, 720, 1000.0, 576.0, 1250, 720, 1000.0, 576.0)]
    [InlineData(1280, 720, 1.5, 1280, 720, 853.3333333333334, 480.0, 1280, 720, 853.3333333333334, 480.0)]
    [InlineData(1280, 720, 1.75, 1280, 720, 731.4285714285714, 411.42857142857144, 1280, 720, 731.4285714285714, 411.42857142857144)]
    public void CalculateDefaultAndEffectiveMinimum_MatrixCases(
        int workAreaW,
        int workAreaH,
        double scale,
        int expectedDefaultPxW,
        int expectedDefaultPxH,
        double expectedDefaultDipW,
        double expectedDefaultDipH,
        int expectedMinPxW,
        int expectedMinPxH,
        double expectedMinDipW,
        double expectedMinDipH)
    {
        var (minPxW, minPxH) = WindowPositioningHelper.CalculateEffectiveMinTrackSize(
            WindowPositioningHelper.MinMainWindowWidthDip,
            WindowPositioningHelper.MinMainWindowHeightDip,
            scale,
            workAreaW,
            workAreaH);

        var (minDipW, minDipH) = WindowPositioningHelper.CalculateEffectiveMinTrackSizeDip(
            WindowPositioningHelper.MinMainWindowWidthDip,
            WindowPositioningHelper.MinMainWindowHeightDip,
            scale,
            workAreaW,
            workAreaH);

        var (defPxW, defPxH) = WindowPositioningHelper.CalculateDefaultWindowSize(
            WindowPositioningHelper.DefaultMainWindowWidthDip,
            WindowPositioningHelper.DefaultMainWindowHeightDip,
            WindowPositioningHelper.MinMainWindowWidthDip,
            WindowPositioningHelper.MinMainWindowHeightDip,
            scale,
            workAreaW,
            workAreaH);

        var (defDipW, defDipH) = WindowPositioningHelper.CalculateDefaultWindowSizeDip(
            WindowPositioningHelper.DefaultMainWindowWidthDip,
            WindowPositioningHelper.DefaultMainWindowHeightDip,
            WindowPositioningHelper.MinMainWindowWidthDip,
            WindowPositioningHelper.MinMainWindowHeightDip,
            scale,
            workAreaW,
            workAreaH);

        Assert.Equal(expectedMinPxW, minPxW);
        Assert.Equal(expectedMinPxH, minPxH);
        Assert.Equal(expectedMinDipW, minDipW, 4);
        Assert.Equal(expectedMinDipH, minDipH, 4);

        Assert.Equal(expectedDefaultPxW, defPxW);
        Assert.Equal(expectedDefaultPxH, defPxH);
        Assert.Equal(expectedDefaultDipW, defDipW, 4);
        Assert.Equal(expectedDefaultDipH, defDipH, 4);

        // Guarantees: default is never smaller than effective minimum
        Assert.True(defPxW >= minPxW);
        Assert.True(defPxH >= minPxH);
        // Guarantees: both default and min never exceed work area
        Assert.True(defPxW <= workAreaW);
        Assert.True(defPxH <= workAreaH);
        Assert.True(minPxW <= workAreaW);
        Assert.True(minPxH <= workAreaH);
    }

    [Fact]
    public void CalculateStartupSize_SavedSizeLargerThanMinimum_PreservesLargerSize()
    {
        var (w, h) = WindowPositioningHelper.CalculateStartupSize(
            desiredWidthDip: 1600.0,
            desiredHeightDip: 900.0,
            minWidthDip: 1380.0,
            minHeightDip: 760.0,
            dpiScale: 1.0,
            workAreaWidth: 1920,
            workAreaHeight: 1040);

        Assert.Equal(1600, w);
        Assert.Equal(900, h);
    }

    [Fact]
    public void CalculateStartupBounds_WithoutSavedCoordinates_CentersInWorkArea()
    {
        var (x, y, w, h) = WindowPositioningHelper.CalculateStartupBounds(
            workAreaLeft: 0,
            workAreaTop: 0,
            workAreaWidth: 1920,
            workAreaHeight: 1040,
            width: 1380,
            height: 760,
            savedX: null,
            savedY: null);

        Assert.Equal((1920 - 1380) / 2, x); // 270
        Assert.Equal((1040 - 760) / 2, y);  // 140
        Assert.Equal(1380, w);
        Assert.Equal(760, h);
    }

    [Fact]
    public void CalculateStartupBounds_WithSavedCoordinates_ClampsWithinWorkArea()
    {
        // Saved position is partially off the bottom-right of a 1920x1040 work area
        var (x, y, w, h) = WindowPositioningHelper.CalculateStartupBounds(
            workAreaLeft: 0,
            workAreaTop: 0,
            workAreaWidth: 1920,
            workAreaHeight: 1040,
            width: 1380,
            height: 760,
            savedX: 1800,
            savedY: 900);

        // Max valid X is 1920 - 1380 = 540
        // Max valid Y is 1040 - 760 = 280
        Assert.Equal(540, x);
        Assert.Equal(280, y);
        Assert.Equal(1380, w);
        Assert.Equal(760, h);
    }

    [Fact]
    public void CalculateStartupBounds_NegativeSecondaryMonitor_ClampsCorrectly()
    {
        // Secondary monitor: Left = -1920, Top = 0, Width = 1920, Height = 1080
        var (x, y, w, h) = WindowPositioningHelper.CalculateStartupBounds(
            workAreaLeft: -1920,
            workAreaTop: 0,
            workAreaWidth: 1920,
            workAreaHeight: 1080,
            width: 1380,
            height: 760,
            savedX: -2000, // Too far left
            savedY: -50);  // Too far top

        Assert.Equal(-1920, x);
        Assert.Equal(0, y);
        Assert.Equal(1380, w);
        Assert.Equal(760, h);
    }
}
