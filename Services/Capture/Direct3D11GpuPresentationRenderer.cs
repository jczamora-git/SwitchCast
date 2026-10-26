using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SwitchCast.Services.Capture.Interop;
using SwitchCast.Services.Diagnostics;
using Windows.Graphics.Capture;
using Windows.Graphics.Imaging;

namespace SwitchCast.Services.Capture;

/// <summary>
/// GPU-resident Direct3D 11 presentation renderer using WinUI 3 SwapChainPanel and DXGI composition swapchain.
/// Eliminates mandatory GPU-to-CPU bitmap conversions by keeping capture frames resident on the GPU.
/// </summary>
public sealed class Direct3D11GpuPresentationRenderer : IPresentationOutputRenderer
{
    private readonly object _lock = new();
    private readonly IDirect3D11DeviceProvider _deviceProvider;
    private readonly Performance.IPerformanceMetricsService? _metricsService;
    private readonly Diagnostics.ISessionDiagnosticsService? _sessionDiagnostics;
    private readonly DispatcherQueue _dispatcherQueue;

    private SwapChainPanel? _swapChainPanel;
    private IntPtr _swapChainPtr = IntPtr.Zero;
    private IntPtr _ownedTexturePtr = IntPtr.Zero;
    private int _ownedWidth;
    private int _ownedHeight;

    private long _currentGeneration;
    private int _isProcessingFrame;
    private bool _isFrozen;
    private bool _isDisposed;
    private bool _isInitialized;

    public Direct3D11GpuPresentationRenderer(
        IDirect3D11DeviceProvider deviceProvider,
        Performance.IPerformanceMetricsService? metricsService = null,
        DispatcherQueue? dispatcherQueue = null,
        Diagnostics.ISessionDiagnosticsService? sessionDiagnostics = null)
    {
        _deviceProvider = deviceProvider ?? throw new ArgumentNullException(nameof(deviceProvider));
        _metricsService = metricsService;
        _sessionDiagnostics = sessionDiagnostics;
        _dispatcherQueue = dispatcherQueue ?? DispatcherQueue.GetForCurrentThread() ??
                           throw new InvalidOperationException("Direct3D11GpuPresentationRenderer requires an active DispatcherQueue.");
    }

    public ImageSource? PresentationImageSource => null;

    public bool IsFrozen => _isFrozen;

    public bool IsGpuPresentationActive => IsInitialized;

    public bool IsInitialized
    {
        get
        {
            lock (_lock)
            {
                return _isInitialized && _swapChainPtr != IntPtr.Zero && !_isDisposed;
            }
        }
    }

    public string? LastFailureReason { get; private set; }

    public void RegisterSwapChainPanel(object? panel)
    {
        if (panel is SwapChainPanel scp)
        {
            AttachToPanel(scp);
        }
    }

    public void RefreshRendererMode()
    {
        // Panel attachment is evaluated by coordinator
    }

    public int ContentWidth => Volatile.Read(ref _ownedWidth);

    public int ContentHeight => Volatile.Read(ref _ownedHeight);

    public event EventHandler? FrameRenderCompleted;

    public event EventHandler<(int Width, int Height)>? ContentSizeChanged;

