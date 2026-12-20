namespace SwitchCast.Services.Presenter;

/// <summary>
/// Service managing the single instance, lifecycle, and visibility of the independent floating Region Zoom toolbar window.
/// </summary>
public interface IRegionZoomToolbarService
{
    bool IsOpen { get; }

    bool IsMinimized { get; }

    IntPtr WindowHandle { get; }

    event EventHandler? Opened;
    event EventHandler? Closed;
    event EventHandler? Minimized;
    event EventHandler? Restored;

    void ShowToolbar();
    void MinimizeToolbar();
    void RestoreToolbar();
    void CloseToolbar();
    void ToggleToolbar();
    void ReassertTopmost();
    void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue);
}
