using SwitchCast.Models.Annotations;
using SwitchCast.Services.Annotations;
using Xunit;

namespace SwitchCast.Tests.Services;

public class AnnotationServiceTests
{
    [Fact]
    public void InitialState_DefaultToolIsPointer()
    {
        var service = new AnnotationService();

        Assert.Equal(AnnotationTool.Pointer, service.ActiveTool);
        Assert.False(service.CanUndo);
        Assert.False(service.CanRedo);
        Assert.Empty(service.CurrentStrokes);
        Assert.False(string.IsNullOrWhiteSpace(service.ActiveColorHex));
        Assert.True(service.ActiveThickness > 0);
    }

    [Fact]
    public void ToolAndStyleProperties_UpdateCorrectly()
    {
        var service = new AnnotationService();
        bool stateFired = false;
        service.StateChanged += (_, _) => stateFired = true;

        service.ActiveTool = AnnotationTool.Highlighter;
        Assert.Equal(AnnotationTool.Highlighter, service.ActiveTool);
        Assert.True(stateFired);

        stateFired = false;
        service.ActiveColorHex = "#00FF00";
        Assert.Equal("#00FF00", service.ActiveColorHex);
        Assert.True(stateFired);

        stateFired = false;
        service.ActiveThickness = 8.0;
        Assert.Equal(8.0, service.ActiveThickness);
        Assert.True(stateFired);
    }

    [Fact]
    public void AddStroke_AddsToCurrentStrokes_AndEnablesUndo()
    {
        var service = new AnnotationService();
        var stroke = new AnnotationStroke(
            new[] { new AnnotationPoint(0.1, 0.1), new AnnotationPoint(0.2, 0.2) },
            AnnotationTool.Pencil,
            "#FF0000",
            3.0,
            1.0);

        service.AddStroke(stroke);

        Assert.Single(service.CurrentStrokes);
        Assert.True(service.CanUndo);
        Assert.False(service.CanRedo);
    }

    [Fact]
    public void UndoAndRedo_ManipulateStrokesCorrectly()
    {
        var service = new AnnotationService();
        var stroke1 = new AnnotationStroke(
            new[] { new AnnotationPoint(0.1, 0.1), new AnnotationPoint(0.2, 0.2) },
            AnnotationTool.Pencil,
            "#FF0000",
            3.0,
            1.0);
        var stroke2 = new AnnotationStroke(
            new[] { new AnnotationPoint(0.3, 0.3), new AnnotationPoint(0.4, 0.4) },
            AnnotationTool.Ballpen,
            "#00FF00",
            4.0,
            1.0);

        service.AddStroke(stroke1);
        service.AddStroke(stroke2);
        Assert.Equal(2, service.CurrentStrokes.Count);

        // Undo stroke2
        service.Undo();
        Assert.Single(service.CurrentStrokes);
        Assert.Same(stroke1, service.CurrentStrokes[0]);
        Assert.True(service.CanUndo);
        Assert.True(service.CanRedo);

        // Undo stroke1
        service.Undo();
        Assert.Empty(service.CurrentStrokes);
        Assert.False(service.CanUndo);
        Assert.True(service.CanRedo);

        // Redo stroke1
        service.Redo();
        Assert.Single(service.CurrentStrokes);
        Assert.Same(stroke1, service.CurrentStrokes[0]);

        // Redo stroke2
        service.Redo();
        Assert.Equal(2, service.CurrentStrokes.Count);
        Assert.Same(stroke2, service.CurrentStrokes[1]);
        Assert.False(service.CanRedo);
    }

    [Fact]
    public void ClearAll_RemovesAllStrokes_AndUndoRestoresThem()
    {
        var service = new AnnotationService();
        var stroke = new AnnotationStroke(
            new[] { new AnnotationPoint(0.1, 0.1), new AnnotationPoint(0.2, 0.2) },
            AnnotationTool.Pencil,
            "#FF0000",
            3.0,
            1.0);
        service.AddStroke(stroke);
        Assert.Single(service.CurrentStrokes);

        service.ClearAll();
        Assert.Empty(service.CurrentStrokes);
        Assert.True(service.CanUndo);

        service.Undo();
        Assert.Single(service.CurrentStrokes);
        Assert.Same(stroke, service.CurrentStrokes[0]);
    }

