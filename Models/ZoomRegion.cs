namespace SwitchCast.Models;

/// <summary>
/// Operational state of the Presenter Dock Region Zoom tool.
/// </summary>
public enum RegionZoomState
{
    Inactive,
    Selecting,
    Editing,
    Locked,
    Zoomed
}

/// <summary>
/// Normalized [0..1] rectangular region of the active presentation source to magnify in the Presentation Output.
/// </summary>
public sealed record ZoomRegion
{
    public const double MinimumNormalizedExtent = 0.05;
    public const double MaximumNormalizedExtent = 0.98;

    public ZoomRegion(double x, double y, double width, double height)
    {
        X = Math.Clamp(x, 0.0, 1.0);
        Y = Math.Clamp(y, 0.0, 1.0);
        Width = Math.Clamp(width, 0.0, 1.0 - X);
        Height = Math.Clamp(height, 0.0, 1.0 - Y);
    }

    /// <summary>
    /// Normalized left coordinate [0..1].
    /// </summary>
    public double X { get; }

    /// <summary>
    /// Normalized top coordinate [0..1].
    /// </summary>
    public double Y { get; }

    /// <summary>
    /// Normalized width [0..1].
    /// </summary>
    public double Width { get; }

    /// <summary>
    /// Normalized height [0..1].
    /// </summary>
    public double Height { get; }

    public bool IsValid => Width >= MinimumNormalizedExtent && Height >= MinimumNormalizedExtent;

    public double ApproximateMagnification =>
        IsValid ? Math.Round(1.0 / Math.Max(Width, Height), 1) : 1.0;

    public static bool TryCreate(double x, double y, double width, double height, out ZoomRegion? region)
    {
        double nx = Math.Clamp(x, 0.0, 1.0);
        double ny = Math.Clamp(y, 0.0, 1.0);
        double nw = Math.Clamp(width, 0.0, 1.0 - nx);
        double nh = Math.Clamp(height, 0.0, 1.0 - ny);

        if (nw < MinimumNormalizedExtent || nh < MinimumNormalizedExtent || (nw >= 0.99 && nh >= 0.99))
        {
            region = null;
            return false;
        }

        region = new ZoomRegion(nx, ny, nw, nh);
        return true;
    }

    /// <summary>
    /// Returns a zoomed-in region (smaller normalized extent) centered on the current region.
    /// </summary>
    public ZoomRegion ZoomIn(double scaleFactor = 0.8)
    {
        return ScaleAroundCenter(scaleFactor);
    }

    /// <summary>
    /// Returns a zoomed-out region (larger normalized extent) centered on the current region,
    /// or null if the region expands to full frame.
    /// </summary>
    public ZoomRegion? ZoomOut(double scaleFactor = 1.25)
    {
        var scaled = ScaleAroundCenter(scaleFactor);
        if (scaled.Width >= MaximumNormalizedExtent && scaled.Height >= MaximumNormalizedExtent)
        {
            return null;
        }
        return scaled;
    }

    private ZoomRegion ScaleAroundCenter(double factor)
    {
        double cx = X + Width / 2.0;
        double cy = Y + Height / 2.0;

        double newW = Math.Clamp(Width * factor, MinimumNormalizedExtent, 1.0);
        double newH = Math.Clamp(Height * factor, MinimumNormalizedExtent, 1.0);

        double newX = Math.Clamp(cx - newW / 2.0, 0.0, 1.0 - newW);
        double newY = Math.Clamp(cy - newH / 2.0, 0.0, 1.0 - newH);

        return new ZoomRegion(newX, newY, newW, newH);
    }
}
