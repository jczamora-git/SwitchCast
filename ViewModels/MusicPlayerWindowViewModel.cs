using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using SwitchCast.Models.Music;
using SwitchCast.Models.Presenter;
using SwitchCast.Services.Music;
using SwitchCast.Services.Presenter;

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
    private DispatcherQueue? _dispatcherQueue;
    private bool _isScrubbing;
    private double _scrubbingPositionSeconds;
    private bool _disposed;

    public MusicPlayerWindowViewModel(
        IBackgroundMusicService musicService,
        IPresenterWindowCoordinator? coordinator = null,
        IMusicPlayerWindowService? windowService = null)
    {
        _musicService = musicService ?? throw new ArgumentNullException(nameof(musicService));
        _coordinator = coordinator;
        _windowService = windowService;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        _musicService.PlaybackStateChanged += OnPlaybackStateChanged;
        _musicService.TrackChanged += OnTrackChanged;
        _musicService.PlaylistChanged += OnPlaylistChanged;
        _musicService.PositionChanged += OnPositionChanged;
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

    public MusicPlaylist? ActivePlaylist
    {
        get => _musicService.CurrentPlaylist;
        set
        {
            if (value is not null && value != _musicService.CurrentPlaylist)
            {
                _musicService.SetActivePlaylist(value.Id);
            }
        }
    }

    public IEnumerable<MusicTrack> ActivePlaylistTracks => _musicService.CurrentPlaylist?.Tracks ?? Enumerable.Empty<MusicTrack>();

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
        });
    }

    private void OnPlaylistChanged(object? sender, EventArgs e)
    {
        RunOnUIThread(() =>
        {
            OnPropertyChanged(nameof(PlaylistName));
            OnPropertyChanged(nameof(Playlists));
            OnPropertyChanged(nameof(ActivePlaylist));
            OnPropertyChanged(nameof(ActivePlaylistTracks));
        });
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
