namespace SwitchCast.Models.Annotations;

/// <summary>
/// Represents a 2D point normalized relative to the visible presentation content rectangle (0.0 to 1.0).
/// </summary>
public readonly record struct AnnotationPoint(double X, double Y)
{
    /// <summary>
    /// Computes the Euclidean distance squared between this point and another normalized point.
    /// </summary>
    public double DistanceSquaredTo(AnnotationPoint other)
    {
        double dx = X - other.X;
        double dy = Y - other.Y;
        return (dx * dx) + (dy * dy);
    }

    /// <summary>
    /// Computes the Euclidean distance between this point and another normalized point.
    /// </summary>
    public double DistanceTo(AnnotationPoint other)
    {
        return Math.Sqrt(DistanceSquaredTo(other));
    }
}
