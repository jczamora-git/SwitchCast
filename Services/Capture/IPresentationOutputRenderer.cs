using Microsoft.UI.Xaml.Media;
using Windows.Graphics.Capture;
using Windows.Graphics.Imaging;

namespace SwitchCast.Services.Capture;

/// <summary>
/// Renderer presenting live capture frames onto the dedicated Presentation Output Window.
/// </summary>
public interface IPresentationOutputRenderer : IDisposable
{
    /// <summary>
    /// The ImageSource bound to the presentation output XAML canvas.
    /// </summary>
    ImageSource? PresentationImageSource { get; }

    /// <summary>
    /// Gets whether frame updates are currently frozen (paused).
    /// </summary>
    bool IsFrozen { get; }

    /// <summary>
    /// Processes and renders an acquired Direct3D 11 capture frame to the presentation output surface.
    /// </summary>
    Task RenderFrameAsync(Direct3D11CaptureFrame frame);

    /// <summary>
    /// Renders an independently owned SoftwareBitmap directly to the presentation output surface.
    /// </summary>
    Task RenderBitmapAsync(SoftwareBitmap bitmap);

    /// <summary>
    /// Renders a thread-safe ref-counted bitmap directly to the presentation output surface with session generation validation.
    /// </summary>
    Task RenderSharedBitmapAsync(RefCountedSoftwareBitmap sharedBitmap, long generation = 0);

    /// <summary>
    /// Freezes the current frame on screen (for pause).
    /// </summary>
    void Freeze();

    /// <summary>
    /// Resumes live frame updates after pause.
    /// </summary>
    void Resume();

    /// <summary>
    /// Clears the presentation output image.
    /// </summary>
    void Clear();

    /// <summary>
    /// Gets whether GPU-resident presentation is currently active.
    /// </summary>
    bool IsGpuPresentationActive { get; }

    /// <summary>
    /// Gets the last recorded failure reason if GPU initialization or presentation failed.
    /// </summary>
    string? LastFailureReason { get; }

    /// <summary>
    /// Associates a WinUI 3 SwapChainPanel for GPU-resident presentation.
    /// </summary>
    void RegisterSwapChainPanel(object? panel);

    /// <summary>
    /// Re-evaluates settings and hardware capabilities to configure or synchronize the active presentation renderer mode.
    /// </summary>
    void RefreshRendererMode();

    /// <summary>
    /// Raised when a frame or bitmap finishes rendering to the output surface.
    /// </summary>
    event EventHandler? FrameRenderCompleted;

    /// <summary>
    /// Raised when the native captured frame content dimensions change.
    /// </summary>
    event EventHandler<(int Width, int Height)>? ContentSizeChanged;
}
