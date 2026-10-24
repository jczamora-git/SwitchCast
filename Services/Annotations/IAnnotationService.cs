using SwitchCast.Models;
using SwitchCast.Models.Annotations;

namespace SwitchCast.Services.Annotations;

/// <summary>
/// Service managing live presentation annotations, per-source drawing state, undo/redo stacks, and tool settings.
/// </summary>
public interface IAnnotationService
{
    /// <summary>
    /// Gets or sets the active annotation tool (Pointer, Pencil, Ballpen, Highlighter, Eraser).
    /// </summary>
    AnnotationTool ActiveTool { get; set; }

    /// <summary>
    /// Gets or sets the active drawing color (hex format, e.g. "#FF2A2A").
    /// </summary>
    string ActiveColorHex { get; set; }

    /// <summary>
    /// Gets or sets the active stroke thickness in logical DIPs.
    /// </summary>
    double ActiveThickness { get; set; }

    /// <summary>
    /// Gets whether an undo operation is available in the current source context.
    /// </summary>
    bool CanUndo { get; }

    /// <summary>
    /// Gets whether a redo operation is available in the current source context.
    /// </summary>
    bool CanRedo { get; }

    /// <summary>
    /// Gets the list of completed strokes for the currently active source context.
    /// </summary>
    IReadOnlyList<AnnotationStroke> CurrentStrokes { get; }

    /// <summary>
    /// Event raised when the strokes in the active context change (add, erase, undo, redo, clear, or context switch).
    /// </summary>
    event EventHandler? StrokesChanged;

    /// <summary>
    /// Event raised when active tool, color, thickness, or undo/redo capability changes.
    /// </summary>
    event EventHandler? StateChanged;

    /// <summary>
    /// Adds a newly completed stroke to the current source context and pushes it to the undo stack.
    /// </summary>
    void AddStroke(AnnotationStroke stroke);

    /// <summary>
    /// Erases any strokes intersecting the normalized point within the given normalized radius, recording the change for Undo.
    /// </summary>
    bool EraseStrokesAt(AnnotationPoint point, double radius);

    /// <summary>
    /// Clears all annotations in the current context, pushing the cleared strokes to Undo.
    /// </summary>
    void ClearAll();

    /// <summary>
    /// Undoes the last drawing or erase operation in the current source context.
    /// </summary>
    bool Undo();

    /// <summary>
    /// Redoes the last undone operation in the current source context.
    /// </summary>
    bool Redo();

    /// <summary>
    /// Updates the current presentation source context (isolating drawings per source and per PowerPoint slide).
    /// </summary>
    void SetSourceContext(CaptureSource? source, int slideIndex = -1);

    /// <summary>
    /// Updates the current presentation source context by key (e.g. for testing or custom source IDs).
    /// </summary>
    void SetSourceContext(string contextKey, int slideIndex = -1);

    /// <summary>
    /// Clears all session annotations across all sources (called when presentation output closes).
    /// </summary>
    void ClearAllSessions();
}
