using Moq;
using SwitchCast.Models;
using SwitchCast.Services;
using SwitchCast.Services.Capture;
using SwitchCast.Services.Media;
using SwitchCast.ViewModels;
using Xunit;

namespace SwitchCast.Tests.ViewModels;

public class RegionZoomTests
{
    [Fact]
    public void ZoomRegion_TryCreate_ValidatesAndRejectsTinyOrFullSelections()
    {
        Assert.False(ZoomRegion.TryCreate(0.1, 0.1, 0.01, 0.2, out _));
        Assert.False(ZoomRegion.TryCreate(0.0, 0.0, 1.0, 1.0, out _));

        Assert.True(ZoomRegion.TryCreate(0.25, 0.25, 0.5, 0.5, out var region));
        Assert.NotNull(region);
        Assert.True(region!.IsValid);
        Assert.Equal(2.0, region.ApproximateMagnification);
    }

    [Fact]
    public void PresentationCoordinator_SetAndResetZoom_AndResetsOnResolutionChange()
    {
        var stateService = new PresentationStateService();
        var mockWindowService = new Mock<IPresentationWindowService>();
        var mockCaptureCoordinator = new Mock<ICaptureCoordinator>();
        var mockOutputRenderer = new Mock<IPresentationOutputRenderer>();

        using var coordinator = new PresentationCoordinator(
            stateService,
            mockWindowService.Object,
            mockCaptureCoordinator.Object,
            mockOutputRenderer.Object,
            new Mock<IWindowActivationService>().Object,
            new Mock<IMediaPresentationService>().Object);

        Assert.False(coordinator.IsRegionZoomActive);

        Assert.True(ZoomRegion.TryCreate(0.1, 0.2, 0.4, 0.4, out var region));
        coordinator.SetZoomRegion(region);
        Assert.True(coordinator.IsRegionZoomActive);
        Assert.Equal(region, coordinator.ActiveZoomRegion);

        // Initial content size sets baseline
        mockOutputRenderer.Raise(r => r.ContentSizeChanged += null, mockOutputRenderer.Object, (1920, 1080));
        Assert.True(coordinator.IsRegionZoomActive);

        // Resolution change while zoomed resets zoom safely
        mockOutputRenderer.Raise(r => r.ContentSizeChanged += null, mockOutputRenderer.Object, (1280, 720));
        Assert.False(coordinator.IsRegionZoomActive);
        Assert.Null(coordinator.ActiveZoomRegion);
    }

    [Fact]
    public async Task PresentationCoordinator_StopPresentation_ResetsZoom()
    {
        var stateService = new PresentationStateService();
        var mockWindowService = new Mock<IPresentationWindowService>();
        var mockCaptureCoordinator = new Mock<ICaptureCoordinator>();
        var mockOutputRenderer = new Mock<IPresentationOutputRenderer>();

        using var coordinator = new PresentationCoordinator(
            stateService,
            mockWindowService.Object,
            mockCaptureCoordinator.Object,
            mockOutputRenderer.Object,
            new Mock<IWindowActivationService>().Object,
            new Mock<IMediaPresentationService>().Object);

        ZoomRegion.TryCreate(0.2, 0.2, 0.5, 0.5, out var region);
        coordinator.SetZoomRegion(region);
        Assert.True(coordinator.IsRegionZoomActive);

        await coordinator.StopPresentationAsync();
        Assert.False(coordinator.IsRegionZoomActive);
        Assert.Null(coordinator.ActiveZoomRegion);
    }