    /// <summary>
    /// Attaches and binds the DirectX composition swapchain to the target WinUI 3 SwapChainPanel.
    /// </summary>
    public bool AttachToPanel(SwapChainPanel panel)
    {
        ArgumentNullException.ThrowIfNull(panel);

        lock (_lock)
        {
            if (_isDisposed)
            {
                LastFailureReason = "Renderer is disposed.";
                return false;
            }

            try
            {
                DetachFromPanelInternal();
                _swapChainPanel = panel;

                _deviceProvider.EnsureDevice();
                var devicePtr = _deviceProvider.NativeDevicePointer;
                if (devicePtr == IntPtr.Zero)
                {
                    LastFailureReason = "DevicePointer is zero during AttachToPanel.";
                    SwitchCastDiagnostics.LogWarning(nameof(Direct3D11GpuPresentationRenderer), LastFailureReason);
                    return false;
                }

                // Create DXGI Factory 2 for composition swapchain
                var factoryGuid = NativeDirect3D11.IID_IDXGIFactory2;
                int hr = NativeDirect3D11.CreateDXGIFactory2(0, ref factoryGuid, out var factoryPtr);
                if (hr != 0 || factoryPtr == IntPtr.Zero)
                {
                    LastFailureReason = $"CreateDXGIFactory2 failed with HRESULT=0x{hr:X8}";
                    SwitchCastDiagnostics.LogWarning(
                        nameof(Direct3D11GpuPresentationRenderer),
                        LastFailureReason);
                    return false;
                }

                try
                {
                    var desc = new NativeDirect3D11.DXGI_SWAP_CHAIN_DESC1
                    {
                        Width = 1920,
                        Height = 1080,
                        Format = NativeDirect3D11.DXGI_FORMAT_B8G8R8A8_UNORM,
                        Stereo = false,
                        SampleDesc = new NativeDirect3D11.DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                        BufferUsage = NativeDirect3D11.DXGI_USAGE_RENDER_TARGET_OUTPUT,
                        BufferCount = 2,
                        Scaling = NativeDirect3D11.DXGI_SCALING_STRETCH,
                        SwapEffect = NativeDirect3D11.DXGI_SWAP_EFFECT_FLIP_DISCARD,
                        AlphaMode = NativeDirect3D11.DXGI_ALPHA_MODE_IGNORE,
                        Flags = 0
                    };

                    hr = NativeDirect3D11.CreateSwapChainForComposition(factoryPtr, devicePtr, ref desc, out _swapChainPtr);
                    if (hr != 0 || _swapChainPtr == IntPtr.Zero)
                    {
                        LastFailureReason = $"CreateSwapChainForComposition failed with HRESULT=0x{hr:X8}";
                        SwitchCastDiagnostics.LogWarning(
                            nameof(Direct3D11GpuPresentationRenderer),
                            LastFailureReason);
                        return false;
                    }

                    hr = NativeDirect3D11.SetSwapChainOnPanel(panel, _swapChainPtr);
                    if (hr != 0)
                    {
                        LastFailureReason = $"SetSwapChainOnPanel failed with HRESULT=0x{hr:X8}";
                        SwitchCastDiagnostics.LogWarning(
                            nameof(Direct3D11GpuPresentationRenderer),
                            LastFailureReason);
                        ReleaseSwapChainUnsafe();
                        return false;
                    }

                    _isInitialized = true;
                    LastFailureReason = null;
                    _metricsService?.SetGpuPresentationActive(true);
                    _sessionDiagnostics?.RecordBreadcrumb("Renderer", $"Swapchain created [0x{_swapChainPtr:X}]");
                    SwitchCastDiagnostics.LogInfo(
                        nameof(Direct3D11GpuPresentationRenderer),
                        "GPU-resident SwapChainPanel composition pipeline initialized successfully.");
                    return true;
                }
                finally
                {
                    Marshal.Release(factoryPtr);
                }
            }
            catch (Exception ex)
            {
                LastFailureReason = $"AttachToPanel failed with exception: {ex.Message}";
                SwitchCastDiagnostics.LogException(
                    nameof(Direct3D11GpuPresentationRenderer),
                    "AttachToPanel failed with exception.",
                    ex);
                DetachFromPanelInternal();
                return false;
            }
        }
    }

    /// <summary>
    /// Detaches the SwapChainPanel from native composition.
    /// </summary>
    public void DetachFromPanel()
    {
        lock (_lock)
        {
            DetachFromPanelInternal();
        }
    }

    private void DetachFromPanelInternal()
    {
        _sessionDiagnostics?.RecordBreadcrumb("Renderer", "Renderer teardown started");
        _isInitialized = false;
        _metricsService?.SetGpuPresentationActive(false);

        // 1. Clear device context state & flush in-flight GPU commands
        try
        {
            var contextPtr = _deviceProvider.NativeContextPointer;
            if (contextPtr != IntPtr.Zero)
            {
                NativeDirect3D11.ClearState(contextPtr);
                NativeDirect3D11.Flush(contextPtr);
            }
        }
        catch (Exception ex)
        {
            SwitchCastDiagnostics.LogWarning(nameof(Direct3D11GpuPresentationRenderer), $"Error flushing context: {ex.Message}");
        }

        // 2. Detach swapchain from panel BEFORE releasing COM object
        if (_swapChainPanel is not null)
        {
            var panel = _swapChainPanel;
            _swapChainPanel = null;
            try
            {
                if (_dispatcherQueue.HasThreadAccess)
                {
                    NativeDirect3D11.SetSwapChainOnPanel(panel, IntPtr.Zero);
                }
                else
                {
                    using var evt = new System.Threading.ManualResetEventSlim(false);
                    bool enqueued = _dispatcherQueue.TryEnqueue(() =>
                    {
                        try
                        {
                            NativeDirect3D11.SetSwapChainOnPanel(panel, IntPtr.Zero);
                        }
                        catch
                        {
                            // Safely ignored during teardown
                        }
                        finally
                        {
                            evt.Set();
                        }
                    });

                    if (enqueued)
                    {
                        evt.Wait(TimeSpan.FromSeconds(2));
                    }
                }
            }
            catch
            {
                // Safely ignored during teardown
            }
        }

        // 3. Release swapchain and textures only after panel has detached
        ReleaseSwapChainUnsafe();
        ReleaseOwnedTextureUnsafe();

        // 4. Final context clear & flush
        try
        {
            var contextPtr = _deviceProvider.NativeContextPointer;
            if (contextPtr != IntPtr.Zero)
            {
                NativeDirect3D11.ClearState(contextPtr);
                NativeDirect3D11.Flush(contextPtr);
            }
        }
        catch
        {
        }

        _sessionDiagnostics?.RecordBreadcrumb("Renderer", "Renderer teardown completed");
    }

