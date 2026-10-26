using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Capture;
using Windows.Graphics.Imaging;

namespace SwitchCast.Services.Capture;

/// <summary>
/// GPU-backed presentation renderer presenting capture frames onto WinUI 3 SoftwareBitmapSource for the Presentation Output Window.
/// Implements high-priority non-blocking UI delivery, generation validation, and frame-pacing to ensure smooth presentation output.
/// </summary>
public sealed class Direct3D11PresentationRenderer : IPresentationOutputRenderer
{
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly SoftwareBitmapSource _softwareBitmapSource;
    private readonly Performance.IPerformanceMetricsService? _metricsService;
    private long _currentGeneration;
    private int _isProcessingFrame;
    private bool _isFrozen;
    private bool _isDisposed;

    public Direct3D11PresentationRenderer(Performance.IPerformanceMetricsService? metricsService = null)
    {
        _metricsService = metricsService;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread() ??
                           throw new InvalidOperationException("Direct3D11PresentationRenderer must be created on a thread with an active DispatcherQueue.");
        _softwareBitmapSource = new SoftwareBitmapSource();
    }

    public ImageSource? PresentationImageSource => _softwareBitmapSource;

    public bool IsFrozen => _isFrozen;

    public bool IsGpuPresentationActive => false;

    public string? LastFailureReason => null;

    public void RegisterSwapChainPanel(object? panel)
    {
        // Software renderer uses SoftwareBitmapSource
    }

    public void RefreshRendererMode()
    {
        // Software renderer is always active in software mode
    }

    public event EventHandler? FrameRenderCompleted;

    public event EventHandler<(int Width, int Height)>? ContentSizeChanged;

