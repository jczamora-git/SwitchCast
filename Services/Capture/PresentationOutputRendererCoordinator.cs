using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SwitchCast.Models.Performance;
using SwitchCast.Services.Diagnostics;
using Windows.Graphics.Capture;
using Windows.Graphics.Imaging;

namespace SwitchCast.Services.Capture;

/// <summary>
/// Authoritative composite output renderer managing seamless switching between
/// GPU Direct3D 11 SwapChainPanel presentation and proven SoftwareBitmap fallback.
/// Ensures single-source presentation coordination, zero conflicting frame output,
/// and graceful fallback reporting.
/// </summary>
public sealed class PresentationOutputRendererCoordinator : IPresentationOutputRenderer
{
    private readonly object _lock = new();
    private readonly IDirect3D11DeviceProvider _deviceProvider;
    private readonly IApplicationSettingsService _settingsService;
    private readonly Performance.IPerformanceMetricsService? _metricsService;
    private readonly Direct3D11PresentationRenderer _softwareRenderer;
    private readonly Direct3D11GpuPresentationRenderer _gpuRenderer;

    private SwapChainPanel? _registeredPanel;
    private bool _isGpuActive;
    private bool _isDisposed;

    public PresentationOutputRendererCoordinator(
        IDirect3D11DeviceProvider deviceProvider,
        IApplicationSettingsService settingsService,
        Performance.IPerformanceMetricsService? metricsService = null,
        DispatcherQueue? dispatcherQueue = null)
    {
        _deviceProvider = deviceProvider ?? throw new ArgumentNullException(nameof(deviceProvider));
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _metricsService = metricsService;

        _softwareRenderer = new Direct3D11PresentationRenderer(metricsService);
        _gpuRenderer = new Direct3D11GpuPresentationRenderer(deviceProvider, metricsService, dispatcherQueue);

        _gpuRenderer.FrameRenderCompleted += (s, e) =>
        {
            if (IsGpuPresentationActive)
            {
                FrameRenderCompleted?.Invoke(this, e);
            }
        };

        _softwareRenderer.FrameRenderCompleted += (s, e) =>
        {
            if (!IsGpuPresentationActive)
            {
                FrameRenderCompleted?.Invoke(this, e);
            }
        };

        _gpuRenderer.ContentSizeChanged += (s, e) => ContentSizeChanged?.Invoke(this, e);
    }

    public ImageSource? PresentationImageSource => _softwareRenderer.PresentationImageSource;

    public bool IsFrozen => _isGpuActive ? _gpuRenderer.IsFrozen : _softwareRenderer.IsFrozen;

    public bool IsGpuPresentationActive
    {
        get
        {
            lock (_lock)
            {
                return _isGpuActive && _gpuRenderer.IsInitialized && !_isDisposed;
            }
        }
    }

    public Direct3D11PresentationRenderer SoftwareRenderer => _softwareRenderer;

    public Direct3D11GpuPresentationRenderer GpuRenderer => _gpuRenderer;

    public event EventHandler? FrameRenderCompleted;

    public event EventHandler<(int Width, int Height)>? ContentSizeChanged;

    public void RegisterSwapChainPanel(object? panel)
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            if (panel is SwapChainPanel scp)
            {
                _registeredPanel = scp;
                EvaluateRendererModeUnsafe();
            }
            else
            {
                _registeredPanel = null;
                _gpuRenderer.DetachFromPanel();
                _isGpuActive = false;
                _metricsService?.SetGpuPresentationActive(false);
            }
        }
    }

    private void EvaluateRendererModeUnsafe()
    {
        if (_registeredPanel is null)
        {
            _isGpuActive = false;
            _metricsService?.SetGpuPresentationActive(false);
            return;
        }

        bool experimentalEnabled = _settingsService.CurrentSettings.EnableGpuPresentation;
        bool hardwareSupported = _deviceProvider.ActiveMode != RenderingMode.CompatibilityMode;

        if (experimentalEnabled && hardwareSupported)
        {
            bool attached = _gpuRenderer.AttachToPanel(_registeredPanel);
            if (attached)
            {
                _isGpuActive = true;
                _metricsService?.SetGpuPresentationActive(true);
                SwitchCastDiagnostics.LogInfo(
                    nameof(PresentationOutputRendererCoordinator),
                    "Direct3D 11 GPU presentation path successfully activated.");
                return;
            }

            // Fallback if attachment failed
            _isGpuActive = false;
            _metricsService?.SetGpuPresentationActive(false);
            _metricsService?.RecordSoftwareFallbackActivated();
            SwitchCastDiagnostics.LogWarning(
                nameof(PresentationOutputRendererCoordinator),
                "GPU presentation initialization failed. Cleanly fell back to SoftwareBitmap compatibility renderer.");
        }
        else
        {
            _gpuRenderer.DetachFromPanel();
            _isGpuActive = false;
            _metricsService?.SetGpuPresentationActive(false);

            if (experimentalEnabled && !hardwareSupported)
            {
                _metricsService?.RecordSoftwareFallbackActivated();
                SwitchCastDiagnostics.LogInfo(
                    nameof(PresentationOutputRendererCoordinator),
                    "Compatibility Mode active: Direct3D 11 hardware presentation bypassed in favor of SoftwareBitmap compatibility renderer.");
            }
        }
    }

    public Task RenderFrameAsync(Direct3D11CaptureFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (IsGpuPresentationActive)
        {
            return _gpuRenderer.RenderFrameAsync(frame);
        }

        return _softwareRenderer.RenderFrameAsync(frame);
    }

    public Task RenderSharedBitmapAsync(RefCountedSoftwareBitmap sharedBitmap, long generation = 0)
    {
        ArgumentNullException.ThrowIfNull(sharedBitmap);

        if (IsGpuPresentationActive)
        {
            return Task.CompletedTask;
        }

        return _softwareRenderer.RenderSharedBitmapAsync(sharedBitmap, generation);
    }

    public Task RenderBitmapAsync(SoftwareBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);

        return _softwareRenderer.RenderBitmapAsync(bitmap);
    }

    public void Freeze()
    {
        _gpuRenderer.Freeze();
        _softwareRenderer.Freeze();
    }

    public void Resume()
    {
        _gpuRenderer.Resume();
        _softwareRenderer.Resume();
    }

    public void Clear()
    {
        _gpuRenderer.Clear();
        _softwareRenderer.Clear();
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
            _isGpuActive = false;
            _metricsService?.SetGpuPresentationActive(false);

            _gpuRenderer.Dispose();
            _softwareRenderer.Dispose();
            _registeredPanel = null;
        }
    }
}
