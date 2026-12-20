using Moq;
using SwitchCast.Models.Presenter;
using SwitchCast.Services;
using SwitchCast.Services.Annotations;
using SwitchCast.Services.Presenter;
using Xunit;

namespace SwitchCast.Tests.Services;

public class PresenterWindowCoordinatorTests
{
    private readonly Mock<IPresenterDockService> _dockServiceMock = new();
    private readonly Mock<IAnnotationToolbarService> _toolbarServiceMock = new();
    private readonly Mock<IMusicPlayerWindowService> _musicServiceMock = new();
    private readonly Mock<IRegionZoomToolbarService> _regionZoomServiceMock = new();
    private readonly Mock<IAnnotationService> _annotationServiceMock = new();

    private PresenterWindowCoordinator CreateCoordinator()
    {
        return new PresenterWindowCoordinator(
            _dockServiceMock.Object,
            _toolbarServiceMock.Object,
            _musicServiceMock.Object,
            _annotationServiceMock.Object,
            regionZoomToolbarService: _regionZoomServiceMock.Object);
    }

    [Fact]
    public void InitialState_AllClosed()
    {
        _dockServiceMock.SetupGet(d => d.IsDockOpen).Returns(false);
        _toolbarServiceMock.SetupGet(t => t.IsOpen).Returns(false);
        _musicServiceMock.SetupGet(m => m.IsOpen).Returns(false);

        var coordinator = CreateCoordinator();

        Assert.Equal(PresenterWindowState.Closed, coordinator.GetWindowState(PresenterWindowKind.SwitchDeck));
        Assert.Equal(PresenterWindowState.Closed, coordinator.GetWindowState(PresenterWindowKind.DrawingTools));
        Assert.Equal(PresenterWindowState.Closed, coordinator.GetWindowState(PresenterWindowKind.MusicPlayer));
        Assert.False(coordinator.IsAnyWindowVisible);
        Assert.False(coordinator.IsAnyWindowMinimized);
    }

    [Fact]
    public void ShowWindow_CallsShow_WhenClosed()
    {
        _dockServiceMock.SetupGet(d => d.IsDockOpen).Returns(false);
        _dockServiceMock.SetupGet(d => d.IsMinimized).Returns(false);

        var coordinator = CreateCoordinator();
        coordinator.ShowWindow(PresenterWindowKind.SwitchDeck);

        _dockServiceMock.Verify(d => d.ShowDock(), Times.Once);
        _dockServiceMock.Verify(d => d.RestoreDock(), Times.Never);
    }

    [Fact]
    public void ShowWindow_CallsRestore_WhenMinimized()
    {
        _dockServiceMock.SetupGet(d => d.IsDockOpen).Returns(true);
        _dockServiceMock.SetupGet(d => d.IsMinimized).Returns(true);

        var coordinator = CreateCoordinator();
        coordinator.ShowWindow(PresenterWindowKind.SwitchDeck);

        _dockServiceMock.Verify(d => d.RestoreDock(), Times.Once);
        _dockServiceMock.Verify(d => d.ShowDock(), Times.Never);
    }

    [Fact]
    public void MinimizeWindow_CallsMinimizeOnTargetService()
    {
        _toolbarServiceMock.SetupGet(t => t.IsOpen).Returns(true);
        _toolbarServiceMock.SetupGet(t => t.IsMinimized).Returns(false);

        var coordinator = CreateCoordinator();
        coordinator.MinimizeWindow(PresenterWindowKind.DrawingTools);

        _toolbarServiceMock.Verify(t => t.MinimizeToolbar(), Times.Once);
    }

    [Fact]
    public void RestoreWindow_CallsRestoreOnTargetService()
    {
        _musicServiceMock.SetupGet(m => m.IsOpen).Returns(true);
        _musicServiceMock.SetupGet(m => m.IsMinimized).Returns(true);

        var coordinator = CreateCoordinator();
        coordinator.RestoreWindow(PresenterWindowKind.MusicPlayer);

        _musicServiceMock.Verify(m => m.RestoreWindow(), Times.Once);
    }

    [Fact]
    public void CloseWindow_CallsCloseOnAuxiliaryWindow()
    {
        _toolbarServiceMock.SetupGet(t => t.IsOpen).Returns(true);

        var coordinator = CreateCoordinator();
        coordinator.CloseWindow(PresenterWindowKind.DrawingTools);

        _toolbarServiceMock.Verify(t => t.CloseToolbar(), Times.Once);
    }

    [Fact]
    public void MinimizeAll_MinimizesAllVisibleWindows()
    {
        _dockServiceMock.SetupGet(d => d.IsDockOpen).Returns(true);
        _dockServiceMock.SetupGet(d => d.IsMinimized).Returns(false);

        _toolbarServiceMock.SetupGet(t => t.IsOpen).Returns(true);
        _toolbarServiceMock.SetupGet(t => t.IsMinimized).Returns(false);

        _musicServiceMock.SetupGet(m => m.IsOpen).Returns(false);

        var coordinator = CreateCoordinator();
        coordinator.MinimizeAll();

        _dockServiceMock.Verify(d => d.MinimizeDock(), Times.Once);
        _toolbarServiceMock.Verify(t => t.MinimizeToolbar(), Times.Once);
        _musicServiceMock.Verify(m => m.MinimizeWindow(), Times.Never);
    }

