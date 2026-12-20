using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using SwitchCast.Models;

namespace SwitchCast.ViewModels;

/// <summary>
/// ViewModel representing a queued source card in the vMix-inspired Source Rack.
/// </summary>
public partial class SourceRackItem : ObservableObject
{
    public SourceRackItem(CaptureSource source, int inputNumber)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _inputNumber = inputNumber;
        _isAvailable = source.IsAvailable;
    }

    [ObservableProperty]
    private CaptureSource _source;

    [ObservableProperty]
    private int _inputNumber;

    [ObservableProperty]
    private string? _customLabel;

    [ObservableProperty]
    private bool _isRackSelected;

    [ObservableProperty]
    private bool _isLive;

    [ObservableProperty]
    private bool _isAvailable = true;

    [ObservableProperty]
    private ImageSource? _thumbnailSource;

    [ObservableProperty]
    private bool _hasThumbnail;

    [ObservableProperty]
    private double _cardWidth = 220;

    [ObservableProperty]
    private double _thumbnailHeight = 114;

    public string Id => Source.Id;

    public string Title => !string.IsNullOrWhiteSpace(CustomLabel) ? CustomLabel : Source.Title;

    public SourceType Type => Source.Type;

    public string TypeGlyph => Source.TypeGlyph;

    public string TypeLabel => Source.CategoryLabel;

    public string InputBadgeText => InputNumber.ToString();

    public bool HasNoThumbnail => !HasThumbnail;

    public bool CanActivate => IsAvailable && !IsLive;

    public bool CanRefreshThumbnail =>
        IsAvailable && Source is WindowSource or ImageMediaSource or VideoMediaSource or PowerPointSource;

    public string Subtitle => Source switch
    {
        WindowSource w => string.IsNullOrWhiteSpace(w.ProcessName)
            ? $"HWND 0x{w.WindowHandle:X}"
            : $"{w.ProcessName} (PID {w.ProcessId})",
        MonitorSource m => $"{m.Width} × {m.Height} • {(m.IsPrimary ? "Primary" : "Secondary")}",
        ImageMediaSource img => (img.Width.HasValue && img.Height.HasValue)
            ? $"{img.Width} × {img.Height} • {img.FormattedFileSize}"
            : img.FormattedFileSize,
        VideoMediaSource vid => (vid.Width.HasValue && vid.Height.HasValue)
            ? $"{vid.FormattedDuration} • {vid.Width} × {vid.Height}"
            : $"{vid.FormattedDuration} • {vid.FormattedFileSize}",
        PowerPointSource ppt => ppt.SlideCount > 0
            ? $"{ppt.SlideCount} slides • {(ppt.IsLiveSlideshow ? "Live" : "Static")}"
            : "PowerPoint (.pptx)",
        CameraSource cam => (cam.Width > 0 && cam.Height > 0)
            ? $"{cam.Width} × {cam.Height}"
            : (cam.IsInternal ? "Built-in Camera" : "USB Camera"),
        _ => string.Empty
    };

    public string StatusText
    {
        get
        {
            if (!IsAvailable)
            {
                return "Unavailable";
            }

            if (IsLive)
            {
                return "LIVE ON AIR";
            }

            return IsRackSelected ? "Selected" : "Queued";
        }
    }

    public void UpdateSource(CaptureSource updatedSource, int inputNumber)
    {
        Source = updatedSource;
        InputNumber = inputNumber;
        IsAvailable = updatedSource.IsAvailable;
        NotifyMetadataChanged();
    }

    public void NotifyMetadataChanged()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(TypeLabel));
        OnPropertyChanged(nameof(TypeGlyph));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanActivate));
        OnPropertyChanged(nameof(CanRefreshThumbnail));
    }

    partial void OnInputNumberChanged(int value) => OnPropertyChanged(nameof(InputBadgeText));

    partial void OnCustomLabelChanged(string? value) => OnPropertyChanged(nameof(Title));

    partial void OnIsRackSelectedChanged(bool value) => OnPropertyChanged(nameof(StatusText));

    partial void OnIsLiveChanged(bool value)
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanActivate));
    }

    partial void OnIsAvailableChanged(bool value)
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanActivate));
        OnPropertyChanged(nameof(CanRefreshThumbnail));
    }

    partial void OnHasThumbnailChanged(bool value) => OnPropertyChanged(nameof(HasNoThumbnail));
}
