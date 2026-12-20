using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using SwitchCast.Models;
using SwitchCast.Services;
using SwitchCast.Services.Capture;
using SwitchCast.Services.Media;
using Windows.Graphics.Imaging;

namespace SwitchCast.ViewModels;

/// <summary>
/// ViewModel managing presentation source discovery, search filtering, category tabs (Windows, Displays, Media Files), and selection state.
/// </summary>
public partial class SourcesViewModel : ObservableObject, IDisposable
{
    private readonly IPresentationStateService _presentationStateService;
    private readonly IWindowDiscoveryService _windowDiscoveryService;
    private readonly IMonitorDiscoveryService _monitorDiscoveryService;
    private readonly IWindowIconService? _windowIconService;
    private readonly IMediaDiscoveryService _mediaDiscoveryService;
    private readonly IMediaPickerService _mediaPickerService;
    private readonly Services.PowerPoint.IPowerPointPresentationService? _powerPointService;
    private readonly Services.Camera.ICameraDiscoveryService? _cameraDiscoveryService;
    private readonly IApplicationSettingsService? _settingsService;
    private readonly IPresentationCoordinator? _presentationCoordinator;
    private readonly IWin32DiagnosticCaptureService? _diagnosticCaptureService;
    private Microsoft.UI.Dispatching.DispatcherQueue? _dispatcherQueue;
    private IUIThreadDispatcher? _dispatcher;
    private CancellationTokenSource? _thumbnailRefreshCts;
    private CancellationTokenSource? _thumbnailLoopCts;
    private bool _isPageVisible;
    private bool _disposed;

    private readonly List<SelectableSourceItem> _allWindows = [];
    private readonly List<SelectableSourceItem> _allDisplays = [];
    private readonly List<SelectableSourceItem> _allMedia = [];
    private readonly List<SelectableSourceItem> _allPowerPoint = [];
    private readonly List<SelectableSourceItem> _allCameras = [];
    private bool _isSyncingSelection;

    [ObservableProperty]
    private int _selectedCategoryIndex = 1; // 0 = All Sources, 1 = Application Windows, 2 = Displays, 3 = Media Files, 4 = PowerPoint, 5 = Cameras

    [ObservableProperty]
    private SourceCategoryOption? _selectedCategoryOption;

    public ObservableCollection<SourceCategoryOption> CategoryOptions { get; }

    [ObservableProperty]
    private bool _showQueuedOnly;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _hasImportNotice;

    [ObservableProperty]
    private string _importNoticeMessage = string.Empty;

    private Action? _viewImportedAction;

    [ObservableProperty]
    private string _windowCategoryHeader = "Application Windows (0)";

    [ObservableProperty]
    private string _displayCategoryHeader = "Displays & Monitors (0)";

    [ObservableProperty]
    private string _mediaCategoryHeader = "Media Files (0)";

    [ObservableProperty]
    private string _powerPointCategoryHeader = "PowerPoint (0)";

    [ObservableProperty]
    private string _cameraCategoryHeader = "Cameras (0)";

    [ObservableProperty]
    private SourceRackItem? _selectedRackItem;

    [ObservableProperty]
    private bool _isActivatingSource;

    [ObservableProperty]
    private int _sourceRackColumns = 3;

    [ObservableProperty]
    private double _rackCardWidth = 240;

    [ObservableProperty]
    private double _rackCardThumbnailHeight = 126;

    private double _lastRackAvailableWidth = 800;

    public ObservableCollection<SourceRackItem> QueuedRackItems { get; } = [];

    private readonly Dictionary<string, string> _customLabels = new(StringComparer.OrdinalIgnoreCase);

    public SourcesViewModel(
        IPresentationStateService presentationStateService,
        IWindowDiscoveryService windowDiscoveryService,
        IMonitorDiscoveryService monitorDiscoveryService,
        IWindowIconService? windowIconService = null,
        IMediaDiscoveryService? mediaDiscoveryService = null,
        IMediaPickerService? mediaPickerService = null,
        IApplicationSettingsService? settingsService = null,
        Services.PowerPoint.IPowerPointPresentationService? powerPointService = null,
        Services.Camera.ICameraDiscoveryService? cameraDiscoveryService = null,
        IPresentationCoordinator? presentationCoordinator = null,
        IWin32DiagnosticCaptureService? diagnosticCaptureService = null)
    {
        _presentationStateService = presentationStateService ?? throw new ArgumentNullException(nameof(presentationStateService));
        _windowDiscoveryService = windowDiscoveryService ?? throw new ArgumentNullException(nameof(windowDiscoveryService));
        _monitorDiscoveryService = monitorDiscoveryService ?? throw new ArgumentNullException(nameof(monitorDiscoveryService));
        _windowIconService = windowIconService;
        _mediaDiscoveryService = mediaDiscoveryService ?? new MediaDiscoveryService();
        _mediaPickerService = mediaPickerService ?? new Win32MediaPickerService();
        _powerPointService = powerPointService;
        _cameraDiscoveryService = cameraDiscoveryService;
        _settingsService = settingsService;
        _presentationCoordinator = presentationCoordinator;
        _diagnosticCaptureService = diagnosticCaptureService;
        if (_settingsService?.CurrentSettings is { } settings)
        {
            _sourceRackColumns = Math.Clamp(settings.SourceRackColumns, 2, 6);
        }
        _dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _dispatcher = UIThreadDispatcherProvider.Resolve(null);

        CategoryOptions =
        [
            new SourceCategoryOption(0, "All Sources", 0),
            new SourceCategoryOption(1, "Application Windows", 0),
            new SourceCategoryOption(2, "Displays & Monitors", 0),
            new SourceCategoryOption(3, "Media Files", 0),
            new SourceCategoryOption(4, "PowerPoint", 0),
            new SourceCategoryOption(5, "Cameras", 0)
        ];
        _selectedCategoryOption = CategoryOptions[1];

        DisplayedSources = [];
        _presentationStateService.PropertyChanged += OnPresentationStatePropertyChanged;
        if (_presentationCoordinator is not null)
        {
            _presentationCoordinator.PropertyChanged += OnPresentationCoordinatorPropertyChanged;
        }

        SyncQueuedRackItems();
    }

