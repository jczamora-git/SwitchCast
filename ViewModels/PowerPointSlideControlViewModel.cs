using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Media;
using SwitchCast.Models;
using SwitchCast.Services;
using SwitchCast.Services.Capture;
using SwitchCast.Services.Diagnostics;
using SwitchCast.Services.PowerPoint;

namespace SwitchCast.ViewModels;

/// <summary>
/// ViewModel for the dedicated PowerPoint Slide Control workspace.
/// Maintains independent Preview and Live Output state while synchronizing with
/// PresentationCoordinator, PowerPointPresentationService, and PowerPointLiveService.
/// </summary>
public partial class PowerPointSlideControlViewModel : ObservableObject, IDisposable
{
    private readonly IPresentationStateService _presentationStateService;
    private readonly IPresentationCoordinator _presentationCoordinator;
    private readonly IPowerPointPresentationService _powerPointService;
    private readonly IPowerPointLiveService? _powerPointLiveService;
    private readonly INavigationService _navigationService;
    private readonly SourcesViewModel? _sourcesViewModel;
    private readonly IApplicationSettingsService? _settingsService;
    private readonly ICaptureCoordinator? _captureCoordinator;
    private IUIThreadDispatcher? _dispatcher;
    private Microsoft.UI.Dispatching.DispatcherQueue? _dispatcherQueue;
    private readonly SemaphoreSlim _navigationLock = new(1, 1);
    private bool _isRefreshingDecks;
    private bool _disposed;

    public ObservableCollection<PowerPointSource> AvailableDecks { get; } = [];

    public ObservableCollection<PowerPointSlideItem> Slides { get; } = [];

    [ObservableProperty]
    private PowerPointSource? _selectedDeck;

    [ObservableProperty]
    private int _previewSlideIndex = 1;

    [ObservableProperty]
    private PowerPointSlideItem? _selectedSlideItem;

    [ObservableProperty]
    private bool _isTakingSlide;

    [ObservableProperty]
    private bool _isNavigatingLive;

    [ObservableProperty]
    private bool _isLoadingDecks;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>
    /// Raised when the preview slide selection changes so the UI filmstrip can scroll the item into view.
    /// </summary>
    public event EventHandler<int>? PreviewSlideSelected;

    public PowerPointSlideControlViewModel(
        IPresentationStateService presentationStateService,
        IPresentationCoordinator presentationCoordinator,
        IPowerPointPresentationService powerPointService,
        INavigationService navigationService,
        IPowerPointLiveService? powerPointLiveService = null,
        SourcesViewModel? sourcesViewModel = null,
        IApplicationSettingsService? settingsService = null,
        ICaptureCoordinator? captureCoordinator = null,
        IUIThreadDispatcher? uiDispatcher = null)
    {
        _presentationStateService = presentationStateService ?? throw new ArgumentNullException(nameof(presentationStateService));
        _presentationCoordinator = presentationCoordinator ?? throw new ArgumentNullException(nameof(presentationCoordinator));
        _powerPointService = powerPointService ?? throw new ArgumentNullException(nameof(powerPointService));
        _navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        _powerPointLiveService = powerPointLiveService;
        _sourcesViewModel = sourcesViewModel;
        _settingsService = settingsService;
        _captureCoordinator = captureCoordinator;
        _dispatcher = UIThreadDispatcherProvider.Resolve(uiDispatcher);

        SubscribeEvents();
        RefreshDecks();
        SyncLiveState();
    }

