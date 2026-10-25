using Moq;
using SwitchCast.Models.Music;
using SwitchCast.Models.Presenter;
using SwitchCast.Services.Music;
using SwitchCast.Services.Presenter;
using SwitchCast.ViewModels;
using Xunit;

namespace SwitchCast.Tests.Services;

public class MusicPlayerWindowSyncTests
{
    private readonly Mock<IBackgroundMusicService> _musicServiceMock = new();
    private readonly Mock<IPresenterWindowCoordinator> _coordinatorMock = new();
    private readonly Mock<IMusicPlayerWindowService> _windowServiceMock = new();

    private MusicPlayerWindowViewModel CreateViewModel()
    {
        return new MusicPlayerWindowViewModel(
            _musicServiceMock.Object,
            _coordinatorMock.Object,
            _windowServiceMock.Object);
    }

    [Fact]
    public void ViewModel_ReflectsTrackAndPlaylistState()
    {
        var track = new MusicTrack { Title = "Presenter Theme", Artist = "Composer", Duration = TimeSpan.FromSeconds(180) };
        var playlist = new MusicPlaylist { Name = "Conference Ambient" };

        _musicServiceMock.SetupGet(m => m.CurrentTrack).Returns(track);
        _musicServiceMock.SetupGet(m => m.CurrentPlaylist).Returns(playlist);
        _musicServiceMock.SetupGet(m => m.IsPlaying).Returns(true);
        _musicServiceMock.SetupGet(m => m.Duration).Returns(TimeSpan.FromSeconds(180));
        _musicServiceMock.SetupGet(m => m.Position).Returns(TimeSpan.FromSeconds(45));

        using var vm = CreateViewModel();

        Assert.Equal("Presenter Theme", vm.TrackTitle);
        Assert.Equal("Conference Ambient", vm.PlaylistName);
        Assert.True(vm.IsPlaying);
        Assert.Equal(180, vm.DurationSeconds);
        Assert.Equal(45, vm.PositionSeconds);
    }

    [Fact]
    public void TogglePlayPause_CallsServiceTogglePlayPause()
    {
        using var vm = CreateViewModel();

        vm.TogglePlayPauseCommand.Execute(null);

        _musicServiceMock.Verify(m => m.TogglePlayPause(), Times.Once);
    }

    [Fact]
    public void NextAndPreviousCommands_CallServiceMethods()
    {
        using var vm = CreateViewModel();

        vm.NextTrackCommand.Execute(null);
        _musicServiceMock.Verify(m => m.NextTrackAsync(), Times.Once);

        vm.PreviousTrackCommand.Execute(null);
        _musicServiceMock.Verify(m => m.PreviousTrackAsync(), Times.Once);
    }

    [Fact]
    public void VolumeAndMute_SynchronizeWithService()
    {
        _musicServiceMock.SetupProperty(m => m.Volume, 0.75);
        _musicServiceMock.SetupProperty(m => m.IsMuted, false);

        using var vm = CreateViewModel();

        vm.Volume = 50.0;
        Assert.Equal(0.5, _musicServiceMock.Object.Volume);

        vm.ToggleMuteCommand.Execute(null);
        Assert.True(_musicServiceMock.Object.IsMuted);
    }

    [Fact]
    public void MinimizeCommand_CallsCoordinatorOrServiceMinimize_WithoutStoppingPlayback()
    {
        using var vm = CreateViewModel();

        vm.MinimizeCommand.Execute(null);

        _coordinatorMock.Verify(c => c.MinimizeWindow(PresenterWindowKind.MusicPlayer), Times.Once);
        // Playback must NOT be stopped or paused
        _musicServiceMock.Verify(m => m.Stop(), Times.Never);
        _musicServiceMock.Verify(m => m.Pause(), Times.Never);
    }

    [Fact]
    public void CloseCommand_CallsCoordinatorOrServiceClose_WithoutDisposingMusicService()
    {
        using var vm = CreateViewModel();

        vm.CloseCommand.Execute(null);

        _coordinatorMock.Verify(c => c.CloseWindow(PresenterWindowKind.MusicPlayer), Times.Once);
        // Authoritative music service must NOT be disposed
        _musicServiceMock.Verify(m => m.Dispose(), Times.Never);
    }

    [Fact]
    public void PlaylistGrouping_DistinguishesDefaultAndUserPlaylists()
    {
        var defaultPl = new MusicPlaylist { Name = "Default Playlist", IsDefault = true };
        var customPl = new MusicPlaylist { Name = "Tech Talk Intro", IsDefault = false };
        _musicServiceMock.SetupGet(m => m.Playlists).Returns(new List<MusicPlaylist> { defaultPl, customPl });

        using var vm = CreateViewModel();

        var defaults = vm.DefaultPlaylists.ToList();
        var customs = vm.UserPlaylists.ToList();

        Assert.Single(defaults);
        Assert.Equal("Default Playlist", defaults[0].Name);

        Assert.Single(customs);
        Assert.Equal("Tech Talk Intro", customs[0].Name);
    }

    [Fact]
    public void TogglePlaylistView_SwitchesViewsAndVisibility()
    {
        using var vm = CreateViewModel();

        Assert.False(vm.IsPlaylistView);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.MainPlayerVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.PlaylistVisibility);

        vm.TogglePlaylistViewCommand.Execute(null);

