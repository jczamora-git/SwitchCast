using Moq;
using SwitchCast.Models;
using SwitchCast.Services;
using SwitchCast.Services.Capture;
using SwitchCast.Services.Presenter;
using SwitchCast.Models.Presenter;
using SwitchCast.ViewModels;
using Xunit;

namespace SwitchCast.Tests.ViewModels;

public class DashboardViewModelTests
{
    private readonly Mock<IPresentationStateService> _mockStateService;
    private readonly Mock<INavigationService> _mockNavigationService;
    private readonly Mock<ICaptureCoordinator> _mockCaptureCoordinator;
    private readonly Mock<IPresentationCoordinator> _mockPresentationCoordinator;

    public DashboardViewModelTests()
    {
        _mockStateService = new Mock<IPresentationStateService>();
        _mockNavigationService = new Mock<INavigationService>();
        _mockCaptureCoordinator = new Mock<ICaptureCoordinator>();
        _mockPresentationCoordinator = new Mock<IPresentationCoordinator>();

        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Idle);
        _mockStateService.SetupGet(s => s.ActiveSource).Returns((CaptureSource?)null);
        _mockStateService.SetupGet(s => s.SelectedSourceCount).Returns(0);
        _mockStateService.SetupGet(s => s.SelectedSources).Returns(new List<CaptureSource>());

        _mockCaptureCoordinator.SetupGet(c => c.State).Returns(CaptureState.Idle);
        _mockCaptureCoordinator.SetupGet(c => c.CurrentPreviewSource).Returns((CaptureSource?)null);