    [Fact]
    public void PresenterDockViewModel_RegionZoomState_ReflectsIdleVsPresentingAndActiveZoom()
    {
        var stateService = new PresentationStateService();
        var mockCoordinator = new Mock<IPresentationCoordinator>();
        var mockDockService = new Mock<IPresenterDockService>();

        var status = PresentationStatus.Idle;
        CaptureSource? active = null;
        ZoomRegion? zoom = null;

        mockCoordinator.SetupGet(c => c.Status).Returns(() => status);
        mockCoordinator.SetupGet(c => c.IsLive).Returns(() => status == PresentationStatus.Active);
        mockCoordinator.SetupGet(c => c.CurrentPresentationSource).Returns(() => active);
        mockCoordinator.SetupGet(c => c.ActiveZoomRegion).Returns(() => zoom);
        mockCoordinator.SetupGet(c => c.IsRegionZoomActive).Returns(() => zoom is { IsValid: true });

        var mockWindowService = new Mock<IPresentationWindowService>();
        var mockSettingsService = new Mock<IApplicationSettingsService>();
        mockSettingsService.SetupGet(s => s.CurrentSettings).Returns(new UserSettings());

        using var vm = new PresenterDockViewModel(
            mockCoordinator.Object,
            stateService,
            mockWindowService.Object,
            mockDockService.Object,
            mockSettingsService.Object);

        // Disabled when idle
        Assert.False(vm.CanUseRegionZoom);
        Assert.False(vm.RequestRegionZoomCommand.CanExecute(null));

        // Enabled when presenting
        status = PresentationStatus.Active;
        active = new WindowSource { Id = "win_1", Title = "Slides", WindowHandle = 1, IsAvailable = true };
        stateService.SetStatus(PresentationStatus.Active);
        stateService.SetActiveSource(active);
        mockCoordinator.Raise(c => c.PropertyChanged += null, new System.ComponentModel.PropertyChangedEventArgs(nameof(IPresentationCoordinator.Status)));

        Assert.True(vm.CanUseRegionZoom);
        Assert.True(vm.RequestRegionZoomCommand.CanExecute(null));

        // Zoom active shows Reset button
        ZoomRegion.TryCreate(0.1, 0.1, 0.5, 0.5, out zoom);
        mockCoordinator.Raise(c => c.PropertyChanged += null, new System.ComponentModel.PropertyChangedEventArgs(nameof(IPresentationCoordinator.IsRegionZoomActive)));

        Assert.True(vm.IsRegionZoomActive);
        Assert.True(vm.ResetRegionZoomCommand.CanExecute(null));

        vm.ResetRegionZoomCommand.Execute(null);
        mockCoordinator.Verify(c => c.ResetZoom(), Times.Once);
    }

    [Fact]
    public void ZoomRegion_ZoomInAndZoomOut_RespectBoundsAndCenter()
    {
        Assert.True(ZoomRegion.TryCreate(0.2, 0.2, 0.5, 0.5, out var region));
        Assert.NotNull(region);

        var zoomedIn = region!.ZoomIn(0.8);
        Assert.True(zoomedIn.Width < region.Width);
        Assert.True(zoomedIn.Height < region.Height);
        Assert.True(zoomedIn.X >= 0.0 && zoomedIn.X + zoomedIn.Width <= 1.0);
        Assert.True(zoomedIn.Y >= 0.0 && zoomedIn.Y + zoomedIn.Height <= 1.0);

        var zoomedOut = zoomedIn.ZoomOut(1.25);
        Assert.NotNull(zoomedOut);
        Assert.True(zoomedOut!.Width > zoomedIn.Width);

        // Expanding near full frame returns null (reset)
        Assert.True(ZoomRegion.TryCreate(0.05, 0.05, 0.9, 0.9, out var wide));
        Assert.Null(wide!.ZoomOut(1.25));
    }

