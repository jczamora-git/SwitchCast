using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SwitchCast.Models.Annotations;
using SwitchCast.Models.Presenter;
using SwitchCast.Services.Annotations;
using SwitchCast.Services.Presenter;

namespace SwitchCast.ViewModels;

/// <summary>
/// ViewModel managing the independent floating Drawing Tools toolbar, active tool states,
/// color palette, thickness presets, and undo/redo operations.
/// </summary>
public partial class AnnotationToolbarViewModel : ObservableObject, IDisposable
{
    private readonly IAnnotationService _annotationService;
    private readonly IPresenterWindowCoordinator? _coordinator;
    private readonly IAnnotationToolbarService? _toolbarService;
    private bool _disposed;

    public AnnotationToolbarViewModel(
        IAnnotationService annotationService,
        IPresenterWindowCoordinator? coordinator = null,
        IAnnotationToolbarService? toolbarService = null)
    {
        _annotationService = annotationService ?? throw new ArgumentNullException(nameof(annotationService));
        _coordinator = coordinator;
        _toolbarService = toolbarService;

        _annotationService.StateChanged += OnAnnotationStateChanged;
        _annotationService.StrokesChanged += OnAnnotationStrokesChanged;
    }

    public AnnotationTool ActiveTool
    {
        get => _annotationService.ActiveTool;
        set => _annotationService.ActiveTool = value;
    }

    public bool IsPointerActive => ActiveTool == AnnotationTool.Pointer;
    public bool IsPencilActive => ActiveTool == AnnotationTool.Pencil;
    public bool IsBallpenActive => ActiveTool == AnnotationTool.Ballpen;
    public bool IsHighlighterActive => ActiveTool == AnnotationTool.Highlighter;
    public bool IsEraserActive => ActiveTool == AnnotationTool.Eraser;

    public string ActiveColorHex
    {
        get => _annotationService.ActiveColorHex;
        set => _annotationService.ActiveColorHex = value;
    }

    public double ActiveThickness
    {
        get => _annotationService.ActiveThickness;
        set => _annotationService.ActiveThickness = value;
    }

    public bool CanUndo => _annotationService.CanUndo;
    public bool CanRedo => _annotationService.CanRedo;
    public bool HasStrokes => _annotationService.CurrentStrokes.Count > 0;

    [RelayCommand]
    public void SelectTool(string toolName)
    {
        if (Enum.TryParse<AnnotationTool>(toolName, true, out var tool))
        {
            _annotationService.ActiveTool = tool;
        }
    }

    [RelayCommand]
    public void SelectColor(string colorHex)
    {
        if (!string.IsNullOrWhiteSpace(colorHex))
        {
            _annotationService.ActiveColorHex = colorHex;
        }
    }

    [RelayCommand]
    public void SelectThickness(double thickness)
    {
        _annotationService.ActiveThickness = thickness;
    }

    [RelayCommand]
    public void Undo()
    {
        _annotationService.Undo();
    }

    [RelayCommand]
    public void Redo()
    {
        _annotationService.Redo();
    }

    [RelayCommand]
    public void ClearAll()
    {
        _annotationService.ClearAll();
    }

    [RelayCommand]
    public void Minimize()
    {
        if (_coordinator is not null)
        {
            _coordinator.MinimizeWindow(PresenterWindowKind.DrawingTools);
        }
        else
        {
            _toolbarService?.MinimizeToolbar();
        }
    }

    [RelayCommand]
    public void Close()
    {
        if (_coordinator is not null)
        {
            _coordinator.CloseWindow(PresenterWindowKind.DrawingTools);
        }
        else
        {
            _toolbarService?.CloseToolbar();
        }
    }

    private void OnAnnotationStateChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(ActiveTool));
        OnPropertyChanged(nameof(IsPointerActive));
        OnPropertyChanged(nameof(IsPencilActive));
        OnPropertyChanged(nameof(IsBallpenActive));
        OnPropertyChanged(nameof(IsHighlighterActive));
        OnPropertyChanged(nameof(IsEraserActive));
        OnPropertyChanged(nameof(ActiveColorHex));
        OnPropertyChanged(nameof(ActiveThickness));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(HasStrokes));
    }

    private void OnAnnotationStrokesChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(HasStrokes));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _annotationService.StateChanged -= OnAnnotationStateChanged;
            _annotationService.StrokesChanged -= OnAnnotationStrokesChanged;
        }
    }
}