    /// <summary>
    /// Renders an acquired Direct3D 11 capture frame directly on the GPU without CPU bitmap conversion.
    /// </summary>
    public Task RenderFrameAsync(Direct3D11CaptureFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (_isDisposed || _isFrozen || !_isInitialized || _swapChainPtr == IntPtr.Zero)
        {
            return Task.CompletedTask;
        }

        // Bounded latest-frame-wins pacing gate: drop frame if previous present is in-flight
        if (Interlocked.CompareExchange(ref _isProcessingFrame, 1, 0) != 0)
        {
            _metricsService?.RecordOutputFrameDropped();
            return Task.CompletedTask;
        }

        try
        {
            var surface = frame.Surface;
            if (surface is null)
            {
                return Task.CompletedTask;
            }

            int contentWidth = frame.ContentSize.Width;
            int contentHeight = frame.ContentSize.Height;
            if (contentWidth <= 0 || contentHeight <= 0)
            {
                return Task.CompletedTask;
            }

            // Acquire native ID3D11Texture2D from WinRT IDirect3DSurface
            IntPtr srcTexturePtr;
            try
            {
                srcTexturePtr = NativeDirect3D11.GetNativeTextureFromSurface(surface);
            }
            catch (Exception ex)
            {
                SwitchCastDiagnostics.LogWarning(
                    nameof(Direct3D11GpuPresentationRenderer),
                    $"GetNativeTextureFromSurface failed: {ex.Message}");
                _metricsService?.RecordGpuRenderFailure();
                return Task.CompletedTask;
            }

            if (srcTexturePtr == IntPtr.Zero)
            {
                return Task.CompletedTask;
            }

            bool sizeChanged = false;

            lock (_lock)
            {
                if (_isDisposed || _isFrozen || _swapChainPtr == IntPtr.Zero)
                {
                    Marshal.Release(srcTexturePtr);
                    return Task.CompletedTask;
                }

                try
                {
                    var contextPtr = _deviceProvider.NativeContextPointer;
                    var devicePtr = _deviceProvider.NativeDevicePointer;
                    if (contextPtr == IntPtr.Zero || devicePtr == IntPtr.Zero)
                    {
                        return Task.CompletedTask;
                    }

                    // 1. Ensure application-owned GPU texture matches captured frame dimensions
                    if (_ownedTexturePtr == IntPtr.Zero || _ownedWidth != contentWidth || _ownedHeight != contentHeight)
                    {
                        ReleaseOwnedTextureUnsafe();

                        var texDesc = new NativeDirect3D11.D3D11_TEXTURE2D_DESC
                        {
                            Width = (uint)contentWidth,
                            Height = (uint)contentHeight,
                            MipLevels = 1,
                            ArraySize = 1,
                            Format = NativeDirect3D11.DXGI_FORMAT_B8G8R8A8_UNORM,
                            SampleDesc = new NativeDirect3D11.DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                            Usage = NativeDirect3D11.D3D11_USAGE_DEFAULT,
                            BindFlags = NativeDirect3D11.D3D11_BIND_RENDER_TARGET | NativeDirect3D11.D3D11_BIND_SHADER_RESOURCE,
                            CPUAccessFlags = 0,
                            MiscFlags = 0
                        };

                        int createHr = NativeDirect3D11.CreateTexture2D(devicePtr, ref texDesc, out _ownedTexturePtr);
                        if (createHr != 0 || _ownedTexturePtr == IntPtr.Zero)
                        {
                            SwitchCastDiagnostics.LogWarning(
                                nameof(Direct3D11GpuPresentationRenderer),
                                $"CreateTexture2D failed with HRESULT=0x{createHr:X8}");
                            _metricsService?.RecordGpuRenderFailure();
                            return Task.CompletedTask;
                        }

                        _ownedWidth = contentWidth;
                        _ownedHeight = contentHeight;
                        sizeChanged = true;

                        // Resize swap chain backbuffers to match new content dimensions
                        int resizeHr = NativeDirect3D11.ResizeBuffers(
                            _swapChainPtr,
                            2,
                            (uint)contentWidth,
                            (uint)contentHeight,
                            NativeDirect3D11.DXGI_FORMAT_B8G8R8A8_UNORM,
                            0);

                        if (resizeHr != 0)
                        {
                            SwitchCastDiagnostics.LogWarning(
                                nameof(Direct3D11GpuPresentationRenderer),
                                $"ResizeBuffers failed with HRESULT=0x{resizeHr:X8}");
                        }
                    }

                    // 2. Safe GPU-to-GPU copy from capture texture to application-owned GPU texture
                    NativeDirect3D11.CopyResource(contextPtr, _ownedTexturePtr, srcTexturePtr);
                    _metricsService?.RecordGpuFrameCopied();

                    // 3. Acquire swap chain backbuffer
                    var backBufferGuid = NativeDirect3D11.IID_ID3D11Texture2D;
                    int getBufferHr = NativeDirect3D11.GetSwapchainBuffer(_swapChainPtr, 0, ref backBufferGuid, out var backBufferPtr);
                    if (getBufferHr != 0 || backBufferPtr == IntPtr.Zero)
                    {
                        SwitchCastDiagnostics.LogWarning(
                            nameof(Direct3D11GpuPresentationRenderer),
                            $"GetSwapchainBuffer failed with HRESULT=0x{getBufferHr:X8}");
                        _metricsService?.RecordGpuRenderFailure();
                        return Task.CompletedTask;
                    }

                    try
                    {
                        // 4. Render GPU texture to composition swap chain backbuffer
                        NativeDirect3D11.CopyResource(contextPtr, backBufferPtr, _ownedTexturePtr);

                        // 5. Present directly inside the existing Presentation Output window
                        _metricsService?.RecordGpuFrameSubmitted();
                        int presentHr = NativeDirect3D11.Present(_swapChainPtr, 1, 0);

                        if (presentHr == 0)
                        {
                            _metricsService?.RecordGpuPresentCompleted();
                            _metricsService?.RecordOutputFramePresented();
                        }
                        else if (presentHr == NativeDirect3D11.DXGI_ERROR_DEVICE_REMOVED ||
                                 presentHr == NativeDirect3D11.DXGI_ERROR_DEVICE_RESET ||
                                 presentHr == NativeDirect3D11.DXGI_ERROR_DEVICE_HUNG)
                        {
                            SwitchCastDiagnostics.LogWarning(
                                nameof(Direct3D11GpuPresentationRenderer),
                                $"DirectX device lost during Present | HResult=0x{presentHr:X8}");
                            _metricsService?.RecordDeviceReset();
                            _deviceProvider.ResetDevice();
                        }
                        else
                        {
                            _metricsService?.RecordGpuRenderFailure();
                        }
                    }
                    finally
                    {
                        Marshal.Release(backBufferPtr);
                    }
                }
                finally
                {
                    Marshal.Release(srcTexturePtr);
                }
            }

            if (sizeChanged)
            {
                ContentSizeChanged?.Invoke(this, (contentWidth, contentHeight));
            }
        }
        catch (Exception ex)
        {
            SwitchCastDiagnostics.LogException(
                nameof(Direct3D11GpuPresentationRenderer),
                "Unexpected error during RenderFrameAsync",
                ex);
            _metricsService?.RecordGpuRenderFailure();
        }
        finally
        {
            Interlocked.Exchange(ref _isProcessingFrame, 0);
            FrameRenderCompleted?.Invoke(this, EventArgs.Empty);
        }

        return Task.CompletedTask;
    }

