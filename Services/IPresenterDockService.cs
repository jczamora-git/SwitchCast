namespace SwitchCast.Services;

/// <summary>
/// Service managing the single instance, lifecycle, and visibility of the Floating Presenter Dock Window.
/// </summary>
public interface IPresenterDockService
{
    /// <summary>
    /// Gets whether the presenter dock window is currently open.
    /// </summary>
    bool IsDockOpen { get; }

    /// <summary>
    /// Gets the native Win32 window handle (HWND) of the dock window, or IntPtr.Zero if closed.
    /// </summary>
    IntPtr DockWindowHandle { get; }

    /// <summary>
    /// Gets the native Win32 window handle (HWND) of the currently active dock popup menu window, or IntPtr.Zero if closed.
    /// </summary>
    IntPtr ActiveMenuWindowHandle { get; }

    /// <summary>
    /// Gets whether the presenter dock window is currently minimized.
    /// </summary>
    bool IsMinimized { get; }

    /// <summary>
    /// Gets whether the presenter dock window is currently in auto-hidden top-edge mode.
    /// </summary>
    bool IsAutoHidden { get; }

    /// <summary>
    /// Event raised when the presenter dock window is opened.
    /// </summary>
    event EventHandler? DockOpened;

    /// <summary>
    /// Event raised when the presenter dock window is closed.
    /// </summary>
    event EventHandler? DockClosed;

    /// <summary>
    /// Event raised when the presenter dock window is minimized.
    /// </summary>
    event EventHandler? DockMinimized;

    /// <summary>
    /// Event raised when the presenter dock window is restored from minimized or auto-hidden.
    /// </summary>
    event EventHandler? DockRestored;

    /// <summary>
    /// Event raised when the presenter dock window enters top-edge auto-hidden state.
    /// </summary>
    event EventHandler? DockAutoHidden;

    /// <summary>
    /// Event raised when the presenter dock window temporarily slides down on hover.
    /// </summary>
    event EventHandler? DockRevealed;

    /// <summary>
    /// Gets the active PresenterDockViewModel instance owned by the open Presenter Dock window, or null if closed.
    /// </summary>
    object? ActiveViewModel { get; }

    /// <summary>
    /// Opens or brings the presenter dock window to the foreground.
    /// </summary>
    void ShowDock();

    /// <summary>
    /// Opens the presenter dock window, optionally without stealing foreground focus.
    /// </summary>
    void ShowDock(bool activate);

    /// <summary>
    /// Re-asserts the presenter dock as topmost without activating.
    /// </summary>
    void ReassertTopmost();

    /// <summary>
    /// Closes the presenter dock window if open.
    /// </summary>
    void CloseDock();

    /// <summary>
    /// Toggles the visibility of the presenter dock window.
    /// </summary>
    void ToggleDock();

    /// <summary>
    /// Minimizes the presenter dock window.
    /// </summary>
    void MinimizeDock();

    /// <summary>
    /// Restores the presenter dock window to visible foreground.
    /// </summary>
    void RestoreDock();

    /// <summary>
    /// Requests bringing the main application dashboard to the foreground.
    /// </summary>
    void ShowDashboard();

    /// <summary>
    /// Event raised when the main dashboard is requested to be shown.
    /// </summary>
    event EventHandler? RequestShowDashboard;

    /// <summary>
    /// Configures the authoritative UI thread DispatcherQueue for Presenter Dock Window lifecycle.
    /// </summary>
    void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue);
}
