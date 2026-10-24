namespace SwitchCast.Models.Presenter;

/// <summary>
/// Represents the visual and lifecycle state of a presenter workspace window.
/// </summary>
public enum PresenterWindowState
{
    /// <summary>
    /// The window is not open or has been destroyed.
    /// </summary>
    Closed,

    /// <summary>
    /// The window is open and visibly displayed on the desktop.
    /// </summary>
    Visible,

    /// <summary>
    /// The window is open but currently minimized into the taskbar or background.
    /// </summary>
    Minimized,

    /// <summary>
    /// The window is open but currently auto-hidden against the display edge, awaiting cursor hover.
    /// </summary>
    AutoHidden
}
