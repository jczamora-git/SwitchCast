using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.Imaging;
using SwitchCast.Services.Diagnostics;

namespace SwitchCast.Services.Capture;

/// <summary>
/// Manages active GraphicsCaptureSession and Direct3D11CaptureFramePool lifecycles.
/// Implements session generation tracking, backpressure frame draining, and zero-leak ref-counted bitmap delivery.
/// </summary>
public sealed class CaptureSessionManager : ICaptureSessionManager
{
    private readonly object _syncLock = new();
    private readonly Performance.IPerformanceMetricsService? _metricsService;
    private readonly IApplicationSettingsService? _settingsService;
    private readonly IPresentationOutputRenderer? _outputRenderer;
    private GraphicsCaptureItem? _item;
    private Direct3D11CaptureFramePool? _framePool;
    private GraphicsCaptureSession? _session;
    private IDirect3D11DeviceProvider? _deviceProvider;
    private SizeInt32 _lastSize;
    private bool _isCapturing;
    private bool _isDisposed;
    private int _isProcessingFrame;
    private long _sessionGeneration;
    private bool _isCursorCaptureEnabled = true;
    private long _lastPreviewReadbackTimestamp;
    private bool _isGpuPresentationSession;

    public CaptureSessionManager(
        Performance.IPerformanceMetricsService? metricsService = null,
        IApplicationSettingsService? settingsService = null,
        IPresentationOutputRenderer? outputRenderer = null)
    {
        _metricsService = metricsService;
        _settingsService = settingsService;
        _outputRenderer = outputRenderer;
    }

    public event EventHandler<FrameArrivedEventArgs>? FrameArrived;
    public event EventHandler? SourceClosed;
    public event EventHandler<Exception>? CaptureError;

    public bool IsCursorCaptureEnabled
    {
        get
        {
            lock (_syncLock)
            {
                return _isCursorCaptureEnabled;
            }
        }
        set => SetCursorCaptureEnabled(value);
    }

