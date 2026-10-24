using SwitchCast.Models;
using SwitchCast.Models.Annotations;

namespace SwitchCast.Services.Annotations;

/// <summary>
/// Authoritative service managing live drawing tools, source-isolated annotation contexts,
/// multi-level undo/redo, and stroke storage.
/// </summary>
public sealed class AnnotationService : IAnnotationService
{
    private sealed class SourceAnnotationContext
    {
        public List<AnnotationStroke> Strokes { get; } = new();
        public Stack<IAnnotationAction> UndoStack { get; } = new();
        public Stack<IAnnotationAction> RedoStack { get; } = new();
    }

    private interface IAnnotationAction
    {
        void Undo(List<AnnotationStroke> strokes);
        void Redo(List<AnnotationStroke> strokes);
    }

    private sealed class AddStrokeAction : IAnnotationAction
    {
        private readonly AnnotationStroke _stroke;

        public AddStrokeAction(AnnotationStroke stroke)
        {
            _stroke = stroke;
        }

        public void Undo(List<AnnotationStroke> strokes)
        {
            strokes.Remove(_stroke);
        }

        public void Redo(List<AnnotationStroke> strokes)
        {
            if (!strokes.Contains(_stroke))
            {
                strokes.Add(_stroke);
            }
        }
    }

    private sealed class EraseStrokesAction : IAnnotationAction
    {
        private readonly List<(int Index, AnnotationStroke Stroke)> _removed;

        public EraseStrokesAction(List<(int Index, AnnotationStroke Stroke)> removed)
        {
            _removed = removed;
        }

        public void Undo(List<AnnotationStroke> strokes)
        {
            // Re-insert at original indices
            foreach (var item in _removed)
            {
                int idx = Math.Clamp(item.Index, 0, strokes.Count);
                strokes.Insert(idx, item.Stroke);
            }
        }

        public void Redo(List<AnnotationStroke> strokes)
        {
            foreach (var item in _removed)
            {
                strokes.Remove(item.Stroke);
            }
        }
    }

    private sealed class ClearAllAction : IAnnotationAction
    {
        private readonly List<AnnotationStroke> _cleared;

        public ClearAllAction(List<AnnotationStroke> cleared)
        {
            _cleared = new List<AnnotationStroke>(cleared);
        }

        public void Undo(List<AnnotationStroke> strokes)
        {
            strokes.Clear();
            strokes.AddRange(_cleared);
        }

        public void Redo(List<AnnotationStroke> strokes)
        {
            strokes.Clear();
        }
    }

    private readonly Dictionary<string, SourceAnnotationContext> _contexts = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    private string _currentContextKey = "default";
    private AnnotationTool _activeTool = AnnotationTool.Pointer;
    private string _activeColorHex = "#FF2A2A";
    private double _activeThickness = 4.0;

    public event EventHandler? StrokesChanged;
    public event EventHandler? StateChanged;