    public void SetDispatcherQueue(Microsoft.UI.Dispatching.DispatcherQueue? dispatcherQueue)
    {
        _dispatcherQueue = dispatcherQueue;
        _dispatcher = dispatcherQueue is not null ? new DispatcherQueueAdapter(dispatcherQueue) : null;
    }

    public void SetUIThreadDispatcher(IUIThreadDispatcher? dispatcher)
    {
        _dispatcher = dispatcher;
    }

    private void RunOnUIThread(Action action)
    {
        if (_disposed) return;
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
        }
        else
        {
            action();
        }
    }

    public ObservableCollection<SelectableSourceItem> DisplayedSources { get; }

    public int SelectedSourceCount => _presentationStateService.SelectedSourceCount;

    public bool HasSelectedSources => SelectedSourceCount > 0;

    public string QueueSummaryText => SelectedSourceCount == 1 ? "1 source queued" : $"{SelectedSourceCount} sources queued";

    public bool HasDiscoveredSources => DisplayedSources.Count > 0;

    public bool IsEmpty => !IsRefreshing && DisplayedSources.Count == 0;

    public bool IsAllSourcesCategorySelected => SelectedCategoryIndex == 0;

    public bool IsWindowsCategorySelected => SelectedCategoryIndex == 1;

    public bool IsDisplaysCategorySelected => SelectedCategoryIndex == 2;

    public bool IsMediaCategorySelected => SelectedCategoryIndex == 3;

    public bool IsPowerPointCategorySelected => SelectedCategoryIndex == 4;

    public bool IsCameraCategorySelected => SelectedCategoryIndex == 5;

    public bool IsSearchQueryNotEmpty => !string.IsNullOrWhiteSpace(SearchQuery);

    public bool HasSearchFeedback => IsSearchQueryNotEmpty && HasDiscoveredSources;

    public string SearchFeedbackText => DisplayedSources.Count == 1 ? "1 result" : $"{DisplayedSources.Count} results";

    public int TotalSourcesCount => _allWindows.Count + _allDisplays.Count + _allMedia.Count + _allPowerPoint.Count + _allCameras.Count;

    /// <summary>
    /// Snapshot of all imported PowerPoint presentation sources.
    /// </summary>
    public IReadOnlyList<PowerPointSource> ImportedPowerPointSources =>
        _allPowerPoint.Select(item => item.Source).OfType<PowerPointSource>().ToList();

    /// <summary>
    /// Raised when the imported PowerPoint sources collection changes.
    /// </summary>
    public event EventHandler? PowerPointSourcesChanged;

    public IReadOnlyList<string> CategoryDisplayOptions =>
        CategoryOptions.Select(c => c.DisplayText).ToList();

    public string EmptyStateTitle
    {
        get
        {
            if (IsSearchQueryNotEmpty)
            {
                return "No matching sources";
            }
            if (ShowQueuedOnly)
            {
                return "No queued sources";
            }
            return SelectedCategoryIndex switch
            {
                0 => "No Presentation Sources Found",
                1 => "No matching application windows",
                2 => "No Displays Detected",
                3 => "No Media Files Imported",
                4 => "No PowerPoint files imported",
                _ => "No cameras detected"
            };
        }
    }

    public string EmptyStateSubtitle
    {
        get
        {
            if (IsSearchQueryNotEmpty)
            {
                return "Try another search term or change the category.";
            }
            if (ShowQueuedOnly)
            {
                return "No sources are currently queued in this category. Check the Queue box on any source to include it.";
            }
            return SelectedCategoryIndex switch
            {
                0 => "No presentation sources discovered. Click Refresh or import files.",
                1 => "No running desktop application windows are currently visible. Launch an application and click Refresh.",
                2 => "No display monitors detected on this system. Click Refresh to scan again.",
                3 => "Import local images and videos to present them directly without third-party applications. Click 'Add Media'.",
                4 => "Import PowerPoint decks (.pptx) to present slides directly or launch live slideshows. Click 'Import PowerPoint'.",
                _ => "No webcam or USB video capture devices detected. Connect a camera and click Refresh."
            };
        }
    }

    [RelayCommand]
    public void ViewImportedSource()
    {
        _viewImportedAction?.Invoke();
        _viewImportedAction = null;
        HasImportNotice = false;
    }

    [RelayCommand]
    public void DismissImportNotice()
    {
        HasImportNotice = false;
        _viewImportedAction = null;
    }

    [RelayCommand]
    public async Task RefreshSourcesAsync()
    {
        if (IsRefreshing)
        {
            return;
        }

        IsRefreshing = true;
        HasError = false;
        ErrorMessage = string.Empty;
        OnPropertyChanged(nameof(IsEmpty));

        try
        {
            var windowsTask = _windowDiscoveryService.EnumerateWindowsAsync();
            var monitorsTask = _monitorDiscoveryService.EnumerateMonitorsAsync();
            var camerasTask = _cameraDiscoveryService is not null
                ? _cameraDiscoveryService.EnumerateCamerasAsync()
                : Task.FromResult<IReadOnlyList<CameraSource>>([]);

            await Task.WhenAll(windowsTask, monitorsTask, camerasTask).ConfigureAwait(true);

            var discoveredWindows = await windowsTask.ConfigureAwait(true);
            var discoveredMonitors = await monitorsTask.ConfigureAwait(true);
            var discoveredCameras = await camerasTask.ConfigureAwait(true);

            // Load persisted media files if not yet loaded
            if (_allMedia.Count == 0 && _settingsService?.CurrentSettings.ImportedMediaPaths is { Count: > 0 } paths)
            {
                var persistedMedia = await _mediaDiscoveryService.LoadPersistedMediaAsync(paths).ConfigureAwait(true);
                _allMedia.Clear();
                foreach (var media in persistedMedia)
                {
                    var isSelected = _presentationStateService.IsSourceSelected(media.Id);
                    _allMedia.Add(new SelectableSourceItem(media, isSelected, OnItemSelectionChanged));
                }
            }
            else
            {
                // Reconcile existing media availability
                for (int i = 0; i < _allMedia.Count; i++)
                {
                    var item = _allMedia[i];
                    if (item.Source is MediaFileSource mfs)
                    {
                        bool exists = File.Exists(mfs.FilePath);
                        item.IsAvailable = exists;
                    }
                }
            }

            // Load persisted PowerPoint presentations if not yet loaded
            if (_allPowerPoint.Count == 0 && _settingsService?.CurrentSettings.ImportedPowerPointPaths is { Count: > 0 } pptPaths)
            {
                foreach (var path in pptPaths)
                {
                    if (string.IsNullOrWhiteSpace(path))
                    {
                        continue;
                    }

                    PowerPointSource pptSource;
                    if (File.Exists(path))
                    {
                        if (_powerPointService is not null)
                        {
                            try
                            {
                                pptSource = await _powerPointService.ImportPresentationAsync(path).ConfigureAwait(true);
                            }
                            catch
                            {
                                pptSource = new PowerPointSource(path) { IsAvailable = true };
                            }
                        }
                        else
                        {
                            pptSource = new PowerPointSource(path) { IsAvailable = true };
                        }
                    }
                    else
                    {
                        pptSource = new PowerPointSource(path) { IsAvailable = false };
                    }

                    var isSelected = _presentationStateService.IsSourceSelected(pptSource.Id);
                    var item = new SelectableSourceItem(pptSource, isSelected, OnItemSelectionChanged)
                    {
                        IsAvailable = pptSource.IsAvailable
                    };
                    _allPowerPoint.Add(item);
                }
            }
            else
            {
                // Reconcile existing PowerPoint availability without deleting imported library entries
                for (int i = 0; i < _allPowerPoint.Count; i++)
                {
                    var item = _allPowerPoint[i];
                    if (item.Source is PowerPointSource ppt)
                    {
                        item.IsAvailable = File.Exists(ppt.FilePath);
                    }
                }
            }

            var activeIds = new HashSet<string>(
                discoveredWindows.Select(w => w.Id)
                .Concat(discoveredMonitors.Select(m => m.Id))
                .Concat(_allMedia.Where(m => m.IsAvailable).Select(m => m.Id))
                .Concat(_allPowerPoint.Where(p => p.IsAvailable).Select(p => p.Id))
                .Concat(discoveredCameras.Select(c => c.Id)));

            _presentationStateService.ReconcileAvailability(activeIds);

            _allWindows.Clear();
            foreach (var win in discoveredWindows)
            {
                var isSelected = _presentationStateService.IsSourceSelected(win.Id);
                _allWindows.Add(new SelectableSourceItem(win, isSelected, OnItemSelectionChanged));
            }

            _allDisplays.Clear();
            foreach (var mon in discoveredMonitors)
            {
                var isSelected = _presentationStateService.IsSourceSelected(mon.Id);
                _allDisplays.Add(new SelectableSourceItem(mon, isSelected, OnItemSelectionChanged));
            }

            _allCameras.Clear();
            foreach (var cam in discoveredCameras)
            {
                var isSelected = _presentationStateService.IsSourceSelected(cam.Id);
                _allCameras.Add(new SelectableSourceItem(cam, isSelected, OnItemSelectionChanged));
            }

            UpdateCategoryHeaders();
            ApplyFilter();

            // Asynchronously resolve icons for windows without blocking UI responsiveness
            _ = LoadIconsAsync(_allWindows);
        }
        catch (Exception ex)
        {
            HasError = true;
            ErrorMessage = $"Discovery error: {ex.Message}";
        }
        finally
        {
            IsRefreshing = false;
            OnPropertyChanged(nameof(HasDiscoveredSources));
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(EmptyStateTitle));
            OnPropertyChanged(nameof(EmptyStateSubtitle));
        }
    }

    [RelayCommand]
    public async Task AddMediaAsync()
    {
        try
        {
            var pickedPaths = await _mediaPickerService.PickMediaFilesAsync().ConfigureAwait(true);
            if (pickedPaths.Count == 0)
            {
                return;
            }

            var existingPaths = new HashSet<string>(
                _allMedia.Select(m => (m.Source as MediaFileSource)?.FilePath ?? string.Empty),
                StringComparer.OrdinalIgnoreCase);

            bool addedAny = false;
            SelectableSourceItem? lastAddedItem = null;

            foreach (var path in pickedPaths)
            {
                if (string.IsNullOrWhiteSpace(path) || existingPaths.Contains(path))
                {
                    continue;
                }

                var mediaSource = await _mediaDiscoveryService.CreateMediaSourceFromFileAsync(path).ConfigureAwait(true);
                if (mediaSource is not null)
                {
                    var isSelected = _presentationStateService.IsSourceSelected(mediaSource.Id);
                    var item = new SelectableSourceItem(mediaSource, isSelected, OnItemSelectionChanged);
                    _allMedia.Add(item);
                    existingPaths.Add(path);
                    lastAddedItem = item;
                    addedAny = true;
                }
            }

            if (addedAny)
            {
                if (_settingsService is not null)
                {
                    _settingsService.CurrentSettings.ImportedMediaPaths = _allMedia
                        .Select(m => (m.Source as MediaFileSource)?.FilePath)
                        .Where(p => !string.IsNullOrEmpty(p))
                        .Select(p => p!)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    await _settingsService.SaveSettingsAsync().ConfigureAwait(true);
                }

                UpdateCategoryHeaders();
                ApplyFilter();

                // Provide feedback if active category or filters exclude the imported item
                if (lastAddedItem != null && !IsItemVisibleUnderFilter(lastAddedItem, 3))
                {
                    var fileName = Path.GetFileName((lastAddedItem.Source as MediaFileSource)?.FilePath ?? lastAddedItem.Title);
                    ImportNoticeMessage = $"{fileName} imported successfully";
                    _viewImportedAction = () =>
                    {
                        SelectedCategoryIndex = 3;
                        ShowQueuedOnly = false;
                        if (!string.IsNullOrWhiteSpace(SearchQuery) && !MatchesSearch(lastAddedItem, SearchQuery))
                        {
                            SearchQuery = string.Empty;
                        }
                    };
                    HasImportNotice = true;
                }
                else
                {
                    HasImportNotice = false;
                }
            }
        }
        catch (Exception ex)
        {
            HasError = true;
            ErrorMessage = $"Failed to add media: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task RemoveMediaAsync(SelectableSourceItem? item)
    {
        if (item is null || item.Source is not MediaFileSource mediaSource)
        {
            return;
        }

        try
        {
            _allMedia.Remove(item);
            _presentationStateService.RemoveSelectedSource(item.Id);

            if (_settingsService is not null)
            {
                _settingsService.CurrentSettings.ImportedMediaPaths = _allMedia
                    .Select(m => (m.Source as MediaFileSource)?.FilePath)
                    .Where(p => !string.IsNullOrEmpty(p))
                    .Select(p => p!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                await _settingsService.SaveSettingsAsync().ConfigureAwait(true);
            }

            UpdateCategoryHeaders();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            HasError = true;
            ErrorMessage = $"Failed to remove media: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task AddPowerPointAsync()
    {
        try
        {
            var pickedPaths = await _mediaPickerService.PickPowerPointFilesAsync().ConfigureAwait(true);
            if (pickedPaths.Count == 0)
            {
                return;
            }

            var existingPaths = new HashSet<string>(
                _allPowerPoint.Select(p => (p.Source as PowerPointSource)?.FilePath ?? string.Empty),
                StringComparer.OrdinalIgnoreCase);

            bool addedAny = false;
            SelectableSourceItem? lastAddedItem = null;

            foreach (var path in pickedPaths)
            {
                if (string.IsNullOrWhiteSpace(path) || existingPaths.Contains(path) || !File.Exists(path))
                {
                    continue;
                }

                PowerPointSource pptSource;
                if (_powerPointService is not null)
                {
                    pptSource = await _powerPointService.ImportPresentationAsync(path).ConfigureAwait(true);
                }
                else
                {
                    pptSource = new PowerPointSource(path);
                }

                var isSelected = _presentationStateService.IsSourceSelected(pptSource.Id);
                var item = new SelectableSourceItem(pptSource, isSelected, OnItemSelectionChanged);
                _allPowerPoint.Add(item);
                existingPaths.Add(path);
                lastAddedItem = item;
                addedAny = true;
            }

            if (addedAny)
            {
                if (_settingsService is not null)
                {
                    _settingsService.CurrentSettings.ImportedPowerPointPaths = _allPowerPoint
                        .Select(p => (p.Source as PowerPointSource)?.FilePath)
                        .Where(p => !string.IsNullOrEmpty(p))
                        .Select(p => p!)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    await _settingsService.SaveSettingsAsync().ConfigureAwait(true);
                }

                UpdateCategoryHeaders();
                ApplyFilter();

                // Provide feedback if active category or filters exclude the imported item
                if (lastAddedItem != null && !IsItemVisibleUnderFilter(lastAddedItem, 4))
                {
                    var fileName = Path.GetFileName((lastAddedItem.Source as PowerPointSource)?.FilePath ?? lastAddedItem.Title);
                    ImportNoticeMessage = $"{fileName} imported successfully";
                    _viewImportedAction = () =>
                    {
                        SelectedCategoryIndex = 4;
                        ShowQueuedOnly = false;
                        if (!string.IsNullOrWhiteSpace(SearchQuery) && !MatchesSearch(lastAddedItem, SearchQuery))
                        {
                            SearchQuery = string.Empty;
                        }
                    };
                    HasImportNotice = true;
                }
                else
                {
                    HasImportNotice = false;
                }
            }
        }
        catch (Exception ex)
        {
            HasError = true;
            ErrorMessage = $"Failed to import PowerPoint: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task RemovePowerPointAsync(SelectableSourceItem? item)
    {
        if (item is null || item.Source is not PowerPointSource ppt)
        {
            return;
        }

        try
        {
            _allPowerPoint.Remove(item);
            _presentationStateService.RemoveSelectedSource(item.Id);

            if (_settingsService is not null)
            {
                _settingsService.CurrentSettings.ImportedPowerPointPaths = _allPowerPoint
                    .Select(p => (p.Source as PowerPointSource)?.FilePath)
                    .Where(p => !string.IsNullOrEmpty(p))
                    .Select(p => p!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                await _settingsService.SaveSettingsAsync().ConfigureAwait(true);
            }

            UpdateCategoryHeaders();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            HasError = true;
            ErrorMessage = $"Failed to remove PowerPoint presentation: {ex.Message}";
        }
    }

    public void RemovePowerPoint(SelectableSourceItem? item)
    {
        _ = RemovePowerPointAsync(item);
    }

    private void UpdateCategoryHeaders()
    {
        CategoryOptions[0].UpdateCount(TotalSourcesCount);
        CategoryOptions[1].UpdateCount(_allWindows.Count);
        CategoryOptions[2].UpdateCount(_allDisplays.Count);
        CategoryOptions[3].UpdateCount(_allMedia.Count);
        CategoryOptions[4].UpdateCount(_allPowerPoint.Count);
        CategoryOptions[5].UpdateCount(_allCameras.Count);

        WindowCategoryHeader = CategoryOptions[1].DisplayText;
        DisplayCategoryHeader = CategoryOptions[2].DisplayText;
        MediaCategoryHeader = CategoryOptions[3].DisplayText;
        PowerPointCategoryHeader = CategoryOptions[4].DisplayText;
        CameraCategoryHeader = CategoryOptions[5].DisplayText;
        PowerPointSourcesChanged?.Invoke(this, EventArgs.Empty);

        OnPropertyChanged(nameof(TotalSourcesCount));
        OnPropertyChanged(nameof(CategoryDisplayOptions));
    }

    private async Task LoadIconsAsync(IEnumerable<SelectableSourceItem> items)
    {
        if (_windowIconService is null)
        {
            return;
        }

        var windowItems = items.Where(i => i.Source is WindowSource).ToList();
        if (windowItems.Count == 0)
        {
            return;
        }

        var dispatcher = _dispatcherQueue ?? Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        using var semaphore = new SemaphoreSlim(8);
        var tasks = windowItems.Select(async item =>
        {
            if (item.Source is WindowSource winSource)
            {
                await semaphore.WaitAsync().ConfigureAwait(false);
                try
                {
                    var icon = await _windowIconService.GetIconForSourceAsync(winSource).ConfigureAwait(false);
                    if (icon is not null)
                    {
                        if (dispatcher is not null && !dispatcher.HasThreadAccess)
                        {
                            dispatcher.TryEnqueue(() =>
                            {
                                item.IconSource = icon;
                            });
                        }
                        else
                        {
                            item.IconSource = icon;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[SourcesViewModel] Error loading icon for {winSource.Title}: {ex.Message}");
                }
                finally
                {
                    semaphore.Release();
                }
            }
        });

        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchQuery = string.Empty;
    }

    partial void OnSelectedCategoryIndexChanged(int value)
    {
        if (value < 0 || value >= CategoryOptions.Count)
        {
            value = 1;
            SelectedCategoryIndex = 1;
            return;
        }

        if (SelectedCategoryOption != CategoryOptions[value])
        {
            SelectedCategoryOption = CategoryOptions[value];
        }

        OnPropertyChanged(nameof(IsAllSourcesCategorySelected));
        OnPropertyChanged(nameof(IsWindowsCategorySelected));
        OnPropertyChanged(nameof(IsDisplaysCategorySelected));
        OnPropertyChanged(nameof(IsMediaCategorySelected));
        OnPropertyChanged(nameof(IsPowerPointCategorySelected));
        OnPropertyChanged(nameof(IsCameraCategorySelected));
        ApplyFilter();
    }

    partial void OnSelectedCategoryOptionChanged(SourceCategoryOption? value)
    {
        if (value is not null && SelectedCategoryIndex != value.CategoryIndex)
        {
            SelectedCategoryIndex = value.CategoryIndex;
        }
    }

    partial void OnShowQueuedOnlyChanged(bool value)
    {
        ApplyFilter();
    }

    partial void OnSearchQueryChanged(string value)
    {
        OnPropertyChanged(nameof(IsSearchQueryNotEmpty));
        ApplyFilter();
    }

    private static bool MatchesSearch(SelectableSourceItem item, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        if (item.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (item.Source is WindowSource w)
        {
            if (w.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase)) return true;
            if (!string.IsNullOrEmpty(w.ProcessPath) && w.ProcessPath.Contains(query, StringComparison.OrdinalIgnoreCase)) return true;
        }
        else if (item.Source is MediaFileSource m)
        {
            if (m.FilePath.Contains(query, StringComparison.OrdinalIgnoreCase)) return true;
        }
        else if (item.Source is PowerPointSource p)
        {
            if (p.FilePath.Contains(query, StringComparison.OrdinalIgnoreCase)) return true;
        }
        else if (item.Source is MonitorSource mon)
        {
            if (mon.DeviceName.Contains(query, StringComparison.OrdinalIgnoreCase)) return true;
        }
        else if (item.Source is CameraSource cam)
        {
            if (cam.DeviceId.Contains(query, StringComparison.OrdinalIgnoreCase)) return true;
        }

        return false;
    }

    private bool IsItemVisibleUnderFilter(SelectableSourceItem item, int targetCategoryIndex)
    {
        if (SelectedCategoryIndex != 0 && SelectedCategoryIndex != targetCategoryIndex)
        {
            return false;
        }

        if (ShowQueuedOnly && !_presentationStateService.IsSourceSelected(item.Id))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(SearchQuery) && !MatchesSearch(item, SearchQuery))
        {
            return false;
        }

        return true;
    }

    private void ApplyFilter()
    {
        RunOnUIThread(() =>
        {
            DisplayedSources.Clear();

            IEnumerable<SelectableSourceItem> sourceList = SelectedCategoryIndex switch
            {
                0 => _allWindows.Concat(_allDisplays).Concat(_allMedia).Concat(_allPowerPoint).Concat(_allCameras),
                1 => _allWindows,
                2 => _allDisplays,
                3 => _allMedia,
                4 => _allPowerPoint,
                5 => _allCameras,
                _ => _allWindows
            };

            if (ShowQueuedOnly)
            {
                sourceList = sourceList.Where(item => _presentationStateService.IsSourceSelected(item.Id));
            }

            var query = SearchQuery?.Trim() ?? string.Empty;

            var filtered = string.IsNullOrEmpty(query)
                ? sourceList
                : sourceList.Where(item => MatchesSearch(item, query));

            _isSyncingSelection = true;
            try
            {
                foreach (var item in filtered)
                {
                    // Sync selection state with authoritative state service
                    item.IsSelected = _presentationStateService.IsSourceSelected(item.Id);
                    DisplayedSources.Add(item);
                }
            }
            finally
            {
                _isSyncingSelection = false;
            }

            OnPropertyChanged(nameof(HasDiscoveredSources));
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(EmptyStateTitle));
            OnPropertyChanged(nameof(EmptyStateSubtitle));
            OnPropertyChanged(nameof(HasSearchFeedback));
            OnPropertyChanged(nameof(SearchFeedbackText));
            OnPropertyChanged(nameof(QueueSummaryText));
        });
    }

    private void OnItemSelectionChanged(SelectableSourceItem item, bool isSelected)
    {
        if (_isSyncingSelection)
        {
            return;
        }

        if (isSelected)
        {
            _presentationStateService.AddSelectedSource(item.Source);
        }
        else
        {
            _presentationStateService.RemoveSelectedSource(item.Id);
        }

        OnPropertyChanged(nameof(QueueSummaryText));

        if (ShowQueuedOnly)
        {
            ApplyFilter();
        }
    }

    private void OnPresentationStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IPresentationStateService.SelectedSourceCount) ||
            e.PropertyName == nameof(IPresentationStateService.SelectedSources))
        {
            RunOnUIThread(() =>
            {
                OnPropertyChanged(nameof(SelectedSourceCount));
                OnPropertyChanged(nameof(HasSelectedSources));
                OnPropertyChanged(nameof(QueueSummaryText));

                _isSyncingSelection = true;
                try
                {
                    // Sync item selection states across all discovered collections so switching tabs shows accurate state
                    foreach (var item in _allWindows.Concat(_allDisplays).Concat(_allMedia).Concat(_allPowerPoint).Concat(_allCameras))
                    {
                        var isSelected = _presentationStateService.IsSourceSelected(item.Id);
                        if (item.IsSelected != isSelected)
                        {
                            item.IsSelected = isSelected;
                        }
                    }
                }
                finally
                {
                    _isSyncingSelection = false;
                }

                if (ShowQueuedOnly)
                {
                    ApplyFilter();
                }

                SyncQueuedRackItems();
            });
        }
        else if (e.PropertyName == nameof(IPresentationStateService.ActiveSource) ||
                 e.PropertyName == nameof(IPresentationStateService.Status))
        {
            RunOnUIThread(UpdateRackLiveStates);
        }
    }

    private void OnPresentationCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IPresentationCoordinator.CurrentPresentationSource)
            or nameof(IPresentationCoordinator.Status))
        {
            RunOnUIThread(UpdateRackLiveStates);
        }
    }

    #region vMix-Inspired Source Rack Operations

    public bool HasQueuedRackItems => QueuedRackItems.Count > 0;

    public bool HasNoQueuedRackItems => QueuedRackItems.Count == 0;

    public string QueuedCountBadgeText =>
        $"{QueuedRackItems.Count} {(QueuedRackItems.Count == 1 ? "Input" : "Inputs")} Queued";

    public int EffectiveRackColumns
    {
        get
        {
            const double minCardWidth = 120.0;
            const double spacing = 12.0;
            double usable = Math.Max(minCardWidth, _lastRackAvailableWidth - 20.0);
            int maxByWidth = Math.Max(1, (int)Math.Floor(usable / (minCardWidth + spacing)));
            return Math.Clamp(SourceRackColumns, 1, Math.Min(6, maxByWidth));
        }
    }

    public string RackDensityText => $"{EffectiveRackColumns} per row";

    public bool CanDecreaseRackDensity => SourceRackColumns > 2;

    public bool CanIncreaseRackDensity => SourceRackColumns < 6;

    public void UpdateRackLayoutForWidth(double availableWidth)
    {
        if (availableWidth <= 0)
        {
            return;
        }

        _lastRackAvailableWidth = availableWidth;
        RecalculateRackCardDimensions();
    }

    private void RecalculateRackCardDimensions()
    {
        const double spacing = 12.0;
        const double minCardWidth = 120.0;
        int cols = EffectiveRackColumns;
        // Subtract space for vertical scrollbar / padding (20 DIP) and all N card right-margins (cols * 12)
        double usable = Math.Max(minCardWidth, _lastRackAvailableWidth - 20.0);
        double cardW = Math.Floor((usable - (cols * spacing)) / cols);
        cardW = Math.Max(minCardWidth, cardW);
        double thumbW = Math.Max(104.0, cardW - 16.0);
        double thumbH = Math.Round(thumbW * 9.0 / 16.0);

        RackCardWidth = cardW;
        RackCardThumbnailHeight = thumbH;
        foreach (var item in QueuedRackItems)
        {
            item.CardWidth = cardW;
            item.ThumbnailHeight = thumbH;
        }
        OnPropertyChanged(nameof(EffectiveRackColumns));
        OnPropertyChanged(nameof(RackDensityText));
    }

    partial void OnSourceRackColumnsChanged(int value)
    {
        int clamped = Math.Clamp(value, 2, 6);
        if (clamped != value)
        {
            SourceRackColumns = clamped;
            return;
        }

        if (_settingsService?.CurrentSettings is not null)
        {
            _settingsService.CurrentSettings.SourceRackColumns = clamped;
            _ = _settingsService.SaveSettingsAsync();
        }

        RecalculateRackCardDimensions();
        OnPropertyChanged(nameof(CanDecreaseRackDensity));
        OnPropertyChanged(nameof(CanIncreaseRackDensity));
        DecreaseRackDensityCommand.NotifyCanExecuteChanged();
        IncreaseRackDensityCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanDecreaseRackDensity))]
    private void DecreaseRackDensity()
    {
        if (SourceRackColumns > 2)
        {
            SourceRackColumns--;
        }
    }

    [RelayCommand(CanExecute = nameof(CanIncreaseRackDensity))]
    private void IncreaseRackDensity()
    {
        if (SourceRackColumns < 6)
        {
            SourceRackColumns++;
        }
    }

    public bool HasSelectedRackItem => SelectedRackItem is not null;

    public bool CanActivateSelectedRackItem =>
        SelectedRackItem is not null && SelectedRackItem.CanActivate && !IsActivatingSource;

    public bool CanRefreshSelectedRackItem =>
        SelectedRackItem is not null && SelectedRackItem.CanRefreshThumbnail;

    public void SetPageVisibility(bool isVisible)
    {
        _isPageVisible = isVisible;
        if (!isVisible)
        {
            _thumbnailLoopCts?.Cancel();
            _thumbnailRefreshCts?.Cancel();
        }
        else
        {
            StartPeriodicThumbnailRefreshLoop();
        }
    }

    private void StartPeriodicThumbnailRefreshLoop()
    {
        _thumbnailLoopCts?.Cancel();
        _thumbnailLoopCts?.Dispose();
        _thumbnailLoopCts = new CancellationTokenSource();
        var ct = _thumbnailLoopCts.Token;

        _ = Task.Run(async () =>
        {
            await RefreshRackThumbnailsAsync().ConfigureAwait(false);

            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(750));
            try
            {
                while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
                {
                    if (!_isPageVisible || _disposed)
                    {
                        break;
                    }

                    // Only refresh live window snapshots periodically; static images/PPT stay cached
                    var windowItems = QueuedRackItems.Where(i => i.IsAvailable && i.Source is WindowSource).ToList();
                    foreach (var winItem in windowItems)
                    {
                        if (ct.IsCancellationRequested || !_isPageVisible)
                        {
                            break;
                        }

                        await RefreshSingleRackThumbnailAsync(winItem, ct).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Expected on page leave / dispose
            }
        }, ct);
    }

    partial void OnSelectedRackItemChanged(SourceRackItem? value)
    {
        foreach (var item in QueuedRackItems)
        {
            bool selected = ReferenceEquals(item, value);
            if (item.IsRackSelected != selected)
            {
                item.IsRackSelected = selected;
            }
        }

        OnPropertyChanged(nameof(HasSelectedRackItem));
        OnPropertyChanged(nameof(CanActivateSelectedRackItem));
        OnPropertyChanged(nameof(CanRefreshSelectedRackItem));
        ActivateSelectedSourceCommand.NotifyCanExecuteChanged();
        RemoveSelectedRackItemCommand.NotifyCanExecuteChanged();
        RefreshSelectedRackItemCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsActivatingSourceChanged(bool value)
    {
        OnPropertyChanged(nameof(CanActivateSelectedRackItem));
        ActivateSelectedSourceCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    public void SelectRackItem(SourceRackItem? item)
    {
        SelectedRackItem = item;
    }

    [RelayCommand(CanExecute = nameof(CanActivateSelectedRackItem))]
    private async Task ActivateSelectedSourceAsync()
    {
        await ActivateRackItemAsync(SelectedRackItem);
    }

    public async Task ActivateRackItemAsync(SourceRackItem? item)
    {
        if (item is null || !item.IsAvailable || item.IsLive || IsActivatingSource || _presentationCoordinator is null)
        {
            return;
        }

        IsActivatingSource = true;
        ErrorMessage = string.Empty;
        HasError = false;

        try
        {
            if (_presentationCoordinator.Status == PresentationStatus.Idle ||
                !_presentationCoordinator.IsOutputWindowOpen)
            {
                await _presentationCoordinator.StartPresentationAsync(item.Source);
            }
            else
            {
                await _presentationCoordinator.ExecuteSourceSwitchAsync(item.Source);
            }

            UpdateRackLiveStates();
        }
        catch (Exception ex)
        {
            HasError = true;
            ErrorMessage = $"Failed to activate source: {ex.Message}";
        }
        finally
        {
            IsActivatingSource = false;
        }
    }

    public void RenameRackItem(SourceRackItem? item, string? newLabel)
    {
        if (item is null)
        {
            return;
        }

        var trimmed = newLabel?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            _customLabels.Remove(item.Id);
            item.CustomLabel = null;
        }
        else
        {
            _customLabels[item.Id] = trimmed;
            item.CustomLabel = trimmed;
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedRackItem))]
    private async Task RemoveSelectedRackItemAsync()
    {
        await RemoveRackItemAsync(SelectedRackItem);
    }

    public async Task RemoveRackItemAsync(SourceRackItem? item)
    {
        if (item is null)
        {
            return;
        }

        if (item.IsLive && _presentationCoordinator is not null &&
            _presentationCoordinator.Status != PresentationStatus.Idle)
        {
            await _presentationCoordinator.StopPresentationAsync();
        }

        _presentationStateService.RemoveSelectedSource(item.Id);
        SyncQueuedRackItems();
    }

    [RelayCommand(CanExecute = nameof(CanRefreshSelectedRackItem))]
    private async Task RefreshSelectedRackItemAsync()
    {
        if (SelectedRackItem is not null)
        {
            await RefreshSingleRackThumbnailAsync(SelectedRackItem, CancellationToken.None);
        }
    }

    /// <summary>
    /// Adds a discovered source to the queue without activating it or disturbing the live output.
    /// Returns true if added; false if already queued or invalid.
    /// </summary>
    public bool AddSourceToQueue(SelectableSourceItem? item)
    {
        if (item is null)
        {
            return false;
        }

        if (_presentationStateService.IsSourceSelected(item.Id))
        {
            return false;
        }

        bool added = _presentationStateService.AddSelectedSource(item.Source);
        if (added)
        {
            SyncQueuedRackItems();
        }

        return added;
    }

    /// <summary>
    /// Imports PowerPoint files, adds them to the library, and queues them without activating.
    /// </summary>
    public async Task<int> ImportAndQueuePowerPointAsync()
    {
        int before = _allPowerPoint.Count;
        await AddPowerPointAsync();
        int addedCount = 0;

        for (int i = before; i < _allPowerPoint.Count; i++)
        {
            if (AddSourceToQueue(_allPowerPoint[i]))
            {
                addedCount++;
            }
        }

        return addedCount;
    }

    /// <summary>
    /// Imports media files (images or videos), adds them to the library, and queues them without activating.
    /// </summary>
    public async Task<int> ImportAndQueueMediaAsync(bool? imagesOnly = null)
    {
        int before = _allMedia.Count;
        await AddMediaAsync();
        int addedCount = 0;

        for (int i = before; i < _allMedia.Count; i++)
        {
            var item = _allMedia[i];
            if (imagesOnly == true && item.Source is not ImageMediaSource)
            {
                continue;
            }
            if (imagesOnly == false && item.Source is not VideoMediaSource)
            {
                continue;
            }

            if (AddSourceToQueue(item))
            {
                addedCount++;
            }
        }

        return addedCount;
    }

    /// <summary>
    /// Returns discoverable items for the Add Source dialog by category key:
    /// "Window", "Display", "PowerPoint", "Camera", "Video", "Image".
    /// </summary>
    public IReadOnlyList<SelectableSourceItem> GetDiscoverableSourcesForDialog(string categoryKey, string? searchQuery = null)
    {
        IEnumerable<SelectableSourceItem> items = categoryKey switch
        {
            "Window" => _allWindows,
            "Display" => _allDisplays,
            "PowerPoint" => _allPowerPoint,
            "Camera" => _allCameras,
            "Video" => _allMedia.Where(m => m.Source is VideoMediaSource),
            "Image" => _allMedia.Where(m => m.Source is ImageMediaSource),
            _ => []
        };

        var query = searchQuery?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(query))
        {
            items = items.Where(i => MatchesSearch(i, query));
        }

        return items.ToList();
    }

    public void SyncQueuedRackItems()
    {
        var queuedSources = _presentationStateService.SelectedSources ?? Array.Empty<CaptureSource>();
        var queuedIds = queuedSources.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Remove items no longer in the queue
        for (int i = QueuedRackItems.Count - 1; i >= 0; i--)
        {
            if (!queuedIds.Contains(QueuedRackItems[i].Id))
            {
                if (ReferenceEquals(SelectedRackItem, QueuedRackItems[i]))
                {
                    SelectedRackItem = null;
                }
                QueuedRackItems.RemoveAt(i);
            }
        }

        // Update existing or add new items in queue order without clearing the whole rack
        for (int i = 0; i < queuedSources.Count; i++)
        {
            var src = queuedSources[i];
            int inputNum = i + 1;
            var existing = QueuedRackItems.FirstOrDefault(r => string.Equals(r.Id, src.Id, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                existing.UpdateSource(src, inputNum);
                int currentIdx = QueuedRackItems.IndexOf(existing);
                if (currentIdx != i && i < QueuedRackItems.Count)
                {
                    QueuedRackItems.Move(currentIdx, i);
                }
            }
            else
            {
                var rackItem = new SourceRackItem(src, inputNum)
                {
                    CardWidth = RackCardWidth,
                    ThumbnailHeight = RackCardThumbnailHeight
                };
                if (_customLabels.TryGetValue(src.Id, out var label))
                {
                    rackItem.CustomLabel = label;
                }
                QueuedRackItems.Insert(Math.Min(i, QueuedRackItems.Count), rackItem);
            }
        }

        if (SelectedRackItem is null && QueuedRackItems.Count > 0)
        {
            SelectedRackItem = QueuedRackItems[0];
        }

        UpdateRackLiveStates();
        OnPropertyChanged(nameof(HasQueuedRackItems));
        OnPropertyChanged(nameof(HasNoQueuedRackItems));
        OnPropertyChanged(nameof(QueuedCountBadgeText));

        if (_isPageVisible)
        {
            _ = RefreshRackThumbnailsAsync();
        }
    }

    private void UpdateRackLiveStates()
    {
        bool isLive = _presentationCoordinator is not null
            ? _presentationCoordinator.Status != PresentationStatus.Idle
            : _presentationStateService.Status != PresentationStatus.Idle;

        string? activeId = isLive
            ? (_presentationCoordinator?.CurrentPresentationSource?.Id ?? _presentationStateService.ActiveSource?.Id)
            : null;

        foreach (var item in QueuedRackItems)
        {
            bool itemLive = isLive && !string.IsNullOrEmpty(activeId) &&
                            string.Equals(item.Id, activeId, StringComparison.OrdinalIgnoreCase);
            if (item.IsLive != itemLive)
            {
                item.IsLive = itemLive;
            }
        }

        OnPropertyChanged(nameof(CanActivateSelectedRackItem));
        ActivateSelectedSourceCommand.NotifyCanExecuteChanged();
    }

    public async Task RefreshRackThumbnailsAsync()
    {
        if (!_isPageVisible || _disposed || QueuedRackItems.Count == 0)
        {
            return;
        }

        _thumbnailRefreshCts?.Cancel();
        _thumbnailRefreshCts?.Dispose();
        _thumbnailRefreshCts = new CancellationTokenSource();
        var ct = _thumbnailRefreshCts.Token;

        var snapshot = QueuedRackItems.ToList();
        foreach (var item in snapshot)
        {
            if (ct.IsCancellationRequested || !_isPageVisible)
            {
                break;
            }

            await RefreshSingleRackThumbnailAsync(item, ct);
        }
    }

    private async Task RefreshSingleRackThumbnailAsync(SourceRackItem item, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || !item.IsAvailable)
        {
            return;
        }

        try
        {
            if (item.Source is PowerPointSource ppt)
            {
                string? slidePath = ppt.CurrentSlideImagePath;
                if (!string.IsNullOrWhiteSpace(slidePath) && File.Exists(slidePath))
                {
                    RunOnUIThread(() =>
                    {
                        var bmp = new BitmapImage { DecodePixelWidth = 240, UriSource = new Uri(slidePath) };
                        item.ThumbnailSource = bmp;
                        item.HasThumbnail = true;
                    });
                }
                return;
            }

            if (item.Source is ImageMediaSource img && File.Exists(img.FilePath))
            {
                RunOnUIThread(() =>
                {
                    var bmp = new BitmapImage { DecodePixelWidth = 240, UriSource = new Uri(img.FilePath) };
                    item.ThumbnailSource = bmp;
                    item.HasThumbnail = true;
                });
                return;
            }

            if (item.Source is VideoMediaSource vid && File.Exists(vid.FilePath))
            {
                var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(vid.FilePath);
                using var thumb = await file.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.VideosView, 240);
                if (thumb is not null && !ct.IsCancellationRequested)
                {
                    RunOnUIThread(() =>
                    {
                        var bmp = new BitmapImage { DecodePixelWidth = 240 };
                        bmp.SetSource(thumb);
                        item.ThumbnailSource = bmp;
                        item.HasThumbnail = true;
                    });
                }
                return;
            }

            if (item.Source is WindowSource win && _diagnosticCaptureService is not null)
            {
                using var bitmap = await _diagnosticCaptureService.CaptureWindowThumbnailAsync(win, ct);
                if (bitmap is not null && !ct.IsCancellationRequested)
                {
                    using var converted = bitmap.BitmapPixelFormat == BitmapPixelFormat.Bgra8 &&
                                          bitmap.BitmapAlphaMode == BitmapAlphaMode.Premultiplied
                        ? null
                        : SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);

                    var target = converted ?? bitmap;
                    var tcs = new TaskCompletionSource();
                    RunOnUIThread(async () =>
                    {
                        try
                        {
                            if (item.ThumbnailSource is SoftwareBitmapSource existingSource)
                            {
                                await existingSource.SetBitmapAsync(target);
                                if (!item.HasThumbnail)
                                {
                                    item.HasThumbnail = true;
                                }
                            }
                            else
                            {
                                var source = new SoftwareBitmapSource();
                                await source.SetBitmapAsync(target);
                                item.ThumbnailSource = source;
                                item.HasThumbnail = true;
                            }
                        }
                        catch
                        {
                            // Fallback cleanly to placeholder
                        }
                        finally
                        {
                            tcs.TrySetResult();
                        }
                    });
                    await tcs.Task;
                }
                else if (!ct.IsCancellationRequested && item.HasThumbnail)
                {
                    // Window became minimized, protected, or blank -> revert cleanly to placeholder
                    RunOnUIThread(() =>
                    {
                        item.HasThumbnail = false;
                        item.ThumbnailSource = null;
                    });
                }
            }
        }
        catch
        {
            // Keep placeholder on thumbnail failure without disturbing presentation
        }
    }

    #endregion

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _thumbnailLoopCts?.Cancel();
        _thumbnailLoopCts?.Dispose();
        _thumbnailRefreshCts?.Cancel();
        _thumbnailRefreshCts?.Dispose();
        _presentationStateService.PropertyChanged -= OnPresentationStatePropertyChanged;
        if (_presentationCoordinator is not null)
        {
            _presentationCoordinator.PropertyChanged -= OnPresentationCoordinatorPropertyChanged;
        }
    }
}