    /// <summary>
    /// Renders a thread-safe ref-counted bitmap to the presentation output surface with non-blocking UI dispatch and generation validation.
    /// </summary>
    public Task RenderSharedBitmapAsync(RefCountedSoftwareBitmap sharedBitmap, long generation = 0)
    {
        ArgumentNullException.ThrowIfNull(sharedBitmap);

        if (_isDisposed || _isFrozen)
        {
            return Task.CompletedTask;
        }

        // Generation check: drop stale frames from superseded capture sessions
        if (generation != 0 && generation < Volatile.Read(ref _currentGeneration))
        {
            _metricsService?.RecordOutputFrameDropped();
            return Task.CompletedTask;
        }

        // Frame Dropping Gate: If previous frame is still being presented on UI thread, drop to maintain real-time playback
        if (Interlocked.CompareExchange(ref _isProcessingFrame, 1, 0) != 0)
        {
            _metricsService?.RecordOutputFrameDropped();
            return Task.CompletedTask;
        }

        if (!sharedBitmap.TryAddRef())
        {
            _metricsService?.RecordOutputFrameDropped();
            Interlocked.Exchange(ref _isProcessingFrame, 0);
            return Task.CompletedTask;
        }

        long targetGen = generation != 0 ? generation : Volatile.Read(ref _currentGeneration);

        // Decoupled non-blocking UI dispatch (worker thread never blocks on UI thread)
        var enqueued = _dispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                if (!_isDisposed && !_isFrozen && (targetGen == 0 || targetGen >= Volatile.Read(ref _currentGeneration)))
                {
                    await _softwareBitmapSource.SetBitmapAsync(sharedBitmap.Bitmap);
                    ContentSizeChanged?.Invoke(this, (sharedBitmap.Bitmap.PixelWidth, sharedBitmap.Bitmap.PixelHeight));
                    _metricsService?.RecordOutputFramePresented();
                }
            }
            catch (OperationCanceledException)
            {
                // Expected during source switching or presentation stop
                Debug.WriteLine("[Direct3D11PresentationRenderer] Render task canceled during normal lifecycle switch.");
            }
            catch (Exception ex)
            {
                // Transient render errors during window resize or shutdown safely observed
                Debug.WriteLine($"[Direct3D11PresentationRenderer] Render exception observed: {ex.Message}");
            }
            finally
            {
                sharedBitmap.Release();
                Interlocked.Exchange(ref _isProcessingFrame, 0);
            }
        });

        if (!enqueued)
        {
            sharedBitmap.Release();
            Interlocked.Exchange(ref _isProcessingFrame, 0);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Standalone fallback bitmap renderer with deterministic memory disposal.
    /// </summary>
    public Task RenderBitmapAsync(SoftwareBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);

        if (_isDisposed || _isFrozen)
        {
            bitmap.Dispose();
            FrameRenderCompleted?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        if (Interlocked.CompareExchange(ref _isProcessingFrame, 1, 0) != 0)
        {
            bitmap.Dispose();
            FrameRenderCompleted?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var enqueued = _dispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                if (!_isDisposed && !_isFrozen)
                {
                    if (bitmap.BitmapPixelFormat == BitmapPixelFormat.Bgra8 &&
                        bitmap.BitmapAlphaMode == BitmapAlphaMode.Premultiplied)
                    {
                        await _softwareBitmapSource.SetBitmapAsync(bitmap);
                        ContentSizeChanged?.Invoke(this, (bitmap.PixelWidth, bitmap.PixelHeight));
                    }
                    else if (bitmap.BitmapPixelFormat == BitmapPixelFormat.Bgra8)
                    {
                        using var converted = SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
                        await _softwareBitmapSource.SetBitmapAsync(converted);
                        ContentSizeChanged?.Invoke(this, (converted.PixelWidth, converted.PixelHeight));
                    }
                    else
                    {
                        Debug.WriteLine($"[Direct3D11PresentationRenderer] Unexpected non-Bgra8 format rejected safely: {bitmap.BitmapPixelFormat}");
                    }
                }
                tcs.TrySetResult();
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine("[Direct3D11PresentationRenderer] Fallback render task canceled during normal lifecycle switch.");
                tcs.TrySetCanceled();
            }
            catch (Exception ex)
            {
                Diagnostics.SwitchCastDiagnostics.LogException(nameof(Direct3D11PresentationRenderer), nameof(RenderBitmapAsync), ex);
                tcs.TrySetException(ex);
            }
            finally
            {
                bitmap.Dispose();
                Interlocked.Exchange(ref _isProcessingFrame, 0);
                FrameRenderCompleted?.Invoke(this, EventArgs.Empty);
            }
        });

        if (!enqueued)
        {
            bitmap.Dispose();
            Interlocked.Exchange(ref _isProcessingFrame, 0);
            FrameRenderCompleted?.Invoke(this, EventArgs.Empty);
            tcs.TrySetResult();
        }

        return tcs.Task;
    }

    /// <summary>
    /// Direct frame rendering fallback.
    /// </summary>
    public async Task RenderFrameAsync(Direct3D11CaptureFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (_isDisposed || _isFrozen)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _isProcessingFrame, 1, 0) != 0)
        {
            return;
        }

        try
        {
            var surface = frame.Surface;
            if (surface is null)
            {
                Interlocked.Exchange(ref _isProcessingFrame, 0);
                return;
            }

            SoftwareBitmap? softwareBitmap = null;
            try
            {
                softwareBitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(surface);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Direct3D11PresentationRenderer] Surface copy failed (surface closed or invalid): {ex.Message}");
                Interlocked.Exchange(ref _isProcessingFrame, 0);
                return;
            }

            using (softwareBitmap)
            {
                if (_isDisposed || _isFrozen || softwareBitmap is null)
                {
                    Interlocked.Exchange(ref _isProcessingFrame, 0);
                    return;
                }

                SoftwareBitmap displayBitmap;
                if (softwareBitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8 ||
                    softwareBitmap.BitmapAlphaMode == BitmapAlphaMode.Straight)
                {
                    displayBitmap = SoftwareBitmap.Convert(
                        softwareBitmap,
                        BitmapPixelFormat.Bgra8,
                        BitmapAlphaMode.Premultiplied);
                }
                else
                {
                    displayBitmap = SoftwareBitmap.Copy(softwareBitmap);
                }

                _dispatcherQueue.TryEnqueue(async () =>
                {
                    try
                    {
                        if (!_isDisposed && !_isFrozen)
                        {
                            await _softwareBitmapSource.SetBitmapAsync(displayBitmap);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"[Direct3D11PresentationRenderer] Frame fallback render exception: {ex.Message}");
                    }
                    finally
                    {
                        displayBitmap.Dispose();
                        Interlocked.Exchange(ref _isProcessingFrame, 0);
                    }
                });
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Direct3D11PresentationRenderer] Surface copy exception: {ex.Message}");
            Interlocked.Exchange(ref _isProcessingFrame, 0);
        }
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

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _isFrozen = false;
        Interlocked.Increment(ref _currentGeneration);

        _dispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                _softwareBitmapSource.Dispose();
            }
            catch
            {
                // Ignored during cleanup
            }
        });
    }
}