        Assert.True(vm.IsPlaylistView);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.MainPlayerVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.PlaylistVisibility);

        vm.BackToPlayerCommand.Execute(null);

        Assert.False(vm.IsPlaylistView);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.MainPlayerVisibility);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.PlaylistVisibility);
    }

    [Fact]
    public async Task DeletePlaylist_DeletesUserPlaylistButPreservesDefault()
    {
        var defaultPl = new MusicPlaylist { Name = "Default Playlist", IsDefault = true };
        var customPl = new MusicPlaylist { Id = "custom-1", Name = "User Playlist", IsDefault = false };

        using var vm = CreateViewModel();

        // Attempt to delete default playlist -> ignored
        await vm.DeletePlaylist(defaultPl);
        _musicServiceMock.Verify(m => m.DeletePlaylist(It.IsAny<string>()), Times.Never);

        // Delete user playlist -> calls service
        await vm.DeletePlaylist(customPl);
        _musicServiceMock.Verify(m => m.DeletePlaylist("custom-1"), Times.Once);
    }

    [Fact]
    public void MusicPlaylist_NullSafeProperties_DoNotThrowWithNullTracks()
    {
        var playlist = new MusicPlaylist
        {
            Id = "pl-null",
            Name = "Empty/Null Test",
            Tracks = null!
        };

        // None of these property accesses should throw NullReferenceException
        Assert.Equal(TimeSpan.Zero, playlist.TotalDuration);
        Assert.Equal(0, playlist.TrackCount);
        Assert.Equal("0 tracks", playlist.TrackCountText);
        Assert.Equal("0 tracks • 0:00", playlist.SummaryText);
        Assert.False(playlist.HasTracks);
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, playlist.EmptyTracksVisibility);
    }

    [Fact]
    public void SelectPlaylist_CallsServiceAndUpdatesActiveFlags()
    {
        var defaultPl = new MusicPlaylist { Id = "pl-1", Name = "Default Playlist", IsDefault = true };
        var customPl = new MusicPlaylist { Id = "pl-2", Name = "Custom Playlist", IsDefault = false };
        var playlists = new List<MusicPlaylist> { defaultPl, customPl };

        _musicServiceMock.SetupGet(m => m.Playlists).Returns(playlists);
        _musicServiceMock.SetupGet(m => m.CurrentPlaylist).Returns(customPl);

        using var vm = CreateViewModel();

        vm.SelectPlaylist(customPl);

        _musicServiceMock.Verify(m => m.SetActivePlaylist("pl-2"), Times.Once);
        Assert.False(defaultPl.IsActive);
        Assert.True(customPl.IsActive);
    }

    [Fact]
    public void TogglePlaylistView_Rapid20xSwitches_PreservesStateWithoutException()
    {
        var defaultPl = new MusicPlaylist { Id = "pl-1", Name = "Default Playlist", IsDefault = true };
        _musicServiceMock.SetupGet(m => m.Playlists).Returns(new List<MusicPlaylist> { defaultPl });
        _musicServiceMock.SetupGet(m => m.CurrentPlaylist).Returns(defaultPl);
        _musicServiceMock.SetupGet(m => m.IsPlaying).Returns(true);

        using var vm = CreateViewModel();

        for (int i = 0; i < 20; i++)
        {
            vm.TogglePlaylistViewCommand.Execute(null);
            Assert.True(vm.IsPlaylistView);
            Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.PlaylistVisibility);

            vm.BackToPlayerCommand.Execute(null);
            Assert.False(vm.IsPlaylistView);
            Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.MainPlayerVisibility);
        }

        // Verify playback was never stopped during view transitions
        _musicServiceMock.Verify(m => m.Stop(), Times.Never);
        _musicServiceMock.Verify(m => m.Pause(), Times.Never);
        _musicServiceMock.Verify(m => m.Seek(It.IsAny<TimeSpan>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task PlayTrack_CallsServicePlayTrackAsync()
    {
        var track = new MusicTrack { Id = "tr-1", Title = "Keynote Theme" };
        using var vm = CreateViewModel();

        await vm.PlayTrack(track);

        _musicServiceMock.Verify(m => m.PlayTrackAsync(track), Times.Once);
    }

    [Fact]
    public void ActivePlaylistEmptyVisibility_ReflectsTrackPresence()
    {
        var emptyPlaylist = new MusicPlaylist { Name = "Empty", Tracks = new System.Collections.ObjectModel.ObservableCollection<MusicTrack>() };
        _musicServiceMock.SetupGet(m => m.CurrentPlaylist).Returns(emptyPlaylist);

        using var vm = CreateViewModel();
        Assert.Equal(Microsoft.UI.Xaml.Visibility.Visible, vm.ActivePlaylistEmptyVisibility);
        Assert.Empty(vm.ActivePlaylistTracks);

        var populatedPlaylist = new MusicPlaylist
        {
            Name = "Populated",
            Tracks = new System.Collections.ObjectModel.ObservableCollection<MusicTrack>
            {
                new MusicTrack { Id = "1", Title = "Intro Track", Duration = TimeSpan.FromSeconds(60) }
            }
        };
        _musicServiceMock.SetupGet(m => m.CurrentPlaylist).Returns(populatedPlaylist);

        // Notify playlist change
        _musicServiceMock.Raise(m => m.PlaylistChanged += null, EventArgs.Empty);

        Assert.Equal(Microsoft.UI.Xaml.Visibility.Collapsed, vm.ActivePlaylistEmptyVisibility);
        Assert.Single(vm.ActivePlaylistTracks);
    }
}


