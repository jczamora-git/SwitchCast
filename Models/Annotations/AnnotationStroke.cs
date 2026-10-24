namespace SwitchCast.Models.Annotations;

/// <summary>
/// Represents a single completed or in-progress vector stroke drawn on the presentation output.
/// Stores points in normalized coordinates (0.0 to 1.0) relative to the visible content rectangle.
/// </summary>
public sealed class AnnotationStroke
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public AnnotationTool Tool { get; init; } = AnnotationTool.Ballpen;

    /// <summary>
    /// Hex color string, e.g. "#FF2A2A" or "#FFFF00".
    /// </summary>
    public string ColorHex { get; init; } = "#FF2A2A";

    /// <summary>
    /// Baseline stroke thickness in logical DIPs (e.g. 2 for Pencil, 4 for Ballpen, 16 for Highlighter).
    /// </summary>
    public double Thickness { get; init; } = 4.0;

    /// <summary>
    /// Visual opacity (1.0 for opaque pencil/ballpen, ~0.4 for highlighter).
    /// </summary>
    public double Opacity { get; init; } = 1.0;

    /// <summary>
    /// List of ordered points normalized (0.0 to 1.0) relative to the presentation content area.
    /// </summary>
    public List<AnnotationPoint> Points { get; init; } = new();

    /// <summary>
    /// Bounding box minimum normalized coordinates.
    /// </summary>
    public double MinX { get; private set; } = 1.0;
    public double MinY { get; private set; } = 1.0;
    public double MaxX { get; private set; } = 0.0;
    public double MaxY { get; private set; } = 0.0;
    public AnnotationStroke() { }

    public AnnotationStroke(
        IEnumerable<AnnotationPoint> points,
        AnnotationTool tool,
        string colorHex,
        double thickness,
        double opacity)
    {
        Tool = tool;
        ColorHex = colorHex;
        Thickness = thickness;
        Opacity = opacity;
        foreach (var p in points)
        {
            AddPoint(p);
        }
    }

    public void AddPoint(AnnotationPoint point)
    {
        Points.Add(point);
        if (point.X < MinX) MinX = point.X;
        if (point.Y < MinY) MinY = point.Y;
        if (point.X > MaxX) MaxX = point.X;
        if (point.Y > MaxY) MaxY = point.Y;
    }

    public void RecomputeBounds()
    {
        if (Points.Count == 0)
        {
            MinX = MinY = 0.0;
            MaxX = MaxY = 0.0;
            return;
        }

        MinX = double.MaxValue;
        MinY = double.MaxValue;
        MaxX = double.MinValue;
        MaxY = double.MinValue;

        foreach (var pt in Points)
        {
            if (pt.X < MinX) MinX = pt.X;
            if (pt.Y < MinY) MinY = pt.Y;
            if (pt.X > MaxX) MaxX = pt.X;
            if (pt.Y > MaxY) MaxY = pt.Y;
        }
    }

    /// <summary>
    /// Tests whether any point along this stroke falls within a normalized tolerance radius of the specified point.
    /// Used for precise eraser hit-testing.
    /// </summary>
    public bool IntersectsNormalizedCircle(AnnotationPoint center, double radius)
    {
        if (Points.Count == 0)
        {
            return false;
        }

        // Fast rejection with bounding box + radius margin
        if (center.X < MinX - radius || center.X > MaxX + radius ||
            center.Y < MinY - radius || center.Y > MaxY + radius)
        {
            return false;
        }

        double radiusSq = radius * radius;

        if (Points.Count == 1)
        {
            return Points[0].DistanceSquaredTo(center) <= radiusSq;
        }

        for (int i = 0; i < Points.Count - 1; i++)
        {
            if (DistanceSquaredToSegment(center, Points[i], Points[i + 1]) <= radiusSq)
            {
                return true;
            }
        }

        return false;
    }

    private static double DistanceSquaredToSegment(AnnotationPoint p, AnnotationPoint a, AnnotationPoint b)
    {
        double abx = b.X - a.X;
        double aby = b.Y - a.Y;
        double apx = p.X - a.X;
        double apy = p.Y - a.Y;

        double segLenSq = (abx * abx) + (aby * aby);
        if (segLenSq <= 1e-12)
        {
            return (apx * apx) + (apy * apy);
        }

        double t = Math.Clamp(((apx * abx) + (apy * aby)) / segLenSq, 0.0, 1.0);
        double nearestX = a.X + (t * abx);
        double nearestY = a.Y + (t * aby);

        double dx = p.X - nearestX;
        double dy = p.Y - nearestY;
        return (dx * dx) + (dy * dy);
    }
}