    [Fact]
    public void RestoreAll_RestoresWindowsMinimizedByGroup()
    {
        _dockServiceMock.SetupGet(d => d.IsDockOpen).Returns(true);
        _dockServiceMock.SetupGet(d => d.IsMinimized).Returns(false);

        _toolbarServiceMock.SetupGet(t => t.IsOpen).Returns(true);
        _toolbarServiceMock.SetupGet(t => t.IsMinimized).Returns(false);

        var coordinator = CreateCoordinator();
        coordinator.MinimizeAll();

        // Now set them to minimized as mock state
        _dockServiceMock.SetupGet(d => d.IsMinimized).Returns(true);
        _toolbarServiceMock.SetupGet(t => t.IsMinimized).Returns(true);

        coordinator.RestoreAll();

        _dockServiceMock.Verify(d => d.RestoreDock(), Times.Once);
        _toolbarServiceMock.Verify(t => t.RestoreToolbar(), Times.Once);
    }

    [Fact]
    public void CloseAll_ClosesAllWindows_AndDisposesAnnotationSessions()
    {
        var coordinator = CreateCoordinator();
        coordinator.CloseAll();

        _dockServiceMock.Verify(d => d.CloseDock(), Times.Once);
        _toolbarServiceMock.Verify(t => t.CloseToolbar(), Times.Once);
        _musicServiceMock.Verify(m => m.CloseWindow(), Times.Once);
        _annotationServiceMock.Verify(a => a.ClearAllSessions(), Times.Once);
    }

    [Fact]
    public void ToggleWindow_TogglesWindowOrRestores()
    {
        // When not minimized -> ToggleToolbar()
        _toolbarServiceMock.SetupGet(t => t.IsMinimized).Returns(false);
        var coordinator = CreateCoordinator();
        coordinator.ToggleWindow(PresenterWindowKind.DrawingTools);
        _toolbarServiceMock.Verify(t => t.ToggleToolbar(), Times.Once);

        // When minimized -> RestoreToolbar()
        _toolbarServiceMock.SetupGet(t => t.IsMinimized).Returns(true);
        coordinator.ToggleWindow(PresenterWindowKind.DrawingTools);
        _toolbarServiceMock.Verify(t => t.RestoreToolbar(), Times.Once);
    }

    [Fact]
    public void WindowStateChanged_FiresOnSubServiceEvents()
    {
        var coordinator = CreateCoordinator();
        PresenterWindowKind? lastChangedKind = null;
        coordinator.WindowStateChanged += (s, kind) => lastChangedKind = kind;

        _dockServiceMock.Raise(d => d.DockOpened += null, EventArgs.Empty);
        Assert.Equal(PresenterWindowKind.SwitchDeck, lastChangedKind);

        _dockServiceMock.Raise(d => d.DockAutoHidden += null, EventArgs.Empty);
        Assert.Equal(PresenterWindowKind.SwitchDeck, lastChangedKind);

        _dockServiceMock.Raise(d => d.DockRevealed += null, EventArgs.Empty);
        Assert.Equal(PresenterWindowKind.SwitchDeck, lastChangedKind);

        _toolbarServiceMock.Raise(t => t.Opened += null, EventArgs.Empty);
        Assert.Equal(PresenterWindowKind.DrawingTools, lastChangedKind);

        _musicServiceMock.Raise(m => m.Opened += null, EventArgs.Empty);
        Assert.Equal(PresenterWindowKind.MusicPlayer, lastChangedKind);
    }

    [Fact]
    public void GetWindowState_ReturnsAutoHidden_WhenDockIsAutoHidden()
    {
        _dockServiceMock.SetupGet(d => d.IsDockOpen).Returns(true);
        _dockServiceMock.SetupGet(d => d.IsMinimized).Returns(false);
        _dockServiceMock.SetupGet(d => d.IsAutoHidden).Returns(true);

        var coordinator = CreateCoordinator();

        Assert.Equal(PresenterWindowState.AutoHidden, coordinator.GetWindowState(PresenterWindowKind.SwitchDeck));
        Assert.True(coordinator.IsAnyWindowVisible);
        Assert.True(coordinator.IsAnyWindowMinimized);
    }

    [Fact]
    public void ShowWindow_RestoresDock_WhenDockIsAutoHidden()
    {
        _dockServiceMock.SetupGet(d => d.IsDockOpen).Returns(true);
        _dockServiceMock.SetupGet(d => d.IsMinimized).Returns(false);
        _dockServiceMock.SetupGet(d => d.IsAutoHidden).Returns(true);

        var coordinator = CreateCoordinator();
        coordinator.ShowWindow(PresenterWindowKind.SwitchDeck);

        _dockServiceMock.Verify(d => d.RestoreDock(), Times.Once);
    }
}
