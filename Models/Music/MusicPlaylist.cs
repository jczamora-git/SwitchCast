using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SwitchCast.Models.Music;

/// <summary>
/// Represents a named collection of background music tracks.
/// </summary>
public partial class MusicPlaylist : ObservableObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [ObservableProperty]
    private string _name = "New Playlist";

    [ObservableProperty]
    private bool _isDefault;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveBadgeVisibility))]
    private bool _isActive;

    public ObservableCollection<MusicTrack> Tracks { get; set; } = [];

    public TimeSpan TotalDuration => Tracks != null
        ? TimeSpan.FromTicks(Tracks.Where(t => t != null).Sum(t => t.Duration.Ticks))
        : TimeSpan.Zero;

    public int TrackCount => Tracks?.Count ?? 0;

    public string TrackCountText => $"{TrackCount} {(TrackCount == 1 ? "track" : "tracks")}";

    public string SummaryText => $"{TrackCount} {(TrackCount == 1 ? "track" : "tracks")} • {(TotalDuration.TotalHours >= 1 ? TotalDuration.ToString(@"h\:mm\:ss") : TotalDuration.ToString(@"m\:ss"))}";

    public bool HasTracks => (Tracks?.Count ?? 0) > 0;

    public Microsoft.UI.Xaml.Visibility EmptyTracksVisibility => (Tracks == null || Tracks.Count == 0)
        ? Microsoft.UI.Xaml.Visibility.Visible
        : Microsoft.UI.Xaml.Visibility.Collapsed;

    public Microsoft.UI.Xaml.Visibility ActiveBadgeVisibility => IsActive
        ? Microsoft.UI.Xaml.Visibility.Visible
        : Microsoft.UI.Xaml.Visibility.Collapsed;

    public void NotifyTracksChanged()
    {
        OnPropertyChanged(nameof(TotalDuration));
        OnPropertyChanged(nameof(TrackCount));
        OnPropertyChanged(nameof(TrackCountText));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(HasTracks));
        OnPropertyChanged(nameof(EmptyTracksVisibility));
    }
}