    public void SetCursorCaptureEnabled(bool enabled)
    {
        lock (_syncLock)
        {
            _isCursorCaptureEnabled = enabled;
            if (_session is not null && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            {
                try
                {
                    _session.IsCursorCaptureEnabled = enabled;
                }
                catch
                {
                    // Ignored on platforms without cursor toggle support
                }
            }
        }
    }

    public bool IsCapturing
    {
        get
        {
            lock (_syncLock)
            {
                return _isCapturing;
            }
        }
    }

    /// <summary>
    /// Current session generation counter.
    /// </summary>
    public long SessionGeneration => Volatile.Read(ref _sessionGeneration);

    public void StartCapture(GraphicsCaptureItem item, IDirect3D11DeviceProvider deviceProvider)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(deviceProvider);

        lock (_syncLock)
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(CaptureSessionManager));
            }

            if (_isCapturing)
            {
                StopCaptureInternal();
            }

            try
            {
                Interlocked.Increment(ref _sessionGeneration);
                _item = item;
                _deviceProvider = deviceProvider;
                _lastSize = item.Size;
                Interlocked.Exchange(ref _isProcessingFrame, 0);

                // Determine presentation pipeline mode at session start
                _isGpuPresentationSession = _settingsService?.CurrentSettings.EnableGpuPresentation == true &&
                    _settingsService?.CurrentSettings.RenderingMode != Models.Performance.RenderingMode.CompatibilityMode &&
                    (_outputRenderer is null || _outputRenderer.IsGpuPresentationActive);

                // Ensure Direct3D 11 device is active
                _deviceProvider.EnsureDevice();

                // Create frame pool with standard 32-bit BGRA format and 2 backbuffers
                _framePool = Direct3D11CaptureFramePool.CreateFreeThreaded(
                    _deviceProvider.Device,
                    DirectXPixelFormat.B8G8R8A8UIntNormalized,
                    2,
                    _lastSize);

                _framePool.FrameArrived += OnFrameArrived;
                _item.Closed += OnItemClosed;

                _session = _framePool.CreateCaptureSession(_item);

                if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
                {
                    try
                    {
                        _session.IsCursorCaptureEnabled = _isCursorCaptureEnabled;
                    }
                    catch
                    {
                        // Ignored on platforms without cursor toggle support
                    }
                }

                _session.StartCapture();
                _isCapturing = true;
            }
            catch (Exception ex)
            {
                StopCaptureInternal();
                CaptureError?.Invoke(this, ex);
                throw;
            }
        }
    }

    public void StopCapture()
    {
        lock (_syncLock)
        {
            StopCaptureInternal();
        }
    }

    private void StopCaptureInternal()
    {
        _isCapturing = false;
        Interlocked.Increment(ref _sessionGeneration);
        Interlocked.Exchange(ref _isProcessingFrame, 0);

        if (_item is not null)
        {
            _item.Closed -= OnItemClosed;
            _item = null;
        }

        if (_session is not null)
        {
            try
            {
                _session.Dispose();
            }
            catch
            {
                // Ignore transient disposal exceptions
            }
            _session = null;
        }

        if (_framePool is not null)
        {
            _framePool.FrameArrived -= OnFrameArrived;
            try
            {
                _framePool.Dispose();
            }
            catch
            {
                // Ignore transient disposal exceptions
            }
            _framePool = null;
        }
    }

    private void OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
    {
        _metricsService?.RecordFrameCaptured();
        long currentGen = Volatile.Read(ref _sessionGeneration);

        // Pacing & Backpressure: If previous frame conversion is still running, drain and drop this frame
        if (Interlocked.CompareExchange(ref _isProcessingFrame, 1, 0) != 0)
        {
            _metricsService?.RecordPreviewFrameDropped();
            try
            {
                using var skipped = sender.TryGetNextFrame();
            }
            catch
            {
                // Ignored
            }
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                Direct3D11CaptureFrame? frame = null;
                lock (_syncLock)
                {
                    if (!_isCapturing || _framePool is null || Volatile.Read(ref _sessionGeneration) != currentGen)
                    {
                        return;
                    }
                    frame = sender.TryGetNextFrame();
                }

                if (frame is null)
                {
                    return;
                }

                // Check if captured surface dimensions changed (window resize, display rotation)
                if (frame.ContentSize.Width != _lastSize.Width || frame.ContentSize.Height != _lastSize.Height)
                {
                    lock (_syncLock)
                    {
                        if (_isCapturing && _framePool is not null && _deviceProvider is not null && Volatile.Read(ref _sessionGeneration) == currentGen)
                        {
                            _lastSize = frame.ContentSize;
                            _framePool.Recreate(
                                _deviceProvider.Device,
                                DirectXPixelFormat.B8G8R8A8UIntNormalized,
                                2,
                                _lastSize);
                        }
                    }
                }

                bool isGpuPresentationEnabled = _isGpuPresentationSession &&
                    (_outputRenderer is null || _outputRenderer.IsGpuPresentationActive);

                if (isGpuPresentationEnabled)
                {
                    // DIRECT GPU PRESENTATION PATH:
                    // Keep frame alive so the audience swapchain presentation renderer can copy directly from the native D3D11 surface on the GPU.
                    using (frame)
                    {
                        if (Volatile.Read(ref _sessionGeneration) != currentGen)
                        {
                            return;
                        }

                        // Preview readback rate limiting:
                        // Only perform expensive GPU-to-CPU SoftwareBitmap copy if ~66ms (15 FPS) has elapsed since last readback.
                        RefCountedSoftwareBitmap? previewSharedBitmap = null;
                        long now = System.Diagnostics.Stopwatch.GetTimestamp();
                        double elapsedMs = (now - Volatile.Read(ref _lastPreviewReadbackTimestamp)) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

                        if (elapsedMs >= 66.0)
                        {
                            try
                            {
                                var surface = frame.Surface;
                                if (surface is not null && Volatile.Read(ref _sessionGeneration) == currentGen)
                                {
                                    var softwareBitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(surface, BitmapAlphaMode.Premultiplied);
                                    if (softwareBitmap is not null && Volatile.Read(ref _sessionGeneration) == currentGen)
                                    {
                                        SoftwareBitmap displayBitmap;
                                        if (softwareBitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8 ||
                                            softwareBitmap.BitmapAlphaMode != BitmapAlphaMode.Premultiplied)
                                        {
                                            displayBitmap = SoftwareBitmap.Convert(
                                                softwareBitmap,
                                                BitmapPixelFormat.Bgra8,
                                                BitmapAlphaMode.Premultiplied);
                                            softwareBitmap.Dispose();
                                        }
                                        else
                                        {
                                            displayBitmap = softwareBitmap;
                                        }

                                        previewSharedBitmap = new RefCountedSoftwareBitmap(displayBitmap, initialRefCount: 1);
                                        Volatile.Write(ref _lastPreviewReadbackTimestamp, now);
                                        _metricsService?.RecordPreviewReadback();
                                    }
                                }
                            }
                            catch
                            {
                                // Fail-safe: Preview readback failure must not block the audience GPU presentation
                            }
                        }

                        using (previewSharedBitmap)
                        {
                            if (Volatile.Read(ref _sessionGeneration) == currentGen)
                            {
                                FrameArrived?.Invoke(this, new FrameArrivedEventArgs(frame, previewSharedBitmap, currentGen));
                            }
                        }
                    }
                    return;
                }

                // SOFTWARE COMPATIBILITY PATH:
                // Keep Direct3D frame alive throughout surface copy to prevent premature WinRT COM destruction
                SoftwareBitmap? compatSoftwareBitmap = null;
                try
                {
                    var surface = frame.Surface;
                    if (surface is not null && Volatile.Read(ref _sessionGeneration) == currentGen)
                    {
                        // Copy directly with Premultiplied alpha in single native pass, avoiding redundant secondary SoftwareBitmap.Convert allocation
                        compatSoftwareBitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(surface, BitmapAlphaMode.Premultiplied);
                    }
                }
                finally
                {
                    frame.Dispose();
                    frame = null;
                }

                if (compatSoftwareBitmap is null || Volatile.Read(ref _sessionGeneration) != currentGen)
                {
                    compatSoftwareBitmap?.Dispose();
                    return;
                }

                // Defensive fallback: ensure BGRA8 / Premultiplied format for WinUI rendering pipeline
                SoftwareBitmap compatDisplayBitmap;
                if (compatSoftwareBitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8 ||
                    compatSoftwareBitmap.BitmapAlphaMode != BitmapAlphaMode.Premultiplied)
                {
                    compatDisplayBitmap = SoftwareBitmap.Convert(
                        compatSoftwareBitmap,
                        BitmapPixelFormat.Bgra8,
                        BitmapAlphaMode.Premultiplied);
                    compatSoftwareBitmap.Dispose();
                }
                else
                {
                    compatDisplayBitmap = compatSoftwareBitmap;
                }

                if (Volatile.Read(ref _sessionGeneration) != currentGen)
                {
                    compatDisplayBitmap.Dispose();
                    return;
                }

                // Wrap in RefCountedSoftwareBitmap: initial count is 1 for this scope.
                // Renderers that want to present call TryAddRef() to reserve the bitmap for UI dispatch.
                // When this using block finishes, Dispose() releases the initial ref.
                // If no renderer took a ref, displayBitmap is disposed immediately.
                using var sharedBitmap = new RefCountedSoftwareBitmap(compatDisplayBitmap, initialRefCount: 1);
                FrameArrived?.Invoke(this, new FrameArrivedEventArgs(sharedBitmap, currentGen));
            }
            catch (System.Runtime.InteropServices.COMException comEx) when (
                comEx.HResult == unchecked((int)0x887A0005) /* DXGI_ERROR_DEVICE_REMOVED */ ||
                comEx.HResult == unchecked((int)0x887A0007) /* DXGI_ERROR_DEVICE_RESET */ ||
                comEx.HResult == unchecked((int)0x887A0006) /* DXGI_ERROR_DEVICE_HUNG */)
            {
                var mode = _deviceProvider?.ActiveMode.ToString() ?? "Unknown";
                var backend = _deviceProvider?.ActiveBackendDescription ?? "Unknown";
                SwitchCastDiagnostics.LogWarning(
                    nameof(CaptureSessionManager),
                    $"Genuine DirectX device loss detected | HResult=0x{comEx.HResult:X8} | Operation=CaptureFrameProcessing | Mode={mode} | Backend={backend} | Generation={currentGen} | RecoveryAttempt=1");

                try
                {
                    _deviceProvider?.ResetDevice();
                    lock (_syncLock)
                    {
                        if (_isCapturing && _framePool is not null && _deviceProvider is not null)
                        {
                            _framePool.Recreate(
                                _deviceProvider.Device,
                                DirectXPixelFormat.B8G8R8A8UIntNormalized,
                                2,
                                _lastSize);
                        }
                    }
                    SwitchCastDiagnostics.LogInfo(
                        nameof(CaptureSessionManager),
                        $"DirectX device recovery succeeded | Mode={mode} | Backend={_deviceProvider?.ActiveBackendDescription}");
                }
                catch (Exception recoveryEx)
                {
                    SwitchCastDiagnostics.LogException(
                        nameof(CaptureSessionManager),
                        $"DeviceRecoveryFailed | HResult=0x{comEx.HResult:X8} | Mode={mode}",
                        recoveryEx);
                    CaptureError?.Invoke(this, comEx);
                }
            }
            catch (Exception ex) when (ex is ObjectDisposedException or OperationCanceledException or System.Runtime.InteropServices.COMException)
            {
                // Expected during session stop, window closure, or resolution switch
            }
            catch (Exception ex)
            {
                CaptureError?.Invoke(this, ex);
            }
            finally
            {
                Interlocked.Exchange(ref _isProcessingFrame, 0);
            }
        });
    }

    private void OnItemClosed(GraphicsCaptureItem sender, object args)
    {
        StopCapture();
        SourceClosed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            StopCaptureInternal();
        }
    }
}
