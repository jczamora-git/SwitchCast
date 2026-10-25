using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using SwitchCast.Models.Music;
using SwitchCast.Models.Presenter;
using SwitchCast.Services.Music;
using SwitchCast.Services.Presenter;

using SwitchCast.Services.Media;

namespace SwitchCast.ViewModels;

/// <summary>
/// ViewModel managing the independent floating Music &amp; Playlists window,
/// synchronized with the authoritative application-wide IBackgroundMusicService.
/// </summary>
public partial class MusicPlayerWindowViewModel : ObservableObject, IDisposable
{
    private readonly IBackgroundMusicService _musicService;
    private readonly IPresenterWindowCoordinator? _coordinator;
    private readonly IMusicPlayerWindowService? _windowService;
    private readonly IMediaPickerService? _mediaPickerService;
    private DispatcherQueue? _dispatcherQueue;
    private bool _isScrubbing;
    private double _scrubbingPositionSeconds;
    private bool _disposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MainPlayerVisibility))]
    [NotifyPropertyChangedFor(nameof(PlaylistVisibility))]
    private bool _isPlaylistView;

    public Microsoft.UI.Xaml.Visibility MainPlayerVisibility => IsPlaylistView ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
    public Microsoft.UI.Xaml.Visibility PlaylistVisibility => IsPlaylistView ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;

    public MusicPlayerWindowViewModel(
        IBackgroundMusicService musicService,
        IPresenterWindowCoordinator? coordinator = null,
        IMusicPlayerWindowService? windowService = null,
        IMediaPickerService? mediaPickerService = null)
    {
        _musicService = musicService ?? throw new ArgumentNullException(nameof(musicService));
        _coordinator = coordinator;
        _windowService = windowService;
        _mediaPickerService = mediaPickerService;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        _musicService.PlaybackStateChanged += OnPlaybackStateChanged;
        _musicService.TrackChanged += OnTrackChanged;
        _musicService.PlaylistChanged += OnPlaylistChanged;
        _musicService.PositionChanged += OnPositionChanged;

        UpdateActivePlaylistFlags();
    }

    public void SetDispatcherQueue(DispatcherQueue? dispatcherQueue)
    {
        _dispatcherQueue = dispatcherQueue;
    }

    public string TrackTitle => _musicService.CurrentTrack?.Title ?? "No Track Loaded";

    public string PlaylistName => _musicService.CurrentPlaylist?.Name ?? "No Playlist Selected";

    public bool IsPlaying => _musicService.IsPlaying;

    public string PlayPauseGlyph => _musicService.IsPlaying ? "\uE769" : "\uE768";

    public string PlayPauseTooltip => _musicService.IsPlaying ? "Pause (Ctrl+Shift+U)" : "Play (Ctrl+Shift+U)";

    public double DurationSeconds => Math.Max(0.0, _musicService.Duration.TotalSeconds);

    public double PositionSeconds
    {
        get => _isScrubbing ? _scrubbingPositionSeconds : Math.Max(0.0, _musicService.Position.TotalSeconds);
        set
        {
            if (_isScrubbing)
            {
                _scrubbingPositionSeconds = value;
                OnPropertyChanged(nameof(PositionSeconds));
                OnPropertyChanged(nameof(PositionText));
            }
        }
    }

    public string PositionText
    {
        get
        {
            var pos = _isScrubbing ? TimeSpan.FromSeconds(_scrubbingPositionSeconds) : _musicService.Position;
            var dur = _musicService.Duration;
            return $"{FormatTime(pos)} / {FormatTime(dur)}";
        }
    }

    public double Volume
    {
        get => Math.Round(_musicService.Volume * 100.0);
        set
        {
            double normalized = Math.Clamp(value / 100.0, 0.0, 1.0);
            if (Math.Abs(_musicService.Volume - normalized) > 0.005)
            {
                _musicService.Volume = normalized;
                OnPropertyChanged(nameof(Volume));
                OnPropertyChanged(nameof(VolumePercentText));
            }
        }
    }

    public string VolumePercentText => $"{(int)Math.Round(_musicService.Volume * 100.0)}%";

    public bool IsMuted => _musicService.IsMuted;

    public string MuteGlyph => _musicService.IsMuted ? "\uE74F" : (_musicService.Volume > 0.5 ? "\uE767" : "\uE993");

    public string MuteTooltip => _musicService.IsMuted ? "Unmute" : "Mute";

    public bool IsShuffleEnabled
    {
        get => _musicService.IsShuffleEnabled;
        set
        {
            if (_musicService.IsShuffleEnabled != value)
            {
                _musicService.IsShuffleEnabled = value;
                OnPropertyChanged(nameof(IsShuffleEnabled));
                OnPropertyChanged(nameof(ShuffleOpacity));
            }
        }
    }

    public double ShuffleOpacity => _musicService.IsShuffleEnabled ? 1.0 : 0.5;

    public MusicRepeatMode RepeatMode
    {
        get => _musicService.RepeatMode;
        set
        {
            if (_musicService.RepeatMode != value)
            {
                _musicService.RepeatMode = value;
                OnPropertyChanged(nameof(RepeatMode));
                OnPropertyChanged(nameof(RepeatGlyph));
                OnPropertyChanged(nameof(RepeatOpacity));
            }
        }
    }

    public string RepeatGlyph => _musicService.RepeatMode == MusicRepeatMode.RepeatOne ? "\uE8ED" : "\uE8EE";

    public double RepeatOpacity => _musicService.RepeatMode == MusicRepeatMode.RepeatOff ? 0.5 : 1.0;

    public IReadOnlyList<MusicPlaylist> Playlists => _musicService.Playlists;

    public IEnumerable<MusicPlaylist> DefaultPlaylists =>
        Playlists.Where(p => p != null && (p.IsDefault || string.Equals(p.Name, "Default Playlist", StringComparison.OrdinalIgnoreCase)));

    public IEnumerable<MusicPlaylist> UserPlaylists =>
        Playlists.Where(p => p != null && !p.IsDefault && !string.Equals(p.Name, "Default Playlist", StringComparison.OrdinalIgnoreCase));

    public MusicPlaylist? ActivePlaylist
    {
        get => _musicService.CurrentPlaylist;
        set
        {
            if (value is not null && value != _musicService.CurrentPlaylist)
            {
                _musicService.SetActivePlaylist(value.Id);
                UpdateActivePlaylistFlags();
                NotifyPlaylistsUpdated();
            }
        }
    }

    public IEnumerable<MusicTrack> ActivePlaylistTracks => _musicService.CurrentPlaylist?.Tracks ?? Enumerable.Empty<MusicTrack>();

    public Microsoft.UI.Xaml.Visibility ActivePlaylistEmptyVisibility =>
        (!ActivePlaylistTracks.Any()) ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;

    [RelayCommand]
    public void SelectPlaylist(MusicPlaylist? playlist)
    {
        if (playlist is not null)
        {
            _musicService.SetActivePlaylist(playlist.Id);
            UpdateActivePlaylistFlags();
            NotifyPlaylistsUpdated();
        }
    }

    [RelayCommand]
    public void TogglePlaylistView()
    {
        IsPlaylistView = !IsPlaylistView;
        if (IsPlaylistView)
        {
            UpdateActivePlaylistFlags();
            NotifyPlaylistsUpdated();
        }
    }

    [RelayCommand]
    public void BackToPlayer()
    {
        IsPlaylistView = false;
    }

    [RelayCommand]
    public async Task ImportAudio()
    {
        if (_mediaPickerService is null) return;
        try
        {
            var files = await _mediaPickerService.PickAudioFilesAsync();
            if (files is not null && files.Count > 0)
            {
                var target = ActivePlaylist ?? Playlists.FirstOrDefault();
                if (target is null)
                {
                    target = _musicService.CreatePlaylist("Default Playlist");
                }
                await _musicService.AddTracksAsync(target.Id, files);
                await _musicService.SavePlaylistsAsync();
                NotifyPlaylistsUpdated();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MusicPlayer] Import error: {ex.Message}");
        }
    }

    [RelayCommand]
    public async Task CreateNewPlaylist()
    {
        try
        {
            int count = Playlists.Count + 1;
            var newPl = _musicService.CreatePlaylist($"Playlist {count}");
            ActivePlaylist = newPl;
            await _musicService.SavePlaylistsAsync();
            NotifyPlaylistsUpdated();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MusicPlayer] Create playlist error: {ex.Message}");
        }
    }

    [RelayCommand]
    public async Task DeletePlaylist(MusicPlaylist? playlist)
    {
        if (playlist is null) return;
        if (playlist.IsDefault || playlist.Name.Equals("Default Playlist", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            _musicService.DeletePlaylist(playlist.Id);
            await _musicService.SavePlaylistsAsync();
            NotifyPlaylistsUpdated();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MusicPlayer] Delete playlist error: {ex.Message}");
        }
    }

    private void NotifyPlaylistsUpdated()
    {
        OnPropertyChanged(nameof(Playlists));
        OnPropertyChanged(nameof(DefaultPlaylists));
        OnPropertyChanged(nameof(UserPlaylists));
        OnPropertyChanged(nameof(ActivePlaylist));
        OnPropertyChanged(nameof(ActivePlaylistTracks));
        OnPropertyChanged(nameof(ActivePlaylistEmptyVisibility));
    }

    [RelayCommand]
    public void TogglePlayPause()
    {
        _musicService.TogglePlayPause();
    }

    [RelayCommand]
    public async Task PreviousTrack()
    {
        await _musicService.PreviousTrackAsync();
    }

    [RelayCommand]
    public async Task NextTrack()
    {
        await _musicService.NextTrackAsync();
    }

    [RelayCommand]
    public void ToggleMute()
    {
        _musicService.IsMuted = !_musicService.IsMuted;
        OnPropertyChanged(nameof(IsMuted));
        OnPropertyChanged(nameof(MuteGlyph));
        OnPropertyChanged(nameof(MuteTooltip));
    }

    [RelayCommand]
    public void ToggleShuffle()
    {
        IsShuffleEnabled = !IsShuffleEnabled;
    }

    [RelayCommand]
    public void ToggleRepeat()
    {
        RepeatMode = RepeatMode switch
        {
            MusicRepeatMode.RepeatOff => MusicRepeatMode.RepeatAll,
            MusicRepeatMode.RepeatAll => MusicRepeatMode.RepeatOne,
            _ => MusicRepeatMode.RepeatOff
        };
    }

    [RelayCommand]
    public async Task PlayTrack(MusicTrack? track)
    {
        if (track is not null)
        {
            await _musicService.PlayTrackAsync(track);
        }
    }

    public void StartScrubbing()
    {
        _isScrubbing = true;
        _scrubbingPositionSeconds = _musicService.Position.TotalSeconds;
    }

    public void CompleteScrubbing(double positionSeconds)
    {
        _isScrubbing = false;
        _musicService.Seek(TimeSpan.FromSeconds(positionSeconds));
        OnPropertyChanged(nameof(PositionSeconds));
        OnPropertyChanged(nameof(PositionText));
    }

    [RelayCommand]
    public void Minimize()
    {
        if (_coordinator is not null)
        {
            _coordinator.MinimizeWindow(PresenterWindowKind.MusicPlayer);
        }
        else
        {
            _windowService?.MinimizeWindow();
        }
    }

    [RelayCommand]
    public void Close()
    {
        if (_coordinator is not null)
        {
            _coordinator.CloseWindow(PresenterWindowKind.MusicPlayer);
        }
        else
        {
            _windowService?.CloseWindow();
        }
    }

    private void OnPlaybackStateChanged(object? sender, EventArgs e)
    {
        RunOnUIThread(() =>
        {
            OnPropertyChanged(nameof(IsPlaying));
            OnPropertyChanged(nameof(PlayPauseGlyph));
            OnPropertyChanged(nameof(PlayPauseTooltip));
            OnPropertyChanged(nameof(PositionText));
        });
    }

    private void OnTrackChanged(object? sender, EventArgs e)
    {
        RunOnUIThread(() =>
        {
            OnPropertyChanged(nameof(TrackTitle));
            OnPropertyChanged(nameof(DurationSeconds));
            OnPropertyChanged(nameof(PositionSeconds));
            OnPropertyChanged(nameof(PositionText));
            OnPropertyChanged(nameof(ActivePlaylistTracks));
            OnPropertyChanged(nameof(ActivePlaylistEmptyVisibility));
        });
    }

    private void OnPlaylistChanged(object? sender, EventArgs e)
    {
        RunOnUIThread(() =>
        {
            UpdateActivePlaylistFlags();
            OnPropertyChanged(nameof(PlaylistName));
            OnPropertyChanged(nameof(Playlists));
            OnPropertyChanged(nameof(DefaultPlaylists));
            OnPropertyChanged(nameof(UserPlaylists));
            OnPropertyChanged(nameof(ActivePlaylist));
            OnPropertyChanged(nameof(ActivePlaylistTracks));
            OnPropertyChanged(nameof(ActivePlaylistEmptyVisibility));
        });
    }

    public void UpdateActivePlaylistFlags()
    {
        var current = _musicService.CurrentPlaylist;
        var playlists = _musicService.Playlists;
        if (playlists == null) return;

        foreach (var p in playlists)
        {
            if (p != null)
            {
                p.IsActive = (current != null && p.Id == current.Id);
            }
        }
    }

    private void OnPositionChanged(object? sender, TimeSpan position)
    {
        if (!_isScrubbing)
        {
            RunOnUIThread(() =>
            {
                OnPropertyChanged(nameof(PositionSeconds));
                OnPropertyChanged(nameof(PositionText));
            });
        }
    }

    private void RunOnUIThread(Action action)
    {
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(() => action());
        }
        else
        {
            action();
        }
    }

    private static string FormatTime(TimeSpan time)
    {
        return time.TotalHours >= 1
            ? time.ToString(@"h\:mm\:ss")
            : time.ToString(@"m\:ss");
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _musicService.PlaybackStateChanged -= OnPlaybackStateChanged;
            _musicService.TrackChanged -= OnTrackChanged;
            _musicService.PlaylistChanged -= OnPlaylistChanged;
            _musicService.PositionChanged -= OnPositionChanged;
        }
    }
}
