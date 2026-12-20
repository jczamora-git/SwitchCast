namespace SwitchCast.Models.Presenter;

/// <summary>
/// Identifies one of the floating presenter workspace auxiliary windows.
/// </summary>
public enum PresenterWindowKind
{
    /// <summary>
    /// Compact primary presentation controller (SwitchDeck).
    /// </summary>
    SwitchDeck,

    /// <summary>
    /// Independent floating drawing and live annotation toolbar.
    /// </summary>
    DrawingTools,

    /// <summary>
    /// Independent floating background music and playlist controller.
    /// </summary>
    MusicPlayer,

    /// <summary>
    /// Independent floating Region Zoom toolbar anchored on the right edge of the presenter monitor.
    /// </summary>
    RegionZoom
}
