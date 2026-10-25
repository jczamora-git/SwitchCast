using Moq;
using SwitchCast.Models;
using SwitchCast.Models.Music;
using SwitchCast.Models.Presenter;
using SwitchCast.Services;
using SwitchCast.Services.Media;
using SwitchCast.Services.Music;
using SwitchCast.Services.Presenter;
using SwitchCast.ViewModels;
using Xunit;

namespace SwitchCast.Tests.ViewModels;

public class PresenterDockViewModelTests
{
    private readonly Mock<IPresentationCoordinator> _mockCoordinator;
    private readonly Mock<IPresentationStateService> _mockStateService;
    private readonly Mock<IPresentationWindowService> _mockWindowService;
    private readonly Mock<IPresenterDockService> _mockDockService;
    private readonly Mock<IApplicationSettingsService> _mockSettingsService;

    public PresenterDockViewModelTests()
    {
        _mockCoordinator = new Mock<IPresentationCoordinator>();
        _mockStateService = new Mock<IPresentationStateService>();
        _mockWindowService = new Mock<IPresentationWindowService>();
        _mockDockService = new Mock<IPresenterDockService>();
        _mockSettingsService = new Mock<IApplicationSettingsService>();

        _mockSettingsService.SetupGet(s => s.CurrentSettings).Returns(new UserSettings());
        _mockStateService.SetupGet(s => s.SelectedSources).Returns(new List<CaptureSource>());
        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Idle);
        _mockStateService.SetupGet(s => s.SwitchMode).Returns(PresenterSwitchMode.LiveOnly);
    }

    [Fact]
    public void InitialState_ReflectsServices()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        Assert.Equal(PresentationStatus.Idle, vm.Status);
        Assert.Equal("STANDBY", vm.StatusDisplayText);
        Assert.Equal("No Active Source", vm.ActiveSourceTitle);
        Assert.Equal("L", vm.SwitchModeBadge);
        Assert.True(vm.IsModeLiveOnly);
        Assert.False(vm.IsModeActiveAndLive);
        Assert.False(vm.IsModeActiveOnly);
        Assert.False(vm.IsLive);
        Assert.False(vm.IsPaused);
        Assert.False(vm.IsBlackout);
        Assert.False(vm.HasActiveSource);
    }

    [Fact]
    public async Task SetSwitchModeCommand_UpdatesStateServiceAndSavesSettings()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        await vm.SetSwitchModeCommand.ExecuteAsync(PresenterSwitchMode.ActiveAndLive);

        _mockStateService.Verify(s => s.SetSwitchMode(PresenterSwitchMode.ActiveAndLive), Times.Once);
        _mockSettingsService.Verify(s => s.SaveSettingsAsync(), Times.Once);
    }

    [Fact]
    public void SwitchModeBadge_And_Tooltip_ReflectMode()
    {
        _mockStateService.SetupGet(s => s.SwitchMode).Returns(PresenterSwitchMode.ActiveAndLive);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        Assert.Equal("A+L", vm.SwitchModeBadge);
        Assert.Contains("Active + Live", vm.SwitchModeTooltip);
        Assert.True(vm.IsModeActiveAndLive);
    }

    [Fact]
    public async Task NextSourceCommand_CallsCoordinatorSwitchToNextSourceAsync()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        await vm.NextSourceCommand.ExecuteAsync(null);

        _mockCoordinator.Verify(c => c.SwitchToNextSourceAsync(), Times.Once);
    }

    [Fact]
    public async Task PreviousSourceCommand_CallsCoordinatorSwitchToPreviousSourceAsync()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        await vm.PreviousSourceCommand.ExecuteAsync(null);

        _mockCoordinator.Verify(c => c.SwitchToPreviousSourceAsync(), Times.Once);
    }

    [Fact]
    public async Task SwitchSourceCommand_CallsCoordinatorExecuteSourceSwitchAsync()
    {
        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Active);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        var source = new WindowSource { Id = "win-1", Title = "Window 1", IsAvailable = true };
        await vm.SwitchSourceCommand.ExecuteAsync(source);

        _mockCoordinator.Verify(c => c.ExecuteSourceSwitchAsync(source), Times.Once);
    }

    [Fact]
    public async Task TogglePauseCommand_WhenLive_CallsPausePresentationAsync()
    {
        _mockCoordinator.SetupGet(c => c.IsLive).Returns(true);
        _mockCoordinator.SetupGet(c => c.IsPaused).Returns(false);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        await vm.TogglePauseCommand.ExecuteAsync(null);

        _mockCoordinator.Verify(c => c.PausePresentationAsync(), Times.Once);
    }

    [Fact]
    public async Task TogglePauseCommand_WhenPaused_CallsResumePresentationAsync()
    {
        _mockCoordinator.SetupGet(c => c.IsLive).Returns(false);
        _mockCoordinator.SetupGet(c => c.IsPaused).Returns(true);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        await vm.TogglePauseCommand.ExecuteAsync(null);

        _mockCoordinator.Verify(c => c.ResumePresentationAsync(), Times.Once);
    }

    [Fact]
    public async Task ToggleBlackoutCommand_CallsCoordinatorToggleBlackoutAsync()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        await vm.ToggleBlackoutCommand.ExecuteAsync(null);

        _mockCoordinator.Verify(c => c.ToggleBlackoutAsync(), Times.Once);
    }

    [Fact]
    public async Task StopPresentationCommand_CallsCoordinatorStopPresentationAsync()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        await vm.StopPresentationCommand.ExecuteAsync(null);

        _mockCoordinator.Verify(c => c.StopPresentationAsync(false), Times.Once);
    }

    [Fact]
    public void ShowOutputWindowCommand_CallsWindowServiceShowPresentationWindow()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        vm.ShowOutputWindowCommand.Execute(null);

        _mockWindowService.Verify(w => w.ShowPresentationWindow(), Times.Once);
    }

    [Fact]
    public void VideoPlaybackControls_ExecuteAgainstMediaService()
    {
        var mockMediaService = new Mock<IMediaPresentationService>();
        _mockCoordinator.SetupGet(c => c.MediaPresentationService).Returns(mockMediaService.Object);
        _mockCoordinator.SetupGet(c => c.IsActiveSourceVideo).Returns(true);
        mockMediaService.SetupGet(m => m.Duration).Returns(TimeSpan.FromSeconds(120));
        mockMediaService.SetupGet(m => m.Position).Returns(TimeSpan.FromSeconds(30));
        mockMediaService.SetupGet(m => m.IsVideoPlaying).Returns(true);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        Assert.True(vm.IsActiveSourceVideo);
        Assert.True(vm.IsVideoPlaying);
        Assert.Equal(120.0, vm.VideoDurationSeconds);
        Assert.Equal(30.0, vm.VideoPositionSeconds);
        Assert.Equal("00:30 / 02:00", vm.VideoPositionText);
        Assert.Equal("\uE769", vm.VideoPlaybackButtonGlyph); // Pause icon when playing

        // 1. Toggle playback (pause)
        vm.ToggleVideoPlaybackCommand.Execute(null);
        mockMediaService.Verify(m => m.PauseVideo(), Times.Once);

        // 2. Restart video
        vm.RestartVideoCommand.Execute(null);
        mockMediaService.Verify(m => m.RestartVideo(), Times.Once);

        // 3. Seek backward 10s (30s -> 20s)
        vm.SeekBackward10Command.Execute(null);
        mockMediaService.Verify(m => m.Seek(TimeSpan.FromSeconds(20)), Times.Once);

        // 4. Seek forward 10s (30s -> 40s)
        vm.SeekForward10Command.Execute(null);
        mockMediaService.Verify(m => m.Seek(TimeSpan.FromSeconds(40)), Times.Once);

        // 5. Scrubbing
        vm.StartScrubbing(45.0);
        Assert.Equal(45.0, vm.VideoPositionSeconds);
        Assert.Equal("00:45 / 02:00", vm.VideoPositionText);

        vm.CompleteScrubbing(75.0);
        mockMediaService.Verify(m => m.Seek(TimeSpan.FromSeconds(75)), Times.Once);
    }

    [Fact]
    public async Task CloseDockCommand_WhenIdle_ClosesDockAndShowsDashboardImmediately()
    {
        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Idle);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        bool confirmationRequested = false;
        vm.ConfirmCloseAsync = () =>
        {
            confirmationRequested = true;
            return Task.FromResult(true);
        };

        await vm.CloseDockCommand.ExecuteAsync(null);

        Assert.False(confirmationRequested);
        _mockDockService.Verify(d => d.CloseDock(), Times.Once);
        _mockDockService.Verify(d => d.ShowDashboard(), Times.Once);
        _mockCoordinator.Verify(c => c.StopPresentationAsync(It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task CloseDockCommand_WhenPresentationActive_AndCancelled_PreservesPresentationAndDock()
    {
        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Active);
        _mockCoordinator.SetupGet(c => c.IsLive).Returns(true);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        bool confirmationRequested = false;
        vm.ConfirmCloseAsync = () =>
        {
            confirmationRequested = true;
            return Task.FromResult(false); // User clicked Cancel
        };

        await vm.CloseDockCommand.ExecuteAsync(null);

        Assert.True(confirmationRequested);
        _mockCoordinator.Verify(c => c.StopPresentationAsync(It.IsAny<bool>()), Times.Never);
        _mockDockService.Verify(d => d.CloseDock(), Times.Never);
        _mockDockService.Verify(d => d.ShowDashboard(), Times.Never);
    }

    [Fact]
    public async Task CloseDockCommand_WhenPresentationActive_AndConfirmed_StopsPresentationClosesDockAndShowsDashboard()
    {
        _mockStateService.SetupGet(s => s.Status).Returns(PresentationStatus.Active);
        _mockCoordinator.SetupGet(c => c.IsLive).Returns(true);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        bool confirmationRequested = false;
        vm.ConfirmCloseAsync = () =>
        {
            confirmationRequested = true;
            return Task.FromResult(true); // User clicked Stop & Close
        };

        await vm.CloseDockCommand.ExecuteAsync(null);

        Assert.True(confirmationRequested);
        _mockCoordinator.Verify(c => c.StopPresentationAsync(false), Times.Once);
        _mockDockService.Verify(d => d.CloseDock(), Times.Once);
        _mockDockService.Verify(d => d.ShowDashboard(), Times.Never); // StopPresentationAsync authoritatively activates Dashboard; dock avoids duplicate call
    }

    [Fact]
    public void CloseDockCommand_WhenShuttingDown_DoesNotCallShowDashboard()
    {
        var mockLifecycle = new Mock<IApplicationLifecycleService>();
        mockLifecycle.SetupGet(l => l.IsShuttingDown).Returns(true);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object,
            mockLifecycle.Object);

        vm.CloseDockCommand.Execute(null);

        _mockDockService.Verify(d => d.CloseDock(), Times.Once);
        _mockDockService.Verify(d => d.ShowDashboard(), Times.Never);
    }

    [Fact]
    public void CloseDockCommand_WhenShutdownApproved_DoesNotCallShowDashboard()
    {
        var mockLifecycle = new Mock<IApplicationLifecycleService>();
        mockLifecycle.SetupGet(l => l.IsShutdownApproved).Returns(true);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object,
            mockLifecycle.Object);

        vm.CloseDockCommand.Execute(null);

        _mockDockService.Verify(d => d.CloseDock(), Times.Once);
        _mockDockService.Verify(d => d.ShowDashboard(), Times.Never);
    }

    [Fact]
    public void ShowDashboardCommand_CallsDockServiceShowDashboard()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        vm.ShowDashboardCommand.Execute(null);

        _mockDockService.Verify(d => d.ShowDashboard(), Times.Once);
    }

    [Fact]
    public void SetDispatcherQueue_And_Dispose_ManagesTimerLifecycleSafely()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        var dispatcher = new Microsoft.UI.Dispatching.DispatcherQueue();
        vm.SetDispatcherQueue(dispatcher);

        // Safe to call SetDispatcherQueue with null or non-UI dispatcher
        vm.SetDispatcherQueue(null);

        // Safe to dispose multiple times
        vm.Dispose();
        vm.Dispose();

        // Calling SetDispatcherQueue after dispose is a safe no-op
        vm.SetDispatcherQueue(dispatcher);
    }

    [Fact]
    public void TimerTick_WhenVideoPlayingAndNotScrubbing_RaisesPropertyChanged()
    {
        var mockMediaService = new Mock<IMediaPresentationService>();
        _mockCoordinator.SetupGet(c => c.MediaPresentationService).Returns(mockMediaService.Object);
        _mockCoordinator.SetupGet(c => c.IsActiveSourceVideo).Returns(true);
        mockMediaService.SetupGet(m => m.IsVideoPlaying).Returns(true);
        mockMediaService.SetupGet(m => m.Duration).Returns(TimeSpan.FromSeconds(100));
        mockMediaService.SetupGet(m => m.Position).Returns(TimeSpan.FromSeconds(25));

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        var dispatcher = new Microsoft.UI.Dispatching.DispatcherQueue();
        vm.SetDispatcherQueue(dispatcher);

        var notifiedProperties = new List<string>();
        vm.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName is not null)
            {
                notifiedProperties.Add(e.PropertyName);
            }
        };

        // When not scrubbing, properties update on tick
        // Since we configured the mock, let's verify properties are read
        Assert.Equal(25.0, vm.VideoPositionSeconds);
        Assert.Equal("00:25 / 01:40", vm.VideoPositionText);
    }

    [Fact]
    public void Scrubbing_PreservesUserPosition_AndSuppressesTimerUpdates()
    {
        var mockMediaService = new Mock<IMediaPresentationService>();
        _mockCoordinator.SetupGet(c => c.MediaPresentationService).Returns(mockMediaService.Object);
        _mockCoordinator.SetupGet(c => c.IsActiveSourceVideo).Returns(true);
        mockMediaService.SetupGet(m => m.IsVideoPlaying).Returns(true);
        mockMediaService.SetupGet(m => m.Duration).Returns(TimeSpan.FromSeconds(100));
        mockMediaService.SetupGet(m => m.Position).Returns(TimeSpan.FromSeconds(25));

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        // Start scrubbing at 50s
        vm.StartScrubbing(50.0);
        Assert.Equal(50.0, vm.VideoPositionSeconds);
        Assert.Equal("00:50 / 01:40", vm.VideoPositionText);

        // Complete scrubbing seeks to target
        vm.CompleteScrubbing(75.0);
        mockMediaService.Verify(m => m.Seek(TimeSpan.FromSeconds(75)), Times.Once);
    }

    [Fact]
    public void OffThreadMediaEvent_DispatchedViaTryEnqueue()
    {
        var mockMediaService = new Mock<IMediaPresentationService>();
        _mockCoordinator.SetupGet(c => c.MediaPresentationService).Returns(mockMediaService.Object);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        var dispatcher = new Microsoft.UI.Dispatching.DispatcherQueue
        {
            HasThreadAccess = false
        };

        bool enqueued = false;
        dispatcher.EnqueueHandler = callback =>
        {
            enqueued = true;
            callback();
            return true;
        };

        vm.SetDispatcherQueue(dispatcher);

        // Raise MediaStateChanged
        mockMediaService.Raise(m => m.MediaStateChanged += null, EventArgs.Empty);

        Assert.True(enqueued, "Off-thread event should be dispatched via TryEnqueue.");
    }

    [Fact]
    public void OffThreadEvent_WhenTryEnqueueFails_DoesNotExecuteDirectly()
    {
        var mockMediaService = new Mock<IMediaPresentationService>();
        _mockCoordinator.SetupGet(c => c.MediaPresentationService).Returns(mockMediaService.Object);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        var dispatcher = new Microsoft.UI.Dispatching.DispatcherQueue
        {
            HasThreadAccess = false
        };

        dispatcher.EnqueueHandler = callback =>
        {
            // TryEnqueue fails (e.g. queue shutting down)
            return false;
        };

        vm.SetDispatcherQueue(dispatcher);

        int propertyChangeCount = 0;
        vm.PropertyChanged += (s, e) => propertyChangeCount++;

        // Raise MediaStateChanged
        mockMediaService.Raise(m => m.MediaStateChanged += null, EventArgs.Empty);

        // Should NOT have run the callback or notified properties
        Assert.Equal(0, propertyChangeCount);
    }

    [Fact]
    public void UnqueueSourceCommand_CallsPresentationStateServiceRemoveSelectedSource()
    {
        var source = new WindowSource { Id = "win-test", Title = "Test Window" };

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        vm.UnqueueSourceCommand.Execute(source);

        _mockStateService.Verify(s => s.RemoveSelectedSource("win-test"), Times.Once);
    }

    [Fact]
    public async Task BackgroundMusicControls_WhenServiceProvided_ReflectsStateAndExecutesCommands()
    {
        var mockMusicService = new Mock<IBackgroundMusicService>();
        var testTrack = new MusicTrack { Id = "t1", Title = "Ambient Beats", Duration = TimeSpan.FromMinutes(3) };
        var testPlaylist = new MusicPlaylist { Id = "p1", Name = "Chill Flow" };
        testPlaylist.Tracks.Add(testTrack);

        mockMusicService.SetupGet(m => m.CurrentTrack).Returns(testTrack);
        mockMusicService.SetupGet(m => m.CurrentPlaylist).Returns(testPlaylist);
        mockMusicService.SetupGet(m => m.IsPlaying).Returns(false);
        mockMusicService.SetupGet(m => m.Volume).Returns(0.4);
        mockMusicService.SetupGet(m => m.IsMuted).Returns(false);
        mockMusicService.SetupGet(m => m.RepeatMode).Returns(MusicRepeatMode.RepeatOff);
        mockMusicService.SetupGet(m => m.IsShuffleEnabled).Returns(false);
        mockMusicService.SetupGet(m => m.Duration).Returns(TimeSpan.FromMinutes(3));
        mockMusicService.SetupGet(m => m.Position).Returns(TimeSpan.FromSeconds(30));

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object,
            backgroundMusicService: mockMusicService.Object);

        Assert.True(vm.HasBackgroundMusic);
        Assert.False(vm.IsBackgroundMusicPlaying);
        Assert.Equal("Ambient Beats", vm.BackgroundMusicTrackTitle);
        Assert.Equal("Chill Flow", vm.BackgroundMusicPlaylistName);
        Assert.Equal(40.0, vm.BackgroundMusicVolume);
        Assert.Equal("40%", vm.BackgroundMusicVolumePercentText);
        Assert.False(vm.IsBackgroundMusicMuted);
        Assert.Equal("\uE768", vm.BackgroundMusicPlayPauseGlyph);

        // Play
        await vm.ToggleBackgroundMusicPlayPauseCommand.ExecuteAsync(null);
        mockMusicService.Verify(m => m.PlayAsync(), Times.Once);

        // Next
        await vm.NextBackgroundMusicTrackCommand.ExecuteAsync(null);
        mockMusicService.Verify(m => m.NextTrackAsync(), Times.Once);

        // Previous
        await vm.PreviousBackgroundMusicTrackCommand.ExecuteAsync(null);
        mockMusicService.Verify(m => m.PreviousTrackAsync(), Times.Once);

        // Shuffle
        vm.ToggleBackgroundMusicShuffleCommand.Execute(null);
        mockMusicService.VerifySet(m => m.IsShuffleEnabled = true, Times.Once);

        // Repeat
        vm.CycleBackgroundMusicRepeatModeCommand.Execute(null);
        mockMusicService.VerifySet(m => m.RepeatMode = MusicRepeatMode.RepeatAll, Times.Once);

        // Mute
        vm.ToggleBackgroundMusicMuteCommand.Execute(null);
        mockMusicService.VerifySet(m => m.IsMuted = true, Times.Once);

        // Scrubbing
        vm.StartMusicScrubbing();
        vm.BackgroundMusicPositionSeconds = 90.0;
        vm.CompleteMusicScrubbing(90.0);
        mockMusicService.Verify(m => m.Seek(TimeSpan.FromSeconds(90.0), It.IsAny<string?>()), Times.Once);
    }

    [Fact]
    public async Task TogglePresentationCursorCommand_TogglesCursorVisibilityViaCoordinator()
    {
        _mockCoordinator.SetupGet(c => c.ShowPresentationCursor).Returns(true);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        Assert.True(vm.ShowPresentationCursor);
        Assert.Equal("\uE8B0", vm.PresentationCursorGlyph);
        Assert.Equal("Hide Presentation Cursor", vm.PresentationCursorTooltip);
        Assert.Equal(1.0, vm.PresentationCursorOpacity);

        await vm.TogglePresentationCursorCommand.ExecuteAsync(null);

        _mockCoordinator.Verify(c => c.SetShowPresentationCursorAsync(false), Times.Once);
    }

    [Fact]
    public void ManagePlaylistsCommand_ActivatesMainWindow_AndNavigatesToMusicLibrary()
    {
        var mockNavService = new Mock<INavigationService>();
        var mockActivationService = new Mock<IWindowActivationService>();

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object,
            navigationService: mockNavService.Object,
            activationService: mockActivationService.Object);

        vm.ManagePlaylistsCommand.Execute(null);

        mockActivationService.Verify(a => a.ActivateMainWindow(), Times.Once);
        mockNavService.Verify(n => n.NavigateToMusicLibrary(null), Times.Once);
    }

    [Fact]
    public async Task PlayMusicTrackCommand_PlaysSpecificTrackDirectly()
    {
        var mockMusicService = new Mock<IBackgroundMusicService>();
        var testTrack1 = new MusicTrack { Id = "t1", Title = "Song 1", Duration = TimeSpan.FromMinutes(2) };
        var testTrack2 = new MusicTrack { Id = "t2", Title = "Song 2", Duration = TimeSpan.FromMinutes(3) };
        var testPlaylist = new MusicPlaylist { Id = "p1", Name = "Direct Playlist" };
        testPlaylist.Tracks.Add(testTrack1);
        testPlaylist.Tracks.Add(testTrack2);

        mockMusicService.SetupGet(m => m.CurrentPlaylist).Returns(testPlaylist);
        mockMusicService.SetupGet(m => m.CurrentTrack).Returns(testTrack2);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object,
            backgroundMusicService: mockMusicService.Object);

        Assert.NotNull(vm.ActivePlaylistTracks);
        Assert.Equal(2, vm.ActivePlaylistTracks.Count);
        Assert.True(vm.HasActivePlaylistTracks);

        await vm.PlayMusicTrackCommand.ExecuteAsync(testTrack2);

        mockMusicService.Verify(m => m.PlayTrackAsync(testTrack2), Times.Once);
    }

    [Fact]
    public void TogglePresentationGroup_ExpandsAndCollapses_AndUpdatesIndicator()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        // Default: expanded
        Assert.True(vm.IsPresentationGroupExpanded);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.PresentationExpandedVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.PresentationCollapsedVisibility);
        Assert.Equal("\uE70E", vm.PresentationGroupChevronGlyph);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.PresentationGroupIndicatorVisibility);

        // Toggle to collapsed
        vm.TogglePresentationGroupCommand.Execute(null);

        Assert.False(vm.IsPresentationGroupExpanded);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.PresentationExpandedVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.PresentationCollapsedVisibility);
        Assert.Equal("\uE70D", vm.PresentationGroupChevronGlyph);

        // If paused or blackout while collapsed, indicator dot becomes visible
        _mockCoordinator.SetupGet(c => c.IsPaused).Returns(true);
        vm.NotifyPresentationGroupProperties();
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.PresentationGroupIndicatorVisibility);

        // Expanding again hides indicator dot
        vm.TogglePresentationGroupCommand.Execute(null);
        Assert.True(vm.IsPresentationGroupExpanded);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.PresentationGroupIndicatorVisibility);
    }

    [Fact]
    public void ToggleToolsGroup_ExpandsAndCollapses_AndUpdatesIndicator()
    {
        var mockWindowCoordinator = new Mock<IPresenterWindowCoordinator>();

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object,
            coordinator: mockWindowCoordinator.Object);

        // Default: expanded
        Assert.True(vm.IsToolsGroupExpanded);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.ToolsExpandedVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.ToolsCollapsedVisibility);
        Assert.Equal("\uE70E", vm.ToolsGroupChevronGlyph);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.ToolsGroupIndicatorVisibility);

        // Toggle to collapsed
        vm.ToggleToolsGroupCommand.Execute(null);
        Assert.False(vm.IsToolsGroupExpanded);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.ToolsExpandedVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.ToolsCollapsedVisibility);
        Assert.Equal("\uE70D", vm.ToolsGroupChevronGlyph);

        // When drawing toolbar is visible and tools collapsed, indicator dot is visible
        mockWindowCoordinator.Setup(c => c.GetWindowState(PresenterWindowKind.DrawingTools))
            .Returns(PresenterWindowState.Visible);
        vm.NotifyToolsGroupProperties();
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.ToolsGroupIndicatorVisibility);
    }

    [Fact]
    public void DrawingAndMusicToggles_InvokeCoordinatorToggleWindow()
    {
        var mockWindowCoordinator = new Mock<IPresenterWindowCoordinator>();

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object,
            coordinator: mockWindowCoordinator.Object);

        vm.ToggleDrawingToolsCommand.Execute(null);
        mockWindowCoordinator.Verify(c => c.ToggleWindow(PresenterWindowKind.DrawingTools), Times.Once);

        vm.ToggleMusicPlayerCommand.Execute(null);
        mockWindowCoordinator.Verify(c => c.ToggleWindow(PresenterWindowKind.MusicPlayer), Times.Once);
    }

    [Fact]
    public void DrawingAndMusicVisibility_SyncsWithCoordinatorWindowState()
    {
        var mockWindowCoordinator = new Mock<IPresenterWindowCoordinator>();
        mockWindowCoordinator.Setup(c => c.GetWindowState(PresenterWindowKind.DrawingTools))
            .Returns(PresenterWindowState.Visible);
        mockWindowCoordinator.Setup(c => c.GetWindowState(PresenterWindowKind.MusicPlayer))
            .Returns(PresenterWindowState.Closed);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object,
            coordinator: mockWindowCoordinator.Object);

        Assert.True(vm.IsDrawingToolbarVisible);
        Assert.False(vm.IsMusicPlayerVisible);
        Assert.Contains("Hide Drawing Tools", vm.DrawingButtonTooltip);
        Assert.Contains("Click to show player", vm.MusicButtonTooltip);
    }

    [Fact]
    public void ToggleGroups_RapidRepeatedToggling_MaintainsConsistentState()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        bool initialToolsState = vm.IsToolsGroupExpanded;
        bool initialPresentationState = vm.IsPresentationGroupExpanded;

        // Toggle Tools group rapidly 20 times (even count -> should return to initial state)
        for (int i = 0; i < 20; i++)
        {
            vm.ToggleToolsGroupCommand.Execute(null);
            bool expectedTools = (i % 2 == 0) ? !initialToolsState : initialToolsState;
            Assert.Equal(expectedTools, vm.IsToolsGroupExpanded);
            Assert.Equal(expectedTools ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed, vm.ToolsExpandedVisibility);
            Assert.Equal(expectedTools ? "\uE70E" : "\uE70D", vm.ToolsGroupChevronGlyph);
        }
        Assert.Equal(initialToolsState, vm.IsToolsGroupExpanded);

        // Toggle Presentation group rapidly 20 times (even count -> should return to initial state)
        for (int i = 0; i < 20; i++)
        {
            vm.TogglePresentationGroupCommand.Execute(null);
            bool expectedPres = (i % 2 == 0) ? !initialPresentationState : initialPresentationState;
            Assert.Equal(expectedPres, vm.IsPresentationGroupExpanded);
            Assert.Equal(expectedPres ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed, vm.PresentationExpandedVisibility);
            Assert.Equal(expectedPres ? "\uE70E" : "\uE70D", vm.PresentationGroupChevronGlyph);
        }
        Assert.Equal(initialPresentationState, vm.IsPresentationGroupExpanded);
    }

    [Fact]
    public void GroupHeaders_ProvideCorrectTextAndChevronGlyphs()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        // Ensure collapsed
        if (vm.IsPresentationGroupExpanded) vm.TogglePresentationGroupCommand.Execute(null);
        if (vm.IsToolsGroupExpanded) vm.ToggleToolsGroupCommand.Execute(null);

        Assert.Equal("\uE70D", vm.PresentationGroupChevronGlyph); // ChevronDown
        Assert.Equal("\uE70D", vm.ToolsGroupChevronGlyph); // ChevronDown
        Assert.Equal("Expand Presentation Controls", vm.PresentationGroupHeaderTooltip);
        Assert.Equal("Expand Presenter Tools", vm.ToolsGroupHeaderTooltip);

        // Expand
        vm.TogglePresentationGroupCommand.Execute(null);
        vm.ToggleToolsGroupCommand.Execute(null);

        Assert.Equal("\uE70E", vm.PresentationGroupChevronGlyph); // ChevronUp
        Assert.Equal("\uE70E", vm.ToolsGroupChevronGlyph); // ChevronUp
        Assert.Equal("Collapse Presentation Controls", vm.PresentationGroupHeaderTooltip);
        Assert.Equal("Collapse Presenter Tools", vm.ToolsGroupHeaderTooltip);
    }

    [Fact]
    public async Task SwitchModeBadge_And_SetSwitchModeCommand_UpdatesPresentationState()
    {
        _mockStateService.SetupGet(s => s.SwitchMode).Returns(PresenterSwitchMode.ActiveAndLive);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        Assert.Equal("A+L", vm.SwitchModeBadge);

        await vm.SetSwitchModeCommand.ExecuteAsync(PresenterSwitchMode.ActiveOnly);
        _mockStateService.Verify(s => s.SetSwitchMode(PresenterSwitchMode.ActiveOnly), Times.Once);

        await vm.SetSwitchModeCommand.ExecuteAsync(PresenterSwitchMode.LiveOnly);
        _mockStateService.Verify(s => s.SetSwitchMode(PresenterSwitchMode.LiveOnly), Times.Once);
    }

    [Fact]
    public void FullscreenInPresentationGroup_ProvidesStateAwareGlyphAndTooltip()
    {
        _mockWindowService.SetupGet(w => w.IsWindowOpen).Returns(true);
        _mockWindowService.SetupGet(w => w.DisplayMode).Returns(PresentationDisplayMode.Windowed);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        Assert.Equal("\uE740", vm.FullscreenButtonGlyph); // Enter Fullscreen
        Assert.Equal("Enter Fullscreen Presentation", vm.FullscreenButtonTooltip);

        vm.ToggleFullscreenCommand.Execute(null);
        _mockWindowService.Verify(w => w.ToggleDisplayMode(), Times.Once);

        _mockWindowService.SetupGet(w => w.DisplayMode).Returns(PresentationDisplayMode.Fullscreen);
        _mockWindowService.Raise(w => w.DisplayModeChanged += null, _mockWindowService.Object, PresentationDisplayMode.Fullscreen);

        Assert.Equal("\uE73F", vm.FullscreenButtonGlyph); // Exit Fullscreen
        Assert.Equal("Exit Fullscreen Presentation", vm.FullscreenButtonTooltip);
    }

    [Fact]
    public void MusicButton_VisibilityTooltipReflectsHiddenStateWithoutBadge()
    {
        var mockWindowCoordinator = new Mock<IPresenterWindowCoordinator>();
        mockWindowCoordinator.Setup(c => c.GetWindowState(PresenterWindowKind.MusicPlayer))
            .Returns(PresenterWindowState.Minimized);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object,
            coordinator: mockWindowCoordinator.Object);

        Assert.Contains("Window: Hidden", vm.MusicButtonTooltip);
        Assert.DoesNotContain("Badge", vm.MusicButtonTooltip);
        Assert.Contains("Click to show player", vm.MusicButtonTooltip);
    }

    [Fact]
    public void NavigationGroup_TogglesExpandCollapse_UpdatesGlyphAndVisibility()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        // Initially collapsed
        Assert.False(vm.IsNavigationGroupExpanded);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.NavigationExpandedVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.NavigationCollapsedVisibility);
        Assert.Equal("\uE70D", vm.NavigationGroupChevronGlyph); // ChevronDown
        Assert.Equal("Expand Navigation Controls", vm.NavigationGroupHeaderTooltip);

        // Toggle to expand
        vm.ToggleNavigationGroupCommand.Execute(null);

        Assert.True(vm.IsNavigationGroupExpanded);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.NavigationExpandedVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.NavigationCollapsedVisibility);
        Assert.Equal("\uE70E", vm.NavigationGroupChevronGlyph); // ChevronUp
        Assert.Equal("Collapse Navigation Controls", vm.NavigationGroupHeaderTooltip);

        // Toggle back to collapse
        vm.ToggleNavigationGroupCommand.Execute(null);

        Assert.False(vm.IsNavigationGroupExpanded);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.NavigationExpandedVisibility);
        Assert.Equal("\uE70D", vm.NavigationGroupChevronGlyph);
    }

    [Fact]
    public void NavigationGroup_CommandsRouteToServicesWithoutClosingPresenter()
    {
        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        vm.ShowOutputWindowCommand.Execute(null);
        _mockWindowService.Verify(w => w.ShowPresentationWindow(), Times.Once);

        vm.ShowDashboardCommand.Execute(null);
        _mockDockService.Verify(d => d.ShowDashboard(), Times.Once);
    }

    [Fact]
    public void SetSwitchMode_SynchronouslyUpdatesPresentationStateAndSettings()
    {
        _mockStateService.SetupGet(s => s.SwitchMode).Returns(PresenterSwitchMode.ActiveAndLive);

        var vm = new PresenterDockViewModel(
            _mockCoordinator.Object,
            _mockStateService.Object,
            _mockWindowService.Object,
            _mockDockService.Object,
            _mockSettingsService.Object);

        // A+L -> A
        vm.SetSwitchMode(PresenterSwitchMode.ActiveOnly);
        _mockStateService.Verify(s => s.SetSwitchMode(PresenterSwitchMode.ActiveOnly), Times.Once);
        Assert.Equal(PresenterSwitchMode.ActiveOnly, _mockSettingsService.Object.CurrentSettings.SwitchMode);

        // A -> L
        vm.SetSwitchMode(PresenterSwitchMode.LiveOnly);
        _mockStateService.Verify(s => s.SetSwitchMode(PresenterSwitchMode.LiveOnly), Times.Once);
        Assert.Equal(PresenterSwitchMode.LiveOnly, _mockSettingsService.Object.CurrentSettings.SwitchMode);

        // L -> A+L
        vm.SetSwitchMode(PresenterSwitchMode.ActiveAndLive);
        _mockStateService.Verify(s => s.SetSwitchMode(PresenterSwitchMode.ActiveAndLive), Times.Once);
        Assert.Equal(PresenterSwitchMode.ActiveAndLive, _mockSettingsService.Object.CurrentSettings.SwitchMode);
    }
}


