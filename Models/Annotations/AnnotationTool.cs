namespace SwitchCast.Models.Annotations;

/// <summary>
/// Specifies the active drawing or pointer mode on the live presentation annotation surface.
/// </summary>
public enum AnnotationTool
{
    /// <summary>
    /// Pointer mode: disables drawing interception; mouse/pen passes through to underlying desktop/content.
    /// </summary>
    Pointer,

    /// <summary>
    /// Thin, lightweight freehand pencil stroke.
    /// </summary>
    Pencil,

    /// <summary>
    /// Smooth, fully opaque ballpen line with rounded caps and joins.
    /// </summary>
    Ballpen,

    /// <summary>
    /// Wide translucent stroke with semi-transparent blending.
    /// </summary>
    Highlighter,

    /// <summary>
    /// Eraser mode that removes strokes intersecting the eraser path without altering underlying content.
    /// </summary>
    Eraser
}
