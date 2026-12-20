using System.ComponentModel;
using Moq;
using SwitchCast.Models;
using SwitchCast.Services;
using SwitchCast.Services.Camera;
using SwitchCast.Services.Capture;
using SwitchCast.Services.Media;
using SwitchCast.ViewModels;
using Xunit;

namespace SwitchCast.Tests.ViewModels;

public class SourceRackTests
{
    private sealed class ImmediateDispatcher : IUIThreadDispatcher
    {
        public bool HasThreadAccess => true;
        public bool TryEnqueue(Action action)
        {
            action();
            return true;
        }
    }

    private readonly PresentationStateService _stateService;
    private readonly Mock<IWindowDiscoveryService> _mockWindowDiscovery;
    private readonly Mock<IMonitorDiscoveryService> _mockMonitorDiscovery;
    private readonly Mock<IMediaDiscoveryService> _mockMediaDiscovery;
    private readonly Mock<ICameraDiscoveryService> _mockCameraDiscovery;
    private readonly Mock<IPresentationCoordinator> _mockCoordinator;
    private readonly Mock<IWin32DiagnosticCaptureService> _mockDiagnosticCapture;

    private PresentationStatus _coordinatorStatus = PresentationStatus.Idle;
    private bool _isOutputOpen;
    private CaptureSource? _activePresentationSource;

    public SourceRackTests()
    {
        _stateService = new PresentationStateService();
        _mockWindowDiscovery = new Mock<IWindowDiscoveryService>();
        _mockMonitorDiscovery = new Mock<IMonitorDiscoveryService>();
        _mockMediaDiscovery = new Mock<IMediaDiscoveryService>();
        _mockCameraDiscovery = new Mock<ICameraDiscoveryService>();
        _mockCoordinator = new Mock<IPresentationCoordinator>();
        _mockDiagnosticCapture = new Mock<IWin32DiagnosticCaptureService>();

        _mockWindowDiscovery.Setup(w => w.EnumerateWindowsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WindowSource { Id = "win_1", Title = "VS Code", ProcessName = "Code", WindowHandle = 101, IsAvailable = true },
                new WindowSource { Id = "win_2", Title = "PowerPoint", ProcessName = "POWERPNT", WindowHandle = 102, IsAvailable = true }
            ]);