    public AnnotationTool ActiveTool
    {
        get => _activeTool;
        set
        {
            if (_activeTool != value)
            {
                _activeTool = value;
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string ActiveColorHex
    {
        get => _activeColorHex;
        set
        {
            if (!string.Equals(_activeColorHex, value, StringComparison.OrdinalIgnoreCase))
            {
                _activeColorHex = value;
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public double ActiveThickness
    {
        get => _activeThickness;
        set
        {
            if (Math.Abs(_activeThickness - value) > 0.01)
            {
                _activeThickness = Math.Clamp(value, 1.0, 32.0);
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public bool CanUndo
    {
        get
        {
            lock (_lock)
            {
                return GetContext(_currentContextKey).UndoStack.Count > 0;
            }
        }
    }

    public bool CanRedo
    {
        get
        {
            lock (_lock)
            {
                return GetContext(_currentContextKey).RedoStack.Count > 0;
            }
        }
    }

    public IReadOnlyList<AnnotationStroke> CurrentStrokes
    {
        get
        {
            lock (_lock)
            {
                return GetContext(_currentContextKey).Strokes.ToList();
            }
        }
    }

    private SourceAnnotationContext GetContext(string key)
    {
        if (!_contexts.TryGetValue(key, out var ctx))
        {
            ctx = new SourceAnnotationContext();
            _contexts[key] = ctx;
        }
        return ctx;
    }

    public void SetSourceContext(CaptureSource? source, int slideIndex = -1)
    {
        string newKey;
        if (source is null)
        {
            newKey = "default";
        }
        else if (source is PowerPointSource ppt)
        {
            newKey = slideIndex >= 0
                ? $"ppt_{ppt.Id}_slide_{slideIndex}"
                : $"ppt_{ppt.Id}";
        }
        else
        {
            newKey = source.Id;
        }

        lock (_lock)
        {
            if (string.Equals(_currentContextKey, newKey, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            _currentContextKey = newKey;
        }

        StrokesChanged?.Invoke(this, EventArgs.Empty);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetSourceContext(string contextKey, int slideIndex = -1)
    {
        string newKey = string.IsNullOrWhiteSpace(contextKey)
            ? "default"
            : (slideIndex >= 0 ? $"{contextKey}_slide_{slideIndex}" : contextKey);

        lock (_lock)
        {
            if (string.Equals(_currentContextKey, newKey, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            _currentContextKey = newKey;
        }

        StrokesChanged?.Invoke(this, EventArgs.Empty);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void AddStroke(AnnotationStroke stroke)
    {
        ArgumentNullException.ThrowIfNull(stroke);

        lock (_lock)
        {
            var ctx = GetContext(_currentContextKey);
            ctx.Strokes.Add(stroke);
            ctx.UndoStack.Push(new AddStrokeAction(stroke));
            ctx.RedoStack.Clear();
        }

        StrokesChanged?.Invoke(this, EventArgs.Empty);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool EraseStrokesAt(AnnotationPoint point, double radius)
    {
        List<(int Index, AnnotationStroke Stroke)> removed = new();

        lock (_lock)
        {
            var ctx = GetContext(_currentContextKey);
            for (int i = ctx.Strokes.Count - 1; i >= 0; i--)
            {
                var stroke = ctx.Strokes[i];
                if (stroke.IntersectsNormalizedCircle(point, radius))
                {
                    removed.Add((i, stroke));
                    ctx.Strokes.RemoveAt(i);
                }
            }

            if (removed.Count > 0)
            {
                // Push erase action to undo
                ctx.UndoStack.Push(new EraseStrokesAction(removed));
                ctx.RedoStack.Clear();
            }
        }

        if (removed.Count > 0)
        {
            StrokesChanged?.Invoke(this, EventArgs.Empty);
            StateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        return false;
    }

    public void ClearAll()
    {
        lock (_lock)
        {
            var ctx = GetContext(_currentContextKey);
            if (ctx.Strokes.Count == 0)
            {
                return;
            }

            ctx.UndoStack.Push(new ClearAllAction(ctx.Strokes));
            ctx.RedoStack.Clear();
            ctx.Strokes.Clear();
        }

        StrokesChanged?.Invoke(this, EventArgs.Empty);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool Undo()
    {
        bool changed = false;
        lock (_lock)
        {
            var ctx = GetContext(_currentContextKey);
            if (ctx.UndoStack.Count > 0)
            {
                var action = ctx.UndoStack.Pop();
                action.Undo(ctx.Strokes);
                ctx.RedoStack.Push(action);
                changed = true;
            }
        }

        if (changed)
        {
            StrokesChanged?.Invoke(this, EventArgs.Empty);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        return changed;
    }

    public bool Redo()
    {
        bool changed = false;
        lock (_lock)
        {
            var ctx = GetContext(_currentContextKey);
            if (ctx.RedoStack.Count > 0)
            {
                var action = ctx.RedoStack.Pop();
                action.Redo(ctx.Strokes);
                ctx.UndoStack.Push(action);
                changed = true;
            }
        }

        if (changed)
        {
            StrokesChanged?.Invoke(this, EventArgs.Empty);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        return changed;
    }

    public void ClearAllSessions()
    {
        lock (_lock)
        {
            _contexts.Clear();
            _currentContextKey = "default";
            _activeTool = AnnotationTool.Pointer;
        }

        StrokesChanged?.Invoke(this, EventArgs.Empty);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
