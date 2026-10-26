using SwitchCast.Models.Presenter;

namespace SwitchCast.Services.Presenter;

/// <summary>
/// Centralized coordinator owning the lifecycle, visibility, and state of the modular floating presenter workspace windows:
/// SwitchDeck, Drawing Tools toolbar, and Music &amp; Playlists controller.
/// </summary>
public interface IPresenterWindowCoordinator
{
    /// <summary>
    /// Gets the current state (Closed, Visible, Minimized) of the specified presenter window.
    /// </summary>
    PresenterWindowState GetWindowState(PresenterWindowKind kind);

    /// <summary>
    /// Gets whether any presenter window is currently visible.
    /// </summary>
    bool IsAnyWindowVisible { get; }

    /// <summary>
    /// Gets whether any presenter window is currently open but minimized.
    /// </summary>
    bool IsAnyWindowMinimized { get; }

    /// <summary>
    /// Event raised whenever any presenter window changes state between Closed, Visible, and Minimized.
    /// </summary>
    event EventHandler<PresenterWindowKind>? WindowStateChanged;

    /// <summary>
    /// Opens or activates the specified presenter window.
    /// </summary>
    void ShowWindow(PresenterWindowKind kind);

    /// <summary>
    /// Opens the specified presenter window, optionally without stealing foreground focus.
    /// </summary>
    void ShowWindow(PresenterWindowKind kind, bool activate);

    /// <summary>
    /// Re-asserts the specified presenter window as topmost without activating.
    /// </summary>
    void ReassertTopmost(PresenterWindowKind kind);

    /// <summary>
    /// Minimizes the specified presenter window without interrupting the live presentation.
    /// </summary>
    void MinimizeWindow(PresenterWindowKind kind);

    /// <summary>
    /// Restores a minimized presenter window back to the screen foreground.
    /// </summary>
    void RestoreWindow(PresenterWindowKind kind);

    /// <summary>
    /// Closes the specified auxiliary presenter window.
    /// </summary>
    void CloseWindow(PresenterWindowKind kind);

    /// <summary>
    /// Toggles the specified presenter window between open and closed, or restores if minimized.
    /// </summary>
    void ToggleWindow(PresenterWindowKind kind);

    /// <summary>
    /// Minimizes all currently visible presenter windows at once.
    /// </summary>
    void MinimizeAll();

    /// <summary>
    /// Restores all presenter windows that were previously minimized.
    /// </summary>
    void RestoreAll();

    /// <summary>
    /// Closes all presenter windows safely (called when Presentation Output closes or application shuts down).
    /// </summary>
    void CloseAll();

    /// <summary>
    /// Configures the authoritative UI thread DispatcherQueue for presenter window lifecycle operations.
    /// </summary>
    void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue);
}
