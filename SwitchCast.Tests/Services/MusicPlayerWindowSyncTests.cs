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
}