        _mockMonitorDiscovery.Setup(m => m.EnumerateMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new MonitorSource { Id = "mon_1", Title = "Display 1", Width = 1920, Height = 1080, IsPrimary = true, IsAvailable = true }
            ]);

        _mockCameraDiscovery.Setup(c => c.EnumerateCamerasAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new CameraSource { Id = "cam_1", Title = "USB Webcam", DeviceId = "dev1", Width = 1280, Height = 720, IsAvailable = true }
            ]);

        _mockCoordinator.SetupGet(c => c.Status).Returns(() => _coordinatorStatus);
        _mockCoordinator.SetupGet(c => c.IsOutputWindowOpen).Returns(() => _isOutputOpen);
        _mockCoordinator.SetupGet(c => c.CurrentPresentationSource).Returns(() => _activePresentationSource);
    }

    private SourcesViewModel CreateViewModel()
    {
        var vm = new SourcesViewModel(
            _stateService,
            _mockWindowDiscovery.Object,
            _mockMonitorDiscovery.Object,
            mediaDiscoveryService: _mockMediaDiscovery.Object,
            cameraDiscoveryService: _mockCameraDiscovery.Object,
            presentationCoordinator: _mockCoordinator.Object,
            diagnosticCaptureService: _mockDiagnosticCapture.Object);

        vm.SetUIThreadDispatcher(new ImmediateDispatcher());
        return vm;
    }

    [Fact]
    public async Task AddSourceDialog_DiscoveryAndFiltering_ReturnsCategorySpecificItems()
    {
        using var vm = CreateViewModel();
        await vm.RefreshSourcesCommand.ExecuteAsync(null);

        var allWindows = vm.GetDiscoverableSourcesForDialog("Window");
        Assert.Equal(2, allWindows.Count);

        var filteredWindows = vm.GetDiscoverableSourcesForDialog("Window", "code");
        Assert.Single(filteredWindows);
        Assert.Equal("win_1", filteredWindows[0].Id);

        Assert.Single(vm.GetDiscoverableSourcesForDialog("Display"));
        Assert.Single(vm.GetDiscoverableSourcesForDialog("Camera"));
    }

    [Fact]
    public async Task AddSourceToQueue_PreventsDuplicates_AndDoesNotActivate()
    {
        using var vm = CreateViewModel();
        await vm.RefreshSourcesCommand.ExecuteAsync(null);

        var winItem = vm.GetDiscoverableSourcesForDialog("Window").First();

        Assert.True(vm.AddSourceToQueue(winItem));
        Assert.Single(vm.QueuedRackItems);
        Assert.Equal(1, vm.QueuedRackItems[0].InputNumber);

        // Duplicate prevention
        Assert.False(vm.AddSourceToQueue(winItem));
        Assert.Single(vm.QueuedRackItems);

        // Must not automatically activate
        _mockCoordinator.Verify(c => c.StartPresentationAsync(It.IsAny<CaptureSource?>()), Times.Never);
        _mockCoordinator.Verify(c => c.ExecuteSourceSwitchAsync(It.IsAny<CaptureSource>()), Times.Never);
    }

    [Fact]
    public void SelectRackItem_DoesNotActivate_AndDistinguishesSelectedFromLive()
    {
        var win1 = new WindowSource { Id = "win_1", Title = "VS Code", WindowHandle = 101, IsAvailable = true };
        var mon1 = new MonitorSource { Id = "mon_1", Title = "Display 1", Width = 1920, Height = 1080, IsAvailable = true };
        _stateService.AddSelectedSource(win1);
        _stateService.AddSelectedSource(mon1);

        _coordinatorStatus = PresentationStatus.Active;
        _isOutputOpen = true;
        _activePresentationSource = win1;

        using var vm = CreateViewModel();
        Assert.True(vm.QueuedRackItems[0].IsLive);
        Assert.False(vm.QueuedRackItems[1].IsLive);

        // Select second item -> only selects, never activates
        vm.SelectRackItem(vm.QueuedRackItems[1]);
        Assert.False(vm.QueuedRackItems[0].IsRackSelected);
        Assert.True(vm.QueuedRackItems[1].IsRackSelected);
        Assert.True(vm.QueuedRackItems[0].IsLive);
        Assert.False(vm.QueuedRackItems[1].IsLive);

        _mockCoordinator.Verify(c => c.ExecuteSourceSwitchAsync(It.IsAny<CaptureSource>()), Times.Never);
    }

    [Fact]
    public async Task ActivateRackItem_RespectsIdleVsActiveCoordinatorPipeline()
    {
        var win1 = new WindowSource { Id = "win_1", Title = "VS Code", WindowHandle = 101, IsAvailable = true };
        var mon1 = new MonitorSource { Id = "mon_1", Title = "Display 1", Width = 1920, Height = 1080, IsAvailable = true };
        _stateService.AddSelectedSource(win1);
        _stateService.AddSelectedSource(mon1);

        using var vm = CreateViewModel();

        // When Idle -> StartPresentationAsync
        await vm.ActivateRackItemAsync(vm.QueuedRackItems[0]);
        _mockCoordinator.Verify(c => c.StartPresentationAsync(win1), Times.Once);

        // Simulate now live on win1
        _coordinatorStatus = PresentationStatus.Active;
        _isOutputOpen = true;
        _activePresentationSource = win1;
        _mockCoordinator.Raise(c => c.PropertyChanged += null, new PropertyChangedEventArgs(nameof(IPresentationCoordinator.CurrentPresentationSource)));

        // Already live -> redundant activation skipped
        Assert.False(vm.QueuedRackItems[0].CanActivate);
        await vm.ActivateRackItemAsync(vm.QueuedRackItems[0]);
        _mockCoordinator.Verify(c => c.ExecuteSourceSwitchAsync(win1), Times.Never);

        // Activate second item while active -> ExecuteSourceSwitchAsync
        await vm.ActivateRackItemAsync(vm.QueuedRackItems[1]);
        _mockCoordinator.Verify(c => c.ExecuteSourceSwitchAsync(mon1), Times.Once);
    }

    [Fact]
    public async Task RemoveRackItem_RemovesFromQueue_AndStopsIfLive()
    {
        var win1 = new WindowSource { Id = "win_1", Title = "VS Code", WindowHandle = 101, IsAvailable = true };
        _stateService.AddSelectedSource(win1);
        _coordinatorStatus = PresentationStatus.Active;
        _isOutputOpen = true;
        _activePresentationSource = win1;

        using var vm = CreateViewModel();
        Assert.Single(vm.QueuedRackItems);

        await vm.RemoveRackItemAsync(vm.QueuedRackItems[0]);

        _mockCoordinator.Verify(c => c.StopPresentationAsync(false), Times.Once);
        Assert.Empty(vm.QueuedRackItems);
        Assert.Equal(0, _stateService.SelectedSourceCount);
    }

    [Fact]
    public void QueueSynchronization_UpdatesInPlaceWithoutRebuildingRack()
    {
        var win1 = new WindowSource { Id = "win_1", Title = "VS Code", WindowHandle = 101, IsAvailable = true };
        _stateService.AddSelectedSource(win1);

        using var vm = CreateViewModel();
        var originalCard = vm.QueuedRackItems[0];

        // Update source availability via state service
        _stateService.UpdateSelectedSource(win1 with { IsAvailable = false });

        Assert.Single(vm.QueuedRackItems);
        Assert.Same(originalCard, vm.QueuedRackItems[0]);
        Assert.False(vm.QueuedRackItems[0].IsAvailable);
        Assert.False(vm.QueuedRackItems[0].CanActivate);
    }

    [Fact]
    public void RenameRackItem_UpdatesDisplayLabelWithoutMutatingSourceIdentity()
    {
        var win1 = new WindowSource { Id = "win_1", Title = "VS Code", WindowHandle = 101, IsAvailable = true };
        _stateService.AddSelectedSource(win1);

        using var vm = CreateViewModel();
        var item = vm.QueuedRackItems[0];

        vm.RenameRackItem(item, "Presenter Editor");
        Assert.Equal("Presenter Editor", item.Title);
        Assert.Equal("win_1", item.Id);
        Assert.Equal("VS Code", item.Source.Title);

        // Blank resets to underlying source title
        vm.RenameRackItem(item, "");
        Assert.Equal("VS Code", item.Title);
    }

    [Fact]
    public async Task ThumbnailLifecycle_DoesNotCaptureWhenPageHidden()
    {
        var win1 = new WindowSource { Id = "win_1", Title = "VS Code", WindowHandle = 101, IsAvailable = true };
        _stateService.AddSelectedSource(win1);

        using var vm = CreateViewModel();
        vm.SetPageVisibility(false);
        await vm.RefreshRackThumbnailsAsync();

        _mockDiagnosticCapture.Verify(d => d.CaptureWindowThumbnailAsync(It.IsAny<WindowSource>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void RackDensityControls_AdjustCardSizeAndPreserveSelectionWithoutRebuilding()
    {
        var win1 = new WindowSource { Id = "win_1", Title = "VS Code", WindowHandle = 101, IsAvailable = true };
        var win2 = new WindowSource { Id = "win_2", Title = "Browser", WindowHandle = 102, IsAvailable = true };
        _stateService.AddSelectedSource(win1);
        _stateService.AddSelectedSource(win2);

        using var vm = CreateViewModel();
        vm.UpdateRackLayoutForWidth(900);
        vm.SelectRackItem(vm.QueuedRackItems[1]);
        var originalCard = vm.QueuedRackItems[1];

        double widthAt3 = vm.RackCardWidth;
        Assert.Equal(3, vm.EffectiveRackColumns);

        // Show fewer (2 per row) -> larger cards
        vm.DecreaseRackDensityCommand.Execute(null);
        Assert.Equal(2, vm.SourceRackColumns);
        Assert.True(vm.RackCardWidth > widthAt3);
        Assert.Same(originalCard, vm.QueuedRackItems[1]);
        Assert.Same(originalCard, vm.SelectedRackItem);

        // Show more (4 per row) -> smaller cards
        vm.IncreaseRackDensityCommand.Execute(null);
        vm.IncreaseRackDensityCommand.Execute(null);
        Assert.Equal(4, vm.SourceRackColumns);
        Assert.True(vm.RackCardWidth < widthAt3);

        // Narrow window clamps effective columns without making cards unusably narrow
        vm.UpdateRackLayoutForWidth(380);
        Assert.True(vm.EffectiveRackColumns <= 2);
        Assert.True(vm.RackCardWidth >= 120);

        // Standard desktop width (900 DIPs): 2..6 per row all fit without wrapping prematurely
        vm.UpdateRackLayoutForWidth(900);
        for (int cols = 2; cols <= 6; cols++)
        {
            vm.SourceRackColumns = cols;
            Assert.Equal(cols, vm.EffectiveRackColumns);
            Assert.True(cols * (vm.RackCardWidth + 12.0) <= 900.0 - 20.0);
        }
    }
}