    [Fact]
    public void PresenterDockViewModel_ZoomInOutAndEditCommands_UpdateZoomCorrectly()
    {
        var stateService = new PresentationStateService();
        var mockCoordinator = new Mock<IPresentationCoordinator>();
        var mockDockService = new Mock<IPresenterDockService>();
        var mockWindowService = new Mock<IPresentationWindowService>();
        var mockSettingsService = new Mock<IApplicationSettingsService>();
        mockSettingsService.SetupGet(s => s.CurrentSettings).Returns(new UserSettings());

        ZoomRegion.TryCreate(0.25, 0.25, 0.5, 0.5, out var zoom);
        var active = new WindowSource { Id = "win_1", Title = "Slides", WindowHandle = 1, IsAvailable = true };
        stateService.SetStatus(PresentationStatus.Active);
        stateService.SetActiveSource(active);

        mockCoordinator.SetupGet(c => c.Status).Returns(PresentationStatus.Active);
        mockCoordinator.SetupGet(c => c.IsLive).Returns(true);
        mockCoordinator.SetupGet(c => c.CurrentPresentationSource).Returns(active);
        mockCoordinator.SetupGet(c => c.ActiveZoomRegion).Returns(() => zoom);
        mockCoordinator.SetupGet(c => c.IsRegionZoomActive).Returns(() => zoom is { IsValid: true });
        mockCoordinator.Setup(c => c.SetZoomRegion(It.IsAny<ZoomRegion?>())).Callback<ZoomRegion?>(z => zoom = z);

        using var vm = new PresenterDockViewModel(
            mockCoordinator.Object,
            stateService,
            mockWindowService.Object,
            mockDockService.Object,
            mockSettingsService.Object);

        Assert.Equal(RegionZoomState.Zoomed, vm.ZoomState);
        Assert.True(vm.CanZoomIn);
        Assert.True(vm.CanZoomOut);

        bool? requestedEditMode = null;
        vm.RegionZoomRequested += (_, edit) => requestedEditMode = edit;

        vm.EditRegionCommand.Execute(null);
        Assert.True(requestedEditMode);

        vm.SelectRegionCommand.Execute(null);
        Assert.False(requestedEditMode);

        vm.ZoomInCommand.Execute(null);
        mockCoordinator.Verify(c => c.SetZoomRegion(It.Is<ZoomRegion>(r => r.Width < 0.5)), Times.Once);
    }

    [Fact]
    public void PresenterDockViewModel_ToolbarToggleAndPendingZoom_BehaveIndependentlyOfAppliedZoom()
    {
        var stateService = new PresentationStateService();
        var mockCoordinator = new Mock<IPresentationCoordinator>();
        var mockDockService = new Mock<IPresenterDockService>();
        var mockWindowService = new Mock<IPresentationWindowService>();
        var mockSettingsService = new Mock<IApplicationSettingsService>();
        mockSettingsService.SetupGet(s => s.CurrentSettings).Returns(new UserSettings());

        ZoomRegion? appliedZoom = null;
        var active = new WindowSource { Id = "win_1", Title = "Slides", WindowHandle = 1, IsAvailable = true };
        stateService.SetStatus(PresentationStatus.Active);
        stateService.SetActiveSource(active);

        mockCoordinator.SetupGet(c => c.Status).Returns(PresentationStatus.Active);
        mockCoordinator.SetupGet(c => c.IsLive).Returns(true);
        mockCoordinator.SetupGet(c => c.CurrentPresentationSource).Returns(active);
        mockCoordinator.SetupGet(c => c.ActiveZoomRegion).Returns(() => appliedZoom);
        mockCoordinator.SetupGet(c => c.IsRegionZoomActive).Returns(() => appliedZoom is { IsValid: true });
        mockCoordinator.Setup(c => c.SetZoomRegion(It.IsAny<ZoomRegion?>())).Callback<ZoomRegion?>(z => appliedZoom = z);

        using var vm = new PresenterDockViewModel(
            mockCoordinator.Object,
            stateService,
            mockWindowService.Object,
            mockDockService.Object,
            mockSettingsService.Object);

        bool toggleRaised = false;
        bool closeRaised = false;
        vm.RegionZoomToolbarToggleRequested += (_, _) => toggleRaised = true;
        vm.RegionZoomToolbarCloseRequested += (_, _) => closeRaised = true;

        vm.ToggleRegionZoomToolbarCommand.Execute(null);
        Assert.True(toggleRaised);

        // Setting PendingZoomRegion does not change applied zoom until ApplyPendingZoomCommand runs
        ZoomRegion.TryCreate(0.2, 0.2, 0.4, 0.4, out var pending);
        vm.PendingZoomRegion = pending;
        Assert.Null(appliedZoom);
        Assert.True(vm.CanApplyPendingZoom);

        vm.ApplyPendingZoomCommand.Execute(null);
        Assert.Equal(pending, appliedZoom);
        Assert.Null(vm.PendingZoomRegion);

        // Closing toolbar preserves applied zoom
        vm.CloseRegionZoomToolbarCommand.Execute(null);
        Assert.True(closeRaised);
        mockCoordinator.Verify(c => c.ResetZoom(), Times.Never);
    }

