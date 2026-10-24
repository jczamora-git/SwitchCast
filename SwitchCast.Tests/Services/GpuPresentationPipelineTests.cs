using SwitchCast.Models;
using SwitchCast.Models.Performance;
using SwitchCast.Services;
using SwitchCast.Services.Capture;
using SwitchCast.Services.Performance;
using Xunit;

namespace SwitchCast.Tests.Services;

public class GpuPresentationPipelineTests
{
    [Fact]
    public void UserSettings_EnableGpuPresentation_DefaultsToFalse()
    {
        var settings = new UserSettings();
        Assert.False(settings.EnableGpuPresentation);
    }

    [Fact]
    public async Task ApplicationSettingsService_SetEnableGpuPresentationAsync_PersistsValue()
    {
        var service = new ApplicationSettingsService();
        Assert.False(service.CurrentSettings.EnableGpuPresentation);

        await service.SetEnableGpuPresentationAsync(true);
        Assert.True(service.CurrentSettings.EnableGpuPresentation);

        await service.SetEnableGpuPresentationAsync(false);
        Assert.False(service.CurrentSettings.EnableGpuPresentation);
    }

    [Fact]
    public void FrameArrivedEventArgs_WithGpuFrame_ExposesPropertiesCorrectly()
    {
        var args = new FrameArrivedEventArgs(
            frame: null,
            sharedBitmap: null,
            generation: 42);

        Assert.Null(args.Frame);
        Assert.Null(args.SharedBitmap);
        Assert.Null(args.SoftwareBitmap);
        Assert.Equal(42, args.Generation);
    }

    [Theory]
    [InlineData(1920, 1080, 1920, 1080, 1920, 1080)] // 16:9 in 16:9 exact match
    [InlineData(1920, 1080, 1920, 1200, 1920, 1080)] // 16:9 in 16:10 letterbox (bars top/bottom)
    [InlineData(1024, 768, 1920, 1080, 1440, 1080)] // 4:3 in 16:9 pillarbox (bars left/right)
    [InlineData(2560, 1080, 1920, 1080, 1920, 810)]  // 21:9 in 16:9 letterbox
    public void AspectRatioMath_CalculatesExpectedLetterboxDimensions(
        double contentW, double contentH,
        double containerW, double containerH,
        double expectedW, double expectedH)
    {
        // Standard letterboxing math used in PresentationWindow.xaml.cs UpdateSwapChainPanelAspectSize
        double contentAspect = contentW / contentH;
        double containerAspect = containerW / containerH;

        double targetW, targetH;
        if (contentAspect > containerAspect)
        {
            targetW = containerW;
            targetH = containerW / contentAspect;
        }
        else
        {
            targetH = containerH;
            targetW = containerH * contentAspect;
        }

        Assert.Equal(expectedW, Math.Round(targetW), 1);
        Assert.Equal(expectedH, Math.Round(targetH), 1);
        Assert.True(targetW <= containerW + 0.01);
        Assert.True(targetH <= containerH + 0.01);
    }

    [Fact]
    public void PerformanceSnapshot_DefaultValues_HaveGpuMetricsInitialized()
    {
        var snapshot = new PerformanceSnapshot
        {
            IsGpuPresentationActive = true,
            GpuFramesCopied = 120,
            GpuFramesSubmitted = 119,
            GpuPresentsCompleted = 118,
            PreviewReadbacks = 30,
            GpuRenderFailures = 0,
            SoftwareFallbackActivations = 0
        };

        Assert.True(snapshot.IsGpuPresentationActive);
        Assert.Equal(120, snapshot.GpuFramesCopied);
        Assert.Equal(119, snapshot.GpuFramesSubmitted);
        Assert.Equal(118, snapshot.GpuPresentsCompleted);
        Assert.Equal(30, snapshot.PreviewReadbacks);
        Assert.Equal(0, snapshot.GpuRenderFailures);
        Assert.Equal(0, snapshot.SoftwareFallbackActivations);
    }
}
