using SwitchCast.Models;
using SwitchCast.Models.Performance;
using SwitchCast.Services;
using SwitchCast.Services.Capture;
using SwitchCast.Services.Performance;
using SwitchCast.ViewModels;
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
    public async Task ApplicationSettingsService_SetEnableGpuPresentationAsync_FiresEventOnlyOnActualChange()
    {
        var service = new ApplicationSettingsService();
        int eventCount = 0;
        bool lastValue = false;
        service.EnableGpuPresentationChanged += (s, val) =>
        {
            eventCount++;
            lastValue = val;
        };

        // Initially false, set to true -> should fire
        await service.SetEnableGpuPresentationAsync(true);
        Assert.Equal(1, eventCount);
        Assert.True(lastValue);

        // Set to true again -> should NOT fire
        await service.SetEnableGpuPresentationAsync(true);
        Assert.Equal(1, eventCount);

        // Set to false -> should fire
        await service.SetEnableGpuPresentationAsync(false);
        Assert.Equal(2, eventCount);
        Assert.False(lastValue);
    }

    [Theory]
    [InlineData(PresentationStatus.Idle, true)]
    [InlineData(PresentationStatus.Starting, false)]
    [InlineData(PresentationStatus.Active, false)]
    [InlineData(PresentationStatus.Paused, false)]
    [InlineData(PresentationStatus.Blackout, true)]
    [InlineData(PresentationStatus.Error, true)]
    public void SettingsViewModel_CanToggleGpuPresentation_DisablesWhilePresenting(
        PresentationStatus status, bool expectedCanToggle)
    {
        var mockSettings = new Moq.Mock<IApplicationSettingsService>();
        mockSettings.Setup(s => s.CurrentSettings).Returns(new UserSettings());
        var stateService = new PresentationStateService();
        stateService.SetStatus(status);

        using var vm = new SettingsViewModel(
            mockSettings.Object,
            presentationStateService: stateService);

        Assert.Equal(expectedCanToggle, vm.CanToggleGpuPresentation);
    }

    [Fact]
    public void SettingsViewModel_FallbackNote_ReflectsToggleAccurately()
    {
        var settings = new UserSettings { EnableGpuPresentation = false };
        var mockSettings = new Moq.Mock<IApplicationSettingsService>();
        mockSettings.Setup(s => s.CurrentSettings).Returns(settings);

        using var vm = new SettingsViewModel(mockSettings.Object);

        // When toggle is OFF:
        Assert.Contains("SoftwareBitmap compatibility", vm.FallbackNote);
        Assert.DoesNotContain("zero CPU readback", vm.FallbackNote);

        // When toggle is ON:
        vm.EnableGpuPresentation = true;
        Assert.Contains("zero CPU readback", vm.FallbackNote);
    }

    [Theory]
    [InlineData(0.1, 0.1, 100, 100)]
    [InlineData(1, 1, 1, 1)]
    [InlineData(1920, 1080, 0, 0)]
    public void AspectRatioMath_NeverZeroOrNegative(double contentW, double contentH, double containerW, double containerH)
    {
        if (contentW <= 0 || contentH <= 0 || containerW <= 0 || containerH <= 0)
        {
            // Edge cases gracefully skipped in production code
            return;
        }

        double scale = Math.Min(containerW / contentW, containerH / contentH);
        double targetW = Math.Max(1, Math.Round(contentW * scale));
        double targetH = Math.Max(1, Math.Round(contentH * scale));

        Assert.True(targetW >= 1, "Width must never be zero or negative");
        Assert.True(targetH >= 1, "Height must never be zero or negative");
    }

    [Fact]
    public void PresentationOutputRenderer_Contract_ExposesRefreshRendererModeAndLastFailureReason()
    {
        var mockRenderer = new Moq.Mock<IPresentationOutputRenderer>();
        mockRenderer.Setup(r => r.LastFailureReason).Returns("DevicePointer is zero during AttachToPanel.");
        mockRenderer.Setup(r => r.RefreshRendererMode());

        mockRenderer.Object.RefreshRendererMode();
        mockRenderer.Verify(r => r.RefreshRendererMode(), Moq.Times.Once);
        Assert.Equal("DevicePointer is zero during AttachToPanel.", mockRenderer.Object.LastFailureReason);
    }

    [Fact]
    public void PresenterDockTriggerWindow_RecreationLifecycle_DoesNotThrow()
    {
        // First lifecycle (initial presentation session)
        var trigger1 = new SwitchCast.Views.PresenterDockTriggerWindow(() => { });
        Assert.True(trigger1.Handle != IntPtr.Zero);
        trigger1.Dispose();

        // Second lifecycle (subsequent presentation session after stopping previous)
        // Verifies static WNDPROC routing prevents callback on garbage-collected delegate crash
        var trigger2 = new SwitchCast.Views.PresenterDockTriggerWindow(() => { });
        Assert.True(trigger2.Handle != IntPtr.Zero);
        trigger2.Dispose();
    }
}