    [Fact]
    public void PresenterDockViewModel_ToggleRegionZoomToolbar_DelegatesToWindowCoordinator()
    {
        var stateService = new PresentationStateService();
        var mockCoordinator = new Mock<IPresentationCoordinator>();
        var mockDockService = new Mock<IPresenterDockService>();
        var mockWindowService = new Mock<IPresentationWindowService>();
        var mockSettingsService = new Mock<IApplicationSettingsService>();
        mockSettingsService.SetupGet(s => s.CurrentSettings).Returns(new UserSettings());
        var mockWindowCoordinator = new Mock<SwitchCast.Services.Presenter.IPresenterWindowCoordinator>();

        using var vm = new PresenterDockViewModel(
            mockCoordinator.Object,
            stateService,
            mockWindowService.Object,
            mockDockService.Object,
            mockSettingsService.Object,
            coordinator: mockWindowCoordinator.Object);

        vm.ToggleRegionZoomToolbarCommand.Execute(null);
        mockWindowCoordinator.Verify(w => w.ToggleWindow(SwitchCast.Models.Presenter.PresenterWindowKind.RegionZoom), Times.Once);

        vm.CloseRegionZoomToolbarCommand.Execute(null);
        mockWindowCoordinator.Verify(w => w.CloseWindow(SwitchCast.Models.Presenter.PresenterWindowKind.RegionZoom), Times.Once);
    }

    [Fact]
    public void PresenterDockViewModel_LockAndCancel_PreserveAppliedZoomAndBlockEdits()
    {
        var stateService = new PresentationStateService();
        var mockCoordinator = new Mock<IPresentationCoordinator>();
        var mockDockService = new Mock<IPresenterDockService>();
        var mockWindowService = new Mock<IPresentationWindowService>();
        var mockSettingsService = new Mock<IApplicationSettingsService>();
        mockSettingsService.SetupGet(s => s.CurrentSettings).Returns(new UserSettings());

        ZoomRegion.TryCreate(0.2, 0.2, 0.5, 0.5, out var appliedZoom);
        var active = new WindowSource { Id = "win_1", Title = "Chrome", WindowHandle = 1, IsAvailable = true };
        stateService.SetStatus(PresentationStatus.Active);
        stateService.SetActiveSource(active);

        mockCoordinator.SetupGet(c => c.Status).Returns(PresentationStatus.Active);
        mockCoordinator.SetupGet(c => c.IsLive).Returns(true);
        mockCoordinator.SetupGet(c => c.CurrentPresentationSource).Returns(active);
        mockCoordinator.SetupGet(c => c.ActiveZoomRegion).Returns(() => appliedZoom);
        mockCoordinator.SetupGet(c => c.IsRegionZoomActive).Returns(() => appliedZoom is { IsValid: true });
        mockCoordinator.Setup(c => c.SetZoomRegion(It.IsAny<ZoomRegion?>())).Callback<ZoomRegion?>(z => appliedZoom = z);

        using var vm = new PresenterDockViewModel(
            mockCoordinator.Object,
            stateService,
            mockWindowService.Object,
            mockDockService.Object,
            mockSettingsService.Object);

        int cancelCount = 0;
        vm.RegionZoomCancelRequested += (_, _) => cancelCount++;

        // Lock disables editing and requests overlay deactivation while preserving applied zoom
        Assert.True(vm.CanToggleRegionLock);
        Assert.True(vm.CanEditRegion);
        vm.ToggleRegionLockCommand.Execute(null);
        Assert.True(vm.IsRegionLocked);
        Assert.Equal(RegionZoomState.Locked, vm.ZoomState);
        Assert.False(vm.CanEditRegion);
        Assert.Equal(appliedZoom, vm.AppliedZoomRegion);
        Assert.Equal(1, cancelCount);

        // Unlock re-enables editing
        vm.ToggleRegionLockCommand.Execute(null);
        Assert.False(vm.IsRegionLocked);
        Assert.True(vm.CanEditRegion);
        Assert.Equal(RegionZoomState.Zoomed, vm.ZoomState);

        // Pending edit + Cancel discards pending without modifying applied zoom
        ZoomRegion.TryCreate(0.1, 0.1, 0.3, 0.3, out var pending);
        vm.PendingZoomRegion = pending;
        vm.CancelPendingZoomCommand.Execute(null);
        Assert.Null(vm.PendingZoomRegion);
        Assert.Equal(appliedZoom, vm.AppliedZoomRegion);
    }
}
