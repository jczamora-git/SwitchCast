using SwitchCast.Models.Annotations;

namespace SwitchCast.Services.Annotations;

/// <summary>
/// Service managing the lifecycle, input modes, target tracking, and rendering of the
/// native Win32 layered transparent desktop annotation overlay (Surface A).
/// </summary>
public interface IDesktopAnnotationOverlayService : IDisposable
{
    /// <summary>
    /// Gets whether the desktop annotation overlay is currently active and visible.
    /// </summary>
    bool IsActive { get; }

    /// <summary>
    /// Gets or sets the current input mode (Pointer click-through or Draw).
    /// </summary>
    DesktopAnnotationInputMode InputMode { get; set; }

    /// <summary>
    /// Event fired when the input mode changes between Pointer and Draw.
    /// </summary>
    event EventHandler<DesktopAnnotationInputMode>? InputModeChanged;

    /// <summary>
    /// Toggles between Pointer mode and Draw mode.
    /// </summary>
    void ToggleDrawMode();

    /// <summary>
    /// Enters Draw mode so the presenter can draw directly over the demonstrated app.
    /// </summary>
    void EnterDrawMode();

    /// <summary>
    /// Exits Draw mode back to Pointer mode (WS_EX_TRANSPARENT click-through).
    /// </summary>
    void ExitDrawMode();

    /// <summary>
    /// Manually triggers a redraw of the desktop overlay surface.
    /// </summary>
    void RefreshOverlay();

    /// <summary>
    /// Sets the UI dispatcher queue for thread synchronization.
    /// </summary>
    void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue);
}