        _mockPresentationCoordinator.SetupGet(p => p.Status).Returns(PresentationStatus.Idle);
        _mockPresentationCoordinator.SetupGet(p => p.IsOutputWindowOpen).Returns(false);
        _mockPresentationCoordinator.SetupGet(p => p.IsLive).Returns(false);
        _mockPresentationCoordinator.SetupGet(p => p.IsPaused).Returns(false);
        _mockPresentationCoordinator.SetupGet(p => p.IsBlackout).Returns(false);
        _mockPresentationCoordinator.SetupGet(p => p.CurrentPresentationSource).Returns((CaptureSource?)null);
    }

    [Fact]
    public void InitialProperties_ReflectPresentationAndCaptureState()
    {
        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        Assert.Equal(PresentationStatus.Idle, vm.Status);
        Assert.Equal("Not Started", vm.StatusDisplayText);
        Assert.Equal("None", vm.ActiveSourceTitle);
        Assert.Equal(0, vm.SelectedSourceCount);
        Assert.False(vm.HasSelectedSources);
        Assert.False(vm.HasActiveSource);
        Assert.Equal(CaptureState.Idle, vm.CaptureState);
        Assert.True(vm.IsCaptureIdle);
        Assert.False(vm.IsCapturing);
        Assert.False(vm.IsStartingCapture);
        Assert.False(vm.IsOutputWindowOpen);
        Assert.Equal("Window Closed", vm.PresentationOutputStatusText);
        Assert.Equal("Start Presenting", vm.PresentationButtonText);
        Assert.Equal("\uE768", vm.PresentationButtonGlyph);
    }

    [Fact]
    public async Task StartPreviewCommand_CallsCaptureCoordinatorStartPreview()
    {
        var source = new WindowSource { Id = "win-1", Title = "Chrome", IsAvailable = true };
        _mockStateService.SetupGet(s => s.SelectedSources).Returns(new List<CaptureSource> { source });
        _mockStateService.SetupGet(s => s.SelectedSourceCount).Returns(1);

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object)
        {
            SelectedPreviewSource = source
        };

        await vm.StartPreviewCommand.ExecuteAsync(null);

        _mockCaptureCoordinator.Verify(c => c.StartPreviewAsync(source), Times.Once);
    }

    [Fact]
    public async Task StopPreviewCommand_CallsCaptureCoordinatorStopPreview()
    {
        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        await vm.StopPreviewCommand.ExecuteAsync(null);

        _mockCaptureCoordinator.Verify(c => c.StopPreviewAsync(), Times.Once);
    }

    [Fact]
    public async Task SwitchPreviewSourceCommand_CallsCaptureCoordinatorSwitchPreview()
    {
        var source1 = new WindowSource { Id = "win-1", Title = "Chrome", IsAvailable = true };
        var source2 = new WindowSource { Id = "win-2", Title = "VS Code", IsAvailable = true };

        _mockCaptureCoordinator.SetupGet(c => c.State).Returns(CaptureState.Capturing);

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        await vm.SwitchPreviewSourceCommand.ExecuteAsync(source2);

        _mockCaptureCoordinator.Verify(c => c.SwitchPreviewSourceAsync(source2), Times.Once);
        Assert.Equal(source2, vm.SelectedPreviewSource);
    }

    [Fact]
    public async Task OpenPresentationWindowCommand_CallsPresentationCoordinator()
    {
        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        await vm.OpenPresentationWindowCommand.ExecuteAsync(null);

        _mockPresentationCoordinator.Verify(p => p.OpenOutputWindowAsync(), Times.Once);
    }

    [Fact]
    public async Task StartPresentationCommand_CallsPresentationCoordinator()
    {
        var source = new WindowSource { Id = "win-1", Title = "Chrome", IsAvailable = true };
        _mockStateService.SetupGet(s => s.SelectedSources).Returns(new List<CaptureSource> { source });
        _mockStateService.SetupGet(s => s.SelectedSourceCount).Returns(1);

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object)
        {
            SelectedPresentationSource = source
        };

        await vm.StartPresentationCommand.ExecuteAsync(null);

        _mockPresentationCoordinator.Verify(p => p.StartPresentationAsync(source), Times.Once);
    }

    [Fact]
    public async Task TogglePauseCommand_WhenLive_PausesPresentation()
    {
        _mockPresentationCoordinator.SetupGet(p => p.IsLive).Returns(true);
        _mockPresentationCoordinator.SetupGet(p => p.IsPaused).Returns(false);

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        await vm.TogglePauseCommand.ExecuteAsync(null);

        _mockPresentationCoordinator.Verify(p => p.PausePresentationAsync(), Times.Once);
    }

    [Fact]
    public async Task TogglePauseCommand_WhenPaused_ResumesPresentation()
    {
        _mockPresentationCoordinator.SetupGet(p => p.IsPaused).Returns(true);

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        await vm.TogglePauseCommand.ExecuteAsync(null);

        _mockPresentationCoordinator.Verify(p => p.ResumePresentationAsync(), Times.Once);
    }

    [Fact]
    public async Task ToggleBlackoutCommand_CallsPresentationCoordinator()
    {
        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        await vm.ToggleBlackoutCommand.ExecuteAsync(null);

        _mockPresentationCoordinator.Verify(p => p.ToggleBlackoutAsync(), Times.Once);
    }

    [Fact]
    public void VisibilityProperties_CalculateCorrectly()
    {
        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        // When Idle with 0 selected sources
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.EmptyWorkspaceVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.ReadyToPreviewVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.LivePreviewVisibility);

        // When Capturing
        _mockCaptureCoordinator.SetupGet(c => c.State).Returns(CaptureState.Capturing);
        // Trigger notification
        _mockCaptureCoordinator.Raise(c => c.PropertyChanged += null, new System.ComponentModel.PropertyChangedEventArgs(nameof(ICaptureCoordinator.State)));

        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.LivePreviewVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.EmptyWorkspaceVisibility);
    }

    [Fact]
    public void NavigateToSourcesCommand_CallsNavigationService()
    {
        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        vm.NavigateToSourcesCommand.Execute(null);

        _mockNavigationService.Verify(n => n.NavigateTo(It.Is<Type>(t => t.Name == "SourcesPage"), null), Times.Once);
    }

    [Fact]
    public void SourceSelectorEmptyState_WhenZeroSources_CalculatesExpectedProperties()
    {
        _mockStateService.SetupGet(s => s.SelectedSourceCount).Returns(0);
        _mockStateService.SetupGet(s => s.SelectedSources).Returns(new List<CaptureSource>());

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        Assert.False(vm.HasSelectedSources);
        Assert.True(vm.HasNoSelectedSources);
        Assert.Equal("No queued sources", vm.SourceSelectorPlaceholderText);
        Assert.False(vm.CanStartPresentation);
        Assert.Equal("Add a presentation source first.", vm.StartPresentingTooltip);
    }

    [Fact]
    public void SourceSelectorState_WhenSourcesQueued_EnablesStartPresentation()
    {
        var source = new WindowSource { Id = "win-1", Title = "PowerPoint", IsAvailable = true };
        _mockStateService.SetupGet(s => s.SelectedSourceCount).Returns(1);
        _mockStateService.SetupGet(s => s.SelectedSources).Returns(new List<CaptureSource> { source });

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        Assert.True(vm.HasSelectedSources);
        Assert.False(vm.HasNoSelectedSources);
        Assert.Equal("Select target source...", vm.SourceSelectorPlaceholderText);
        Assert.True(vm.CanStartPresentation);
        Assert.Equal("Start Live Presentation", vm.StartPresentingTooltip);
    }

    [Fact]
    public void SourceSelectorState_WhenQueueTransitionFromOneToZero_ReturnsToEmptyState()
    {
        var sourceList = new List<CaptureSource> { new WindowSource { Id = "win-1", Title = "PowerPoint", IsAvailable = true } };
        _mockStateService.SetupGet(s => s.SelectedSourceCount).Returns(1);
        _mockStateService.SetupGet(s => s.SelectedSources).Returns(sourceList);

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        Assert.True(vm.HasSelectedSources);

        // Transition to 0
        sourceList.Clear();
        _mockStateService.SetupGet(s => s.SelectedSourceCount).Returns(0);
        _mockStateService.Raise(s => s.PropertyChanged += null, new System.ComponentModel.PropertyChangedEventArgs(nameof(IPresentationStateService.SelectedSourceCount)));

        Assert.False(vm.HasSelectedSources);
        Assert.True(vm.HasNoSelectedSources);
        Assert.Equal("No queued sources", vm.SourceSelectorPlaceholderText);
        Assert.False(vm.CanStartPresentation);
        Assert.Equal("Add a presentation source first.", vm.StartPresentingTooltip);
    }

    [Fact]
    public void PresentationButton_GlyphAndText_ReflectsAuthoritativePresentationState()
    {
        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        // 1. Idle state: Play icon + Start Presenting
        Assert.False(vm.HasActivePresentation);
        Assert.Equal("Start Presenting", vm.PresentationButtonText);
        Assert.Equal("\uE768", vm.PresentationButtonGlyph);

        // 2. Active/Live state: Stop square icon + Stop Presenting
        _mockPresentationCoordinator.SetupGet(p => p.IsLive).Returns(true);
        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Active);
        _mockStateService.Raise(s => s.PropertyChanged += null, new System.ComponentModel.PropertyChangedEventArgs(nameof(IPresentationStateService.Status)));

        Assert.True(vm.HasActivePresentation);
        Assert.Equal("Stop Presenting", vm.PresentationButtonText);
        Assert.Equal("\uE71A", vm.PresentationButtonGlyph);

        // 3. Paused state: Stop square icon + Stop Presenting
        _mockPresentationCoordinator.SetupGet(p => p.IsLive).Returns(false);
        _mockPresentationCoordinator.SetupGet(p => p.IsPaused).Returns(true);
        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Paused);
        _mockStateService.Raise(s => s.PropertyChanged += null, new System.ComponentModel.PropertyChangedEventArgs(nameof(IPresentationStateService.Status)));

        Assert.True(vm.HasActivePresentation);
        Assert.Equal("Stop Presenting", vm.PresentationButtonText);
        Assert.Equal("\uE71A", vm.PresentationButtonGlyph);

        // 4. Blackout state: Stop square icon + Stop Presenting
        _mockPresentationCoordinator.SetupGet(p => p.IsPaused).Returns(false);
        _mockPresentationCoordinator.SetupGet(p => p.IsBlackout).Returns(true);
        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Blackout);
        _mockStateService.Raise(s => s.PropertyChanged += null, new System.ComponentModel.PropertyChangedEventArgs(nameof(IPresentationStateService.Status)));

        Assert.True(vm.HasActivePresentation);
        Assert.Equal("Stop Presenting", vm.PresentationButtonText);
        Assert.Equal("\uE71A", vm.PresentationButtonGlyph);

        // 5. Stopped / Idle state: Play icon + Start Presenting
        _mockPresentationCoordinator.SetupGet(p => p.IsBlackout).Returns(false);
        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Idle);
        _mockStateService.Raise(s => s.PropertyChanged += null, new System.ComponentModel.PropertyChangedEventArgs(nameof(IPresentationStateService.Status)));

        Assert.False(vm.HasActivePresentation);
        Assert.Equal("Start Presenting", vm.PresentationButtonText);
        Assert.Equal("\uE768", vm.PresentationButtonGlyph);
    }

    [Fact]
    public void DashboardViewModel_DoesNotExposeOrTriggerCrashBannerOnStartup()
    {
        var mockErrorReporting = new Mock<SwitchCast.Services.Diagnostics.IErrorReportingService>();
        var incident = new SwitchCast.Models.Diagnostics.DiagnosticIncident
        {
            Id = "SC-HISTORICAL-01",
            SafeMessage = "Old crash on disk",
            Severity = SwitchCast.Models.Diagnostics.DiagnosticSeverity.Critical
        };
        mockErrorReporting.Setup(r => r.GetPreviousCrashReports()).Returns(new List<SwitchCast.Models.Diagnostics.DiagnosticIncident> { incident });

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object,
            reportingService: mockErrorReporting.Object);

        // Crash banners are removed from Dashboard; DashboardViewModel does not query or pop up banners on initialization
        mockErrorReporting.Verify(r => r.GetPreviousCrashReports(), Times.Never);
    }

    [Fact]
    public void ResolveAuthoritativeStartSource_WhenSelectedSourcesEmpty_ResolvesSelectedPreviewSource()
    {
        var previewSource = new WindowSource { Id = "win-preview", Title = "Preview Window", IsAvailable = true };
        _mockCaptureCoordinator.SetupGet(c => c.CurrentPreviewSource).Returns(previewSource);

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object)
        {
            SelectedPreviewSource = previewSource
        };

        var resolved = vm.ResolveAuthoritativeStartSource();

        Assert.NotNull(resolved);
        Assert.Equal("win-preview", resolved.Id);
    }

    [Fact]
    public void CanStartPresentation_WhenPreviewSourceAvailable_ReturnsTrueEvenIfNoSelectedSources()
    {
        var previewSource = new WindowSource { Id = "win-preview", Title = "Preview Window", IsAvailable = true };
        _mockCaptureCoordinator.SetupGet(c => c.CurrentPreviewSource).Returns(previewSource);

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object)
        {
            SelectedPreviewSource = previewSource
        };

        Assert.True(vm.CanStartPresentation);
        Assert.Equal("Start Live Presentation", vm.StartPresentingTooltip);
    }

    [Fact]
    public async Task StartPresentationAsync_WhenSelectedSourcesEmpty_AddsPreviewSourceToSelectedSourcesAndStartsPresentation()
    {
        var previewSource = new WindowSource { Id = "win-preview", Title = "Preview Window", IsAvailable = true };
        var mockPresenterCoordinator = new Mock<IPresenterWindowCoordinator>();
        var mockSettingsService = new Mock<IApplicationSettingsService>();
        mockSettingsService.SetupGet(s => s.CurrentSettings).Returns(new UserSettings { AutoOpenPresenterDock = true });

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object,
            settingsService: mockSettingsService.Object,
            presenterWindowCoordinator: mockPresenterCoordinator.Object)
        {
            SelectedPreviewSource = previewSource
        };

        await vm.StartPresentationAsync();

        _mockStateService.Verify(s => s.AddSelectedSource(previewSource), Times.Once);
        _mockPresentationCoordinator.Verify(p => p.StartPresentationAsync(previewSource), Times.Once);
    }

    [Fact]
    public void SelectedPresentationSource_WhenStatusIsStarting_DoesNotCallSwitchPresentationSourceAsync()
    {
        var source1 = new WindowSource { Id = "win-1", Title = "Window 1", IsAvailable = true };
        var source2 = new WindowSource { Id = "win-2", Title = "Window 2", IsAvailable = true };

        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Starting);
        _mockPresentationCoordinator.SetupGet(p => p.IsLive).Returns(true); // HasActivePresentation is true

        var vm = new DashboardViewModel(
            _mockStateService.Object,
            _mockNavigationService.Object,
            _mockCaptureCoordinator.Object,
            _mockPresentationCoordinator.Object);

        vm.SelectedPresentationSource = source2;

        _mockPresentationCoordinator.Verify(p => p.SwitchPresentationSourceAsync(It.IsAny<CaptureSource>()), Times.Never);
    }
}