    public void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue)
    {
        _dispatcherQueue = dispatcherQueue;
    }

    #region Deck & Empty State Properties

    public bool HasDecks => AvailableDecks.Count > 0;

    public bool HasNoDecks => AvailableDecks.Count == 0;

    public string DeckModeBadgeText => SelectedDeck is null
        ? string.Empty
        : (SelectedDeck.IsLiveSlideshow ? "PowerPoint Live (Animated)" : "Static Slide Deck");

    public string DeckInfoSummary => SelectedDeck is null
        ? "No presentation selected"
        : $"{SelectedDeck.Title} • {PreviewTotalSlides} {(PreviewTotalSlides == 1 ? "slide" : "slides")} • {(SelectedDeck.IsLiveSlideshow ? "Live Slideshow" : "Static Slides")}";

    #endregion

    #region Preview State Properties (Independent of Live)

    public int PreviewTotalSlides => SelectedDeck is null
        ? 0
        : Math.Max(SelectedDeck.SlideCount, SelectedDeck.SlideImagePaths?.Count ?? 0);

    public string PreviewSlideCounterText => PreviewTotalSlides > 0
        ? $"Slide {PreviewSlideIndex} of {PreviewTotalSlides}"
        : (SelectedDeck is not null ? "No rendered slides" : "No deck selected");

    public string? PreviewSlideImagePath
    {
        get
        {
            if (SelectedDeck?.SlideImagePaths is null || SelectedDeck.SlideImagePaths.Count == 0)
            {
                return null;
            }

            int idx = PreviewSlideIndex - 1;
            if (idx < 0 || idx >= SelectedDeck.SlideImagePaths.Count)
            {
                return null;
            }

            return SelectedDeck.SlideImagePaths[idx];
        }
    }

    public bool HasPreviewSlideImage => !string.IsNullOrWhiteSpace(PreviewSlideImagePath);

    public bool CanTakeSlide =>
        SelectedDeck is not null &&
        SelectedDeck.IsAvailable &&
        (PreviewTotalSlides > 0 || SelectedDeck.IsLiveSlideshow) &&
        !IsTakingSlide;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

    #endregion

    #region Live Output State Properties

    public bool IsOutputActive => _presentationCoordinator.Status != PresentationStatus.Idle;

    public bool IsPowerPointLiveOnAir =>
        IsOutputActive &&
        _presentationCoordinator.IsActiveSourcePowerPoint &&
        _presentationCoordinator.CurrentPresentationSource is PowerPointSource;

    public bool IsLiveAnimatedSlideshow =>
        IsPowerPointLiveOnAir &&
        _presentationCoordinator.CurrentPresentationSource is PowerPointSource ppt &&
        ppt.IsLiveSlideshow;

    public bool IsLiveStaticSlideshow => IsPowerPointLiveOnAir && !IsLiveAnimatedSlideshow;

    public bool IsNonPowerPointOnAir =>
        IsOutputActive &&
        _presentationCoordinator.CurrentPresentationSource is not null &&
        !IsPowerPointLiveOnAir;

    public bool IsOutputIdle => !IsOutputActive || _presentationCoordinator.CurrentPresentationSource is null;

    public PowerPointSource? ActiveLiveDeck => LivePowerPointSource;

    public PowerPointSource? LivePowerPointSource =>
        IsPowerPointLiveOnAir ? _presentationCoordinator.CurrentPresentationSource as PowerPointSource : null;

    public int LiveSlideIndex
    {
        get
        {
            if (!IsPowerPointLiveOnAir || LivePowerPointSource is not PowerPointSource ppt)
            {
                return 0;
            }

            if (ppt.IsLiveSlideshow && _powerPointLiveService is not null)
            {
                return _powerPointLiveService.CurrentSlideIndex > 0
                    ? _powerPointLiveService.CurrentSlideIndex
                    : ppt.CurrentSlideIndex;
            }

            int coordinatorIdx = _presentationCoordinator.PowerPointCurrentSlideIndex;
            return coordinatorIdx > 0 ? coordinatorIdx : ppt.CurrentSlideIndex;
        }
    }

    public int LiveTotalSlides
    {
        get
        {
            if (!IsPowerPointLiveOnAir || LivePowerPointSource is not PowerPointSource ppt)
            {
                return 0;
            }

            if (ppt.IsLiveSlideshow && _powerPointLiveService is not null && _powerPointLiveService.TotalSlideCount > 0)
            {
                return _powerPointLiveService.TotalSlideCount;
            }

            return Math.Max(ppt.SlideCount, ppt.SlideImagePaths?.Count ?? 0);
        }
    }

    public string LiveSlideCounterText
    {
        get
        {
            if (IsPowerPointLiveOnAir)
            {
                if (LiveTotalSlides > 0)
                {
                    return $"Slide {LiveSlideIndex} of {LiveTotalSlides}";
                }

                return IsLiveAnimatedSlideshow ? "PowerPoint Live Active" : "Live";
            }

            if (IsNonPowerPointOnAir)
            {
                return $"On Air: {_presentationCoordinator.CurrentPresentationSource?.Title ?? "Other Source"}";
            }

            return "Output Idle";
        }
    }

    public string LiveStatusBadgeText
    {
        get
        {
            if (_presentationCoordinator.Status == PresentationStatus.Blackout)
            {
                return "BLACKOUT";
            }

            if (_presentationCoordinator.Status == PresentationStatus.Paused)
            {
                return "PAUSED";
            }

            if (IsPowerPointLiveOnAir)
            {
                return IsLiveAnimatedSlideshow ? "LIVE ANIMATED" : "LIVE";
            }

            if (IsNonPowerPointOnAir)
            {
                return "NON-PPT LIVE";
            }

            return "OFF AIR";
        }
    }

    public string LiveSourceTitle =>
        IsPowerPointLiveOnAir
            ? (LivePowerPointSource?.Title ?? "PowerPoint")
            : (IsNonPowerPointOnAir
                ? $"{_presentationCoordinator.CurrentPresentationSource?.Title} ({_presentationCoordinator.CurrentPresentationSource?.Type})"
                : "No source on air");

    public string? LiveStaticSlideImagePath
    {
        get
        {
            if (!IsLiveStaticSlideshow || LivePowerPointSource is not PowerPointSource ppt)
            {
                return null;
            }

            if (ppt.SlideImagePaths is null || ppt.SlideImagePaths.Count == 0)
            {
                return null;
            }

            int idx = Math.Clamp(LiveSlideIndex - 1, 0, ppt.SlideImagePaths.Count - 1);
            return ppt.SlideImagePaths[idx];
        }
    }

    public bool HasLiveStaticSlideImage => !string.IsNullOrWhiteSpace(LiveStaticSlideImagePath);

    public ImageSource? LiveCaptureImageSource =>
        IsLiveAnimatedSlideshow ? _captureCoordinator?.PreviewImageSource : null;

    public bool HasLiveCaptureImage => IsLiveAnimatedSlideshow && LiveCaptureImageSource is not null;

    public bool ShowLiveAnimatedPlaceholder => IsLiveAnimatedSlideshow && !HasLiveCaptureImage;

    public bool CanPreviousLive =>
        IsPowerPointLiveOnAir &&
        !IsNavigatingLive &&
        !IsTakingSlide &&
        (IsLiveAnimatedSlideshow || LiveSlideIndex > 1);

    public bool CanNextLive =>
        IsPowerPointLiveOnAir &&
        !IsNavigatingLive &&
        !IsTakingSlide &&
        (IsLiveAnimatedSlideshow || (LiveTotalSlides > 0 && LiveSlideIndex < LiveTotalSlides));

    #endregion

    #region Initialization & Deck Loading

    public async Task InitializeAsync()
    {
        if (_disposed)
        {
            return;
        }

        RefreshDecks();

        if (AvailableDecks.Count == 0 && _sourcesViewModel is not null)
        {
            IsLoadingDecks = true;
            try
            {
                await _sourcesViewModel.RefreshSourcesAsync();
                RefreshDecks();
            }
            catch (Exception ex)
            {
                SwitchCastDiagnostics.LogException(nameof(PowerPointSlideControlViewModel), nameof(InitializeAsync), ex);
            }
            finally
            {
                IsLoadingDecks = false;
            }
        }
    }

    public void RefreshDecks()
    {
        if (_isRefreshingDecks || _disposed)
        {
            return;
        }

        _isRefreshingDecks = true;
        try
        {
            var merged = new List<PowerPointSource>();

            void AddOrUpgrade(PowerPointSource candidate)
            {
                int existingIdx = merged.FindIndex(existing => IsSameDeck(existing, candidate));
                if (existingIdx < 0)
                {
                    merged.Add(candidate);
                    return;
                }

                var existing = merged[existingIdx];
                bool candidateHasMoreSlides =
                    (candidate.SlideImagePaths?.Count ?? 0) > (existing.SlideImagePaths?.Count ?? 0) ||
                    candidate.SlideCount > existing.SlideCount;

                if (candidateHasMoreSlides)
                {
                    merged[existingIdx] = candidate;
                }
            }

            foreach (var source in _presentationStateService.SelectedSources.OfType<PowerPointSource>())
            {
                AddOrUpgrade(source);
            }

            if (_sourcesViewModel is not null)
            {
                foreach (var source in _sourcesViewModel.ImportedPowerPointSources)
                {
                    AddOrUpgrade(source);
                }
            }

            if (_presentationCoordinator.CurrentPresentationSource is PowerPointSource activePpt)
            {
                AddOrUpgrade(activePpt);
            }

            var previousSelected = SelectedDeck;

            // Avoid clearing/rebuilding AvailableDecks or reassigning SelectedDeck when deck structure is unchanged
            // (e.g., when PresentationStateService.UpdateSelectedSource only updated CurrentSlideIndex during live navigation).
            bool listUnchanged = AvailableDecks.Count == merged.Count;
            if (listUnchanged)
            {
                for (int i = 0; i < merged.Count; i++)
                {
                    if (!HasSameDeckStructure(AvailableDecks[i], merged[i]))
                    {
                        listUnchanged = false;
                        break;
                    }
                }
            }

            if (listUnchanged)
            {
                UpdateSlideLiveMarkers();
                return;
            }

            AvailableDecks.Clear();
            foreach (var deck in merged)
            {
                AvailableDecks.Add(deck);
            }

            OnPropertyChanged(nameof(HasDecks));
            OnPropertyChanged(nameof(HasNoDecks));

            if (AvailableDecks.Count == 0)
            {
                SelectedDeck = null;
            }
            else if (previousSelected is not null)
            {
                var matched = AvailableDecks.FirstOrDefault(d => IsSameDeck(d, previousSelected));
                if (matched is not null)
                {
                    int savedPreview = PreviewSlideIndex;
                    SelectedDeck = matched;
                    if (PreviewTotalSlides > 0)
                    {
                        PreviewSlideIndex = Math.Clamp(savedPreview, 1, PreviewTotalSlides);
                    }
                }
                else
                {
                    SelectedDeck = AvailableDecks[0];
                }
            }
            else
            {
                SelectedDeck = AvailableDecks[0];
            }

            UpdateSlideLiveMarkers();
        }
        finally
        {
            _isRefreshingDecks = false;
        }
    }

    #endregion

    #region Commands

    [RelayCommand]
    private void NavigateToSources()
    {
        _navigationService.NavigateToSources();
    }

    [RelayCommand]
    private void SelectPreviewSlide(PowerPointSlideItem? item)
    {
        if (item is null)
        {
            return;
        }

        SetPreviewSlide(item.SlideNumber);
    }

    [RelayCommand(CanExecute = nameof(CanTakeSlide))]
    private async Task TakeSlideAsync()
    {
        if (!CanTakeSlide || SelectedDeck is null)
        {
            return;
        }

        if (!await _navigationLock.WaitAsync(0))
        {
            return;
        }

        IsTakingSlide = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            var targetDeck = SelectedDeck;
            int targetSlide = PreviewTotalSlides > 0
                ? Math.Clamp(PreviewSlideIndex, 1, PreviewTotalSlides)
                : Math.Max(1, PreviewSlideIndex);

            bool isSameActiveDeck =
                _presentationCoordinator.Status != PresentationStatus.Idle &&
                _presentationCoordinator.CurrentPresentationSource is PowerPointSource activePpt &&
                IsSameDeck(activePpt, targetDeck);

            if (isSameActiveDeck)
            {
                bool moved = await _presentationCoordinator.PowerPointGoToSlideAsync(targetSlide);
                if (!moved && !string.IsNullOrWhiteSpace(_presentationCoordinator.LastErrorMessage))
                {
                    ErrorMessage = _presentationCoordinator.LastErrorMessage;
                }
            }
            else
            {
                var targetSource = targetDeck with { CurrentSlideIndex = targetSlide };

                if (_presentationCoordinator.Status == PresentationStatus.Idle ||
                    !_presentationCoordinator.IsOutputWindowOpen)
                {
                    await _presentationCoordinator.StartPresentationAsync(targetSource);
                }
                else
                {
                    await _presentationCoordinator.SwitchPresentationSourceAsync(targetSource);
                }

                if (!string.IsNullOrWhiteSpace(_presentationCoordinator.LastErrorMessage) &&
                    _presentationCoordinator.Status == PresentationStatus.Error)
                {
                    ErrorMessage = _presentationCoordinator.LastErrorMessage;
                }
            }

            SyncLiveState();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to take slide: {ex.Message}";
            SwitchCastDiagnostics.LogException(nameof(PowerPointSlideControlViewModel), nameof(TakeSlideAsync), ex);
        }
        finally
        {
            IsTakingSlide = false;
            _navigationLock.Release();
            TakeSlideCommand.NotifyCanExecuteChanged();
            PreviousLiveCommand.NotifyCanExecuteChanged();
            NextLiveCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand(CanExecute = nameof(CanPreviousLive))]
    private async Task PreviousLiveAsync()
    {
        if (!CanPreviousLive)
        {
            return;
        }

        if (!await _navigationLock.WaitAsync(0))
        {
            return;
        }

        IsNavigatingLive = true;
        ErrorMessage = null;

        try
        {
            await _presentationCoordinator.PowerPointPreviousSlideAsync();
            SyncLiveState();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to navigate to previous live slide: {ex.Message}";
            SwitchCastDiagnostics.LogException(nameof(PowerPointSlideControlViewModel), nameof(PreviousLiveAsync), ex);
        }
        finally
        {
            IsNavigatingLive = false;
            _navigationLock.Release();
            PreviousLiveCommand.NotifyCanExecuteChanged();
            NextLiveCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand(CanExecute = nameof(CanNextLive))]
    private async Task NextLiveAsync()
    {
        if (!CanNextLive)
        {
            return;
        }

        if (!await _navigationLock.WaitAsync(0))
        {
            return;
        }

        IsNavigatingLive = true;
        ErrorMessage = null;

        try
        {
            await _presentationCoordinator.PowerPointNextSlideAsync();
            SyncLiveState();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to navigate to next live slide: {ex.Message}";
            SwitchCastDiagnostics.LogException(nameof(PowerPointSlideControlViewModel), nameof(NextLiveAsync), ex);
        }
        finally
        {
            IsNavigatingLive = false;
            _navigationLock.Release();
            PreviousLiveCommand.NotifyCanExecuteChanged();
            NextLiveCommand.NotifyCanExecuteChanged();
        }
    }

    #endregion

    #region Property Change Hooks & Slide Synchronization

    partial void OnSelectedDeckChanged(PowerPointSource? value)
    {
        RebuildSlidesForSelectedDeck();
        OnPropertyChanged(nameof(DeckModeBadgeText));
        OnPropertyChanged(nameof(DeckInfoSummary));
        OnPropertyChanged(nameof(PreviewTotalSlides));
        OnPropertyChanged(nameof(PreviewSlideCounterText));
        OnPropertyChanged(nameof(PreviewSlideImagePath));
        OnPropertyChanged(nameof(HasPreviewSlideImage));
        OnPropertyChanged(nameof(CanTakeSlide));

        TakeSlideCommand.NotifyCanExecuteChanged();
    }

    partial void OnPreviewSlideIndexChanged(int value)
    {
        UpdatePreviewSlideSelectionMarkers();
        OnPropertyChanged(nameof(PreviewSlideCounterText));
        OnPropertyChanged(nameof(PreviewSlideImagePath));
        OnPropertyChanged(nameof(HasPreviewSlideImage));

        PreviewSlideSelected?.Invoke(this, value);
    }

    partial void OnSelectedSlideItemChanged(PowerPointSlideItem? value)
    {
        if (value is not null && value.SlideNumber != PreviewSlideIndex)
        {
            SetPreviewSlide(value.SlideNumber);
        }
    }

    partial void OnIsTakingSlideChanged(bool value)
    {
        OnPropertyChanged(nameof(CanTakeSlide));
        OnPropertyChanged(nameof(CanPreviousLive));
        OnPropertyChanged(nameof(CanNextLive));
        TakeSlideCommand.NotifyCanExecuteChanged();
        PreviousLiveCommand.NotifyCanExecuteChanged();
        NextLiveCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsNavigatingLiveChanged(bool value)
    {
        OnPropertyChanged(nameof(CanPreviousLive));
        OnPropertyChanged(nameof(CanNextLive));
        PreviousLiveCommand.NotifyCanExecuteChanged();
        NextLiveCommand.NotifyCanExecuteChanged();
    }

    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasError));

    partial void OnStatusMessageChanged(string? value) => OnPropertyChanged(nameof(HasStatus));

    private void SetPreviewSlide(int slideNumber)
    {
        if (PreviewTotalSlides <= 0)
        {
            PreviewSlideIndex = 1;
            return;
        }

        int clamped = Math.Clamp(slideNumber, 1, PreviewTotalSlides);
        if (clamped == PreviewSlideIndex)
        {
            UpdatePreviewSlideSelectionMarkers();
            PreviewSlideSelected?.Invoke(this, clamped);
            return;
        }

        PreviewSlideIndex = clamped;
    }

    private void RebuildSlidesForSelectedDeck()
    {
        Slides.Clear();

        if (SelectedDeck is null)
        {
            PreviewSlideIndex = 1;
            SelectedSlideItem = null;
            return;
        }

        int count = PreviewTotalSlides;
        var paths = SelectedDeck.SlideImagePaths ?? Array.Empty<string>();

        for (int i = 1; i <= count; i++)
        {
            string? path = (i - 1) < paths.Count ? paths[i - 1] : null;
            Slides.Add(new PowerPointSlideItem(i, path));
        }

        int clampedPreview = count > 0 ? Math.Clamp(PreviewSlideIndex, 1, count) : 1;
        if (PreviewSlideIndex != clampedPreview)
        {
            PreviewSlideIndex = clampedPreview;
        }

        UpdatePreviewSlideSelectionMarkers();
        UpdateSlideLiveMarkers();
    }

    private void UpdatePreviewSlideSelectionMarkers()
    {
        PowerPointSlideItem? selected = null;
        foreach (var slide in Slides)
        {
            bool isSelected = slide.SlideNumber == PreviewSlideIndex;
            slide.IsPreviewSelected = isSelected;
            if (isSelected)
            {
                selected = slide;
            }
        }

        if (!ReferenceEquals(SelectedSlideItem, selected))
        {
            SelectedSlideItem = selected;
        }
    }

    private void UpdateSlideLiveMarkers()
    {
        bool isSelectedDeckLive =
            IsPowerPointLiveOnAir &&
            SelectedDeck is not null &&
            LivePowerPointSource is not null &&
            IsSameDeck(SelectedDeck, LivePowerPointSource);

        int liveIndex = isSelectedDeckLive ? LiveSlideIndex : 0;

        foreach (var slide in Slides)
        {
            slide.IsLive = isSelectedDeckLive && slide.SlideNumber == liveIndex;
        }
    }

    private void SyncLiveState()
    {
        OnPropertyChanged(nameof(IsOutputActive));
        OnPropertyChanged(nameof(IsPowerPointLiveOnAir));
        OnPropertyChanged(nameof(IsLiveAnimatedSlideshow));
        OnPropertyChanged(nameof(IsLiveStaticSlideshow));
        OnPropertyChanged(nameof(IsNonPowerPointOnAir));
        OnPropertyChanged(nameof(IsOutputIdle));
        OnPropertyChanged(nameof(ActiveLiveDeck));
        OnPropertyChanged(nameof(LivePowerPointSource));
        OnPropertyChanged(nameof(LiveSlideIndex));
        OnPropertyChanged(nameof(LiveTotalSlides));
        OnPropertyChanged(nameof(LiveSlideCounterText));
        OnPropertyChanged(nameof(LiveStatusBadgeText));
        OnPropertyChanged(nameof(LiveSourceTitle));
        OnPropertyChanged(nameof(LiveStaticSlideImagePath));
        OnPropertyChanged(nameof(HasLiveStaticSlideImage));
        OnPropertyChanged(nameof(LiveCaptureImageSource));
        OnPropertyChanged(nameof(HasLiveCaptureImage));
        OnPropertyChanged(nameof(ShowLiveAnimatedPlaceholder));
        OnPropertyChanged(nameof(CanPreviousLive));
        OnPropertyChanged(nameof(CanNextLive));

        PreviousLiveCommand.NotifyCanExecuteChanged();
        NextLiveCommand.NotifyCanExecuteChanged();
        UpdateSlideLiveMarkers();
    }

    #endregion

    #region Event Subscriptions

    private void SubscribeEvents()
    {
        _presentationStateService.PropertyChanged += OnPresentationStatePropertyChanged;
        _presentationCoordinator.PropertyChanged += OnPresentationCoordinatorPropertyChanged;
        _powerPointService.SlideChanged += OnPowerPointSlideChanged;

        if (_powerPointLiveService is not null)
        {
            _powerPointLiveService.SlidePositionChanged += OnPowerPointLiveSlidePositionChanged;
            _powerPointLiveService.SlideshowEnded += OnPowerPointLiveSlideshowEnded;
        }

        if (_sourcesViewModel is not null)
        {
            _sourcesViewModel.PowerPointSourcesChanged += OnSourcesPowerPointChanged;
        }

        if (_captureCoordinator is not null)
        {
            _captureCoordinator.PropertyChanged += OnCaptureCoordinatorPropertyChanged;
        }
    }

    private void OnPresentationStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IPresentationStateService.SelectedSources)
            or nameof(IPresentationStateService.SelectedSourceCount))
        {
            RunOnUIThread(RefreshDecks);
        }
        else if (e.PropertyName is nameof(IPresentationStateService.ActiveSource)
                 or nameof(IPresentationStateService.Status))
        {
            RunOnUIThread(SyncLiveState);
        }
    }

    private void OnPresentationCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IPresentationCoordinator.CurrentPresentationSource)
            or nameof(IPresentationCoordinator.Status)
            or nameof(IPresentationCoordinator.IsActiveSourcePowerPoint)
            or nameof(IPresentationCoordinator.PowerPointCurrentSlideIndex)
            or nameof(IPresentationCoordinator.PowerPointProgressText)
            or nameof(IPresentationCoordinator.PowerPointSlideImageSource))
        {
            RunOnUIThread(SyncLiveState);
        }
    }

    private void OnPowerPointSlideChanged(object? sender, EventArgs e)
    {
        RunOnUIThread(SyncLiveState);
    }

    private void OnPowerPointLiveSlidePositionChanged(object? sender, EventArgs e)
    {
        RunOnUIThread(SyncLiveState);
    }

    private void OnPowerPointLiveSlideshowEnded(object? sender, EventArgs e)
    {
        RunOnUIThread(() =>
        {
            StatusMessage = "PowerPoint Live slideshow ended.";
            SyncLiveState();
        });
    }

    private void OnSourcesPowerPointChanged(object? sender, EventArgs e)
    {
        RunOnUIThread(RefreshDecks);
    }

    private void OnCaptureCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ICaptureCoordinator.PreviewImageSource) && IsLiveAnimatedSlideshow)
        {
            RunOnUIThread(() =>
            {
                OnPropertyChanged(nameof(LiveCaptureImageSource));
                OnPropertyChanged(nameof(HasLiveCaptureImage));
                OnPropertyChanged(nameof(ShowLiveAnimatedPlaceholder));
            });
        }
    }

    private void RunOnUIThread(Action action)
    {
        if (_disposed)
        {
            return;
        }

        if (_dispatcherQueue is not null)
        {
            if (_dispatcherQueue.HasThreadAccess)
            {
                action();
            }
            else
            {
                _dispatcherQueue.TryEnqueue(() => action());
            }
            return;
        }

        if (_dispatcher is not null)
        {
            if (_dispatcher.HasThreadAccess)
            {
                action();
            }
            else
            {
                _dispatcher.TryEnqueue(action);
            }
        }
    }

    #endregion

    private static bool HasSameDeckStructure(PowerPointSource? left, PowerPointSource? right)
    {
        if (!IsSameDeck(left, right) || left is null || right is null)
        {
            return false;
        }

        return string.Equals(left.Title, right.Title, StringComparison.Ordinal) &&
               left.SlideCount == right.SlideCount &&
               (left.SlideImagePaths?.Count ?? 0) == (right.SlideImagePaths?.Count ?? 0) &&
               left.IsAvailable == right.IsAvailable &&
               left.IsLiveSlideshow == right.IsLiveSlideshow;
    }

    private static bool IsSameDeck(PowerPointSource? left, PowerPointSource? right)
    {
        if (left is null || right is null)
        {
            return false;
        }

        if (string.Equals(left.Id, right.Id, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(left.FilePath) &&
               !string.IsNullOrWhiteSpace(right.FilePath) &&
               string.Equals(left.FilePath, right.FilePath, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _presentationStateService.PropertyChanged -= OnPresentationStatePropertyChanged;
        _presentationCoordinator.PropertyChanged -= OnPresentationCoordinatorPropertyChanged;
        _powerPointService.SlideChanged -= OnPowerPointSlideChanged;

        if (_powerPointLiveService is not null)
        {
            _powerPointLiveService.SlidePositionChanged -= OnPowerPointLiveSlidePositionChanged;
            _powerPointLiveService.SlideshowEnded -= OnPowerPointLiveSlideshowEnded;
        }

        if (_sourcesViewModel is not null)
        {
            _sourcesViewModel.PowerPointSourcesChanged -= OnSourcesPowerPointChanged;
        }

        if (_captureCoordinator is not null)
        {
            _captureCoordinator.PropertyChanged -= OnCaptureCoordinatorPropertyChanged;
        }

        _navigationLock.Dispose();
    }
}