    [Fact]
    public void SourceIsolation_PreservesStrokesPerSource()
    {
        var service = new AnnotationService();

        // Source 1
        service.SetSourceContext("source-window-1");
        var stroke1 = new AnnotationStroke(
            new[] { new AnnotationPoint(0.1, 0.1), new AnnotationPoint(0.2, 0.2) },
            AnnotationTool.Pencil,
            "#FF0000",
            3.0,
            1.0);
        service.AddStroke(stroke1);
        Assert.Single(service.CurrentStrokes);

        // Switch to Source 2
        service.SetSourceContext("source-display-2");
        Assert.Empty(service.CurrentStrokes);
        Assert.False(service.CanUndo);

        var stroke2 = new AnnotationStroke(
            new[] { new AnnotationPoint(0.5, 0.5), new AnnotationPoint(0.6, 0.6) },
            AnnotationTool.Highlighter,
            "#FFFF00",
            12.0,
            0.5);
        service.AddStroke(stroke2);
        Assert.Single(service.CurrentStrokes);
        Assert.Same(stroke2, service.CurrentStrokes[0]);

        // Switch back to Source 1
        service.SetSourceContext("source-window-1");
        Assert.Single(service.CurrentStrokes);
        Assert.Same(stroke1, service.CurrentStrokes[0]);
        Assert.True(service.CanUndo);
    }

    [Fact]
    public void PowerPointSlideIsolation_PreservesStrokesPerSlide()
    {
        var service = new AnnotationService();

        // Slide 1
        service.SetSourceContext("powerpoint-deck-a", slideIndex: 1);
        var strokeSlide1 = new AnnotationStroke(
            new[] { new AnnotationPoint(0.1, 0.1), new AnnotationPoint(0.2, 0.2) },
            AnnotationTool.Pencil,
            "#FF0000",
            3.0,
            1.0);
        service.AddStroke(strokeSlide1);
        Assert.Single(service.CurrentStrokes);

        // Slide 2
        service.SetSourceContext("powerpoint-deck-a", slideIndex: 2);
        Assert.Empty(service.CurrentStrokes);

        // Return to Slide 1
        service.SetSourceContext("powerpoint-deck-a", slideIndex: 1);
        Assert.Single(service.CurrentStrokes);
        Assert.Same(strokeSlide1, service.CurrentStrokes[0]);
    }

    [Fact]
    public void EraseAt_RemovesIntersectingStrokes()
    {
        var service = new AnnotationService();
        var stroke = new AnnotationStroke(
            new[] { new AnnotationPoint(0.5, 0.5), new AnnotationPoint(0.5, 0.8) },
            AnnotationTool.Ballpen,
            "#0000FF",
            4.0,
            1.0);
        service.AddStroke(stroke);
        Assert.Single(service.CurrentStrokes);

        // Erase far away
        bool erased = service.EraseStrokesAt(new AnnotationPoint(0.1, 0.1), radius: 0.02);
        Assert.False(erased);
        Assert.Single(service.CurrentStrokes);

        // Erase intersecting point (0.5, 0.6)
        erased = service.EraseStrokesAt(new AnnotationPoint(0.5, 0.6), radius: 0.05);
        Assert.True(erased);
        Assert.Empty(service.CurrentStrokes);

        // Undo erase
        service.Undo();
        Assert.Single(service.CurrentStrokes);
    }

    [Fact]
    public void ClearAllSessions_ClearsEverything()
    {
        var service = new AnnotationService();
        service.SetSourceContext("src-1");
        service.AddStroke(new AnnotationStroke(new[] { new AnnotationPoint(0, 0), new AnnotationPoint(1, 1) }, AnnotationTool.Pencil, "#FFF", 2, 1));

        service.SetSourceContext("src-2");
        service.AddStroke(new AnnotationStroke(new[] { new AnnotationPoint(0, 0), new AnnotationPoint(1, 1) }, AnnotationTool.Pencil, "#FFF", 2, 1));

        service.ClearAllSessions();

        service.SetSourceContext("src-1");
        Assert.Empty(service.CurrentStrokes);

        service.SetSourceContext("src-2");
        Assert.Empty(service.CurrentStrokes);
    }
}
