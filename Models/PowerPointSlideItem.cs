using CommunityToolkit.Mvvm.ComponentModel;

namespace SwitchCast.Models;

/// <summary>
/// Represents a single slide thumbnail item in the PowerPoint Slide Control filmstrip.
/// </summary>
public partial class PowerPointSlideItem : ObservableObject
{
    public PowerPointSlideItem(int slideNumber, string? imagePath)
    {
        SlideNumber = slideNumber;
        ImagePath = imagePath;
    }

    /// <summary>
    /// 1-based slide number in the presentation deck.
    /// </summary>
    public int SlideNumber { get; }

    /// <summary>
    /// Cached local image file path for this slide, or null if unavailable.
    /// </summary>
    public string? ImagePath { get; }

    /// <summary>
    /// Whether a cached slide image path is available.
    /// </summary>
    public bool HasImage => !string.IsNullOrWhiteSpace(ImagePath);

    /// <summary>
    /// Display label below the thumbnail.
    /// </summary>
    public string SlideLabel => $"Slide {SlideNumber}";

    [ObservableProperty]
    private bool _isPreviewSelected;

    [ObservableProperty]
    private bool _isLive;
}