    public Task RenderBitmapAsync(SoftwareBitmap bitmap)
    {
        // GPU renderer consumes Direct3D11CaptureFrame.
        // Software bitmaps are routed through the fallback bitmap renderer.
        bitmap.Dispose();
        FrameRenderCompleted?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public Task RenderSharedBitmapAsync(RefCountedSoftwareBitmap sharedBitmap, long generation = 0)
    {
        // Managed by fallback bitmap renderer
        return Task.CompletedTask;
    }

    public void Freeze()
    {
        _isFrozen = true;
    }

    public void Resume()
    {
        _isFrozen = false;
    }

    public void Clear()
    {
        _isFrozen = false;
        Interlocked.Increment(ref _currentGeneration);
        Interlocked.Exchange(ref _isProcessingFrame, 0);
    }

    private void ReleaseSwapChainUnsafe()
    {
        if (_swapChainPtr != IntPtr.Zero)
        {
            Marshal.Release(_swapChainPtr);
            _swapChainPtr = IntPtr.Zero;
            _sessionDiagnostics?.RecordBreadcrumb("Renderer", "Swapchain disposed");
        }
    }

    private void ReleaseOwnedTextureUnsafe()
    {
        if (_ownedTexturePtr != IntPtr.Zero)
        {
            Marshal.Release(_ownedTexturePtr);
            _ownedTexturePtr = IntPtr.Zero;
        }
        _ownedWidth = 0;
        _ownedHeight = 0;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _isFrozen = false;
            DetachFromPanelInternal();
        }
    }
}
