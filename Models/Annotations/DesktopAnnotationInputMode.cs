namespace SwitchCast.Models.Annotations;

/// <summary>
/// Operational input mode for the native Win32 desktop annotation overlay surface.
/// </summary>
public enum DesktopAnnotationInputMode
{
    /// <summary>
    /// Pointer mode: The overlay window is click-through (WS_EX_TRANSPARENT).
    /// All clicks, scrolls, and typing pass directly to the demonstrated application underneath.
    /// Drawn strokes remain visible on top of the app.
    /// </summary>
    Pointer,

    /// <summary>
    /// Draw mode: The overlay window captures pointer/mouse input.
    /// The presenter draws directly on the screen over the demonstrated application.
    /// Does not steal focus from the demonstrated application.
    /// Pressing Esc, right-clicking, or using the hotkey leaves Draw mode.
    /// </summary>
    Draw
}
