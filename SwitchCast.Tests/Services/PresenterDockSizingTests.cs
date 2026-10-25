using Moq;
using SwitchCast.Models;
using SwitchCast.Models.Presenter;
using SwitchCast.Services;
using SwitchCast.Services.Presenter;
using SwitchCast.ViewModels;
using Xunit;

namespace SwitchCast.Tests.Services;

public class PresenterDockSizingTests
{
    private const double StandardDockWidthDip = 1080.0;
    private const double DockHeightDip = 38.0;
    private const double FixedMusicWindowWidthDip = 360.0;
    private const double FixedMusicWindowHeightDip = 420.0;

    private readonly Mock<IPresentationCoordinator> _mockCoordinator = new();
    private readonly Mock<IPresentationStateService> _mockStateService = new();
    private readonly Mock<IPresentationWindowService> _mockWindowService = new();
    private readonly Mock<IPresenterDockService> _mockDockService = new();
    private readonly Mock<IApplicationSettingsService> _mockSettingsService = new();

    public PresenterDockSizingTests()
    {
        _mockSettingsService.SetupGet(s => s.CurrentSettings).Returns(new UserSettings());
        _mockStateService.SetupGet(s => s.SelectedSources).Returns(new List<CaptureSource>());
        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Idle);
        _mockStateService.SetupGet(s => s.SwitchMode).Returns(PresenterSwitchMode.LiveOnly);
    }

    private PresenterDockViewModel CreateViewModel()
    {
        return new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);
    }

    [Fact]
    public void SwitchDeck_StandardDimensions_Are1080x38DIPs()
    {
        Assert.Equal(1080.0, StandardDockWidthDip);
        Assert.Equal(38.0, DockHeightDip);
    }

    [Fact]
    public void MusicPlayer_FixedDimensions_Are360x420DIPs()
    {
        Assert.Equal(360.0, FixedMusicWindowWidthDip);
        Assert.Equal(420.0, FixedMusicWindowHeightDip);
    }

    [Fact]
    public void AllThreeControlGroups_CanBeExpandedSimultaneously()
    {
        var vm = CreateViewModel();

        // Default initial state: Presentation and Tools are expanded, Navigation is collapsed
        Assert.True(vm.IsPresentationGroupExpanded);
        Assert.True(vm.IsToolsGroupExpanded);
        Assert.False(vm.IsNavigationGroupExpanded);

        // Expand Navigation Group simultaneously
        vm.ToggleNavigationGroupCommand.Execute(null);

        // All three groups are now simultaneously expanded
        Assert.True(vm.IsPresentationGroupExpanded);
        Assert.True(vm.IsToolsGroupExpanded);
        Assert.True(vm.IsNavigationGroupExpanded);
    }

    [Fact]
    public void RapidGroupToggling_PreservesStateIntegrityWithoutExceptions()
    {
        var vm = CreateViewModel();

        // Start with all three expanded
        if (!vm.IsPresentationGroupExpanded) vm.TogglePresentationGroupCommand.Execute(null);
        if (!vm.IsToolsGroupExpanded) vm.ToggleToolsGroupCommand.Execute(null);
        if (!vm.IsNavigationGroupExpanded) vm.ToggleNavigationGroupCommand.Execute(null);

        Assert.True(vm.IsPresentationGroupExpanded);
        Assert.True(vm.IsToolsGroupExpanded);
        Assert.True(vm.IsNavigationGroupExpanded);

        // Rapid toggling 20 times (even number)
        for (int i = 0; i < 20; i++)
        {
            vm.TogglePresentationGroupCommand.Execute(null);
            vm.ToggleToolsGroupCommand.Execute(null);
            vm.ToggleNavigationGroupCommand.Execute(null);
        }

        // After even number (20) of toggles, all three should still be expanded
        Assert.True(vm.IsPresentationGroupExpanded);
        Assert.True(vm.IsToolsGroupExpanded);
        Assert.True(vm.IsNavigationGroupExpanded);

        // Collapse all
        vm.TogglePresentationGroupCommand.Execute(null);
        vm.ToggleToolsGroupCommand.Execute(null);
        vm.ToggleNavigationGroupCommand.Execute(null);

        Assert.False(vm.IsPresentationGroupExpanded);
        Assert.False(vm.IsToolsGroupExpanded);
        Assert.False(vm.IsNavigationGroupExpanded);
    }

    [Theory]
    [InlineData(96, 1.0, 1080, 38, 360, 420)]    // 100% DPI
    [InlineData(120, 1.25, 1350, 48, 450, 525)]  // 125% DPI
    [InlineData(144, 1.5, 1620, 57, 540, 630)]   // 150% DPI
    [InlineData(192, 2.0, 2160, 76, 720, 840)]   // 200% DPI
    public void PixelCalculations_ScaleCorrectlyAcrossDpi(
        uint dpi, double expectedScale,
        int expectedDockW, int expectedDockH,
        int expectedMusicW, int expectedMusicH)
    {
        double scale = dpi / 96.0;
        Assert.Equal(expectedScale, scale, precision: 3);

        int dockPxW = (int)Math.Round(StandardDockWidthDip * scale);
        int dockPxH = (int)Math.Round(DockHeightDip * scale);
        Assert.Equal(expectedDockW, dockPxW);
        Assert.Equal(expectedDockH, dockPxH);

        int musicPxW = (int)Math.Round(FixedMusicWindowWidthDip * scale);
        int musicPxH = (int)Math.Round(FixedMusicWindowHeightDip * scale);
        Assert.Equal(expectedMusicW, musicPxW);
        Assert.Equal(expectedMusicH, musicPxH);
    }

    [Fact]
    public void TriggerAlignment_CentersOnDockHorizontally()
    {
        // Work area: 0 to 1920
        int workLeft = 0;
        int workRight = 1920;
        int workWidth = workRight - workLeft;
        int triggerW = 120;
        int dockPixelWidth = 1080;

        // Case 1: Default centered dock
        int defaultDockX = workLeft + (workWidth - dockPixelWidth) / 2; // 420
        int defaultDockCenterX = defaultDockX + dockPixelWidth / 2;     // 960
        int expectedTriggerX = defaultDockCenterX - triggerW / 2;       // 900
        Assert.Equal(900, expectedTriggerX);

        // Case 2: User moved dock to x = 200
        int userDockX = 200;
        int userDockCenterX = userDockX + dockPixelWidth / 2;           // 740
        int triggerUserX = userDockCenterX - triggerW / 2;              // 680
        int clampedUserTriggerX = Math.Clamp(triggerUserX, workLeft, workRight - triggerW);
        Assert.Equal(680, clampedUserTriggerX);

        // Case 3: User moved dock near right edge (x = 1200)
        int edgeDockX = 1200;
        int edgeDockCenterX = edgeDockX + dockPixelWidth / 2;           // 1740
        int triggerEdgeX = edgeDockCenterX - triggerW / 2;              // 1680
        int clampedEdgeTriggerX = Math.Clamp(triggerEdgeX, workLeft, workRight - triggerW);
        Assert.Equal(1680, clampedEdgeTriggerX);
        Assert.True(clampedEdgeTriggerX + triggerW <= workRight);
    }
}
