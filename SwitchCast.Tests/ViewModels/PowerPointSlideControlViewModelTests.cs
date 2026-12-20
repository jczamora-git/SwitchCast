using System.ComponentModel;
using Moq;
using SwitchCast.Models;
using SwitchCast.Services;
using SwitchCast.Services.Capture;
using SwitchCast.Services.PowerPoint;
using SwitchCast.ViewModels;
using Xunit;

namespace SwitchCast.Tests.ViewModels;

public class PowerPointSlideControlViewModelTests
{
    private sealed class ImmediateDispatcher : IUIThreadDispatcher
    {
        public bool HasThreadAccess => true;
        public bool TryEnqueue(Action action)
        {
            action();
            return true;
        }
    }

    private readonly Mock<IPresentationStateService> _mockStateService;
    private readonly Mock<IPresentationCoordinator> _mockCoordinator;
    private readonly Mock<IPowerPointPresentationService> _mockPowerPointService;
    private readonly Mock<IPowerPointLiveService> _mockPowerPointLiveService;
    private readonly Mock<INavigationService> _mockNavigationService;
    private readonly Mock<ICaptureCoordinator> _mockCaptureCoordinator;

    private PresentationStatus _status = PresentationStatus.Idle;
    private CaptureSource? _activeSource;
    private bool _isOutputOpen;
    private int _liveServiceSlideIndex = 1;
    private int _liveServiceTotalSlides = 5;
    private int _staticServiceSlideIndex = 1;
    private List<CaptureSource> _selectedSources = [];

    public PowerPointSlideControlViewModelTests()
    {
        _mockStateService = new Mock<IPresentationStateService>();
        _mockCoordinator = new Mock<IPresentationCoordinator>();
        _mockPowerPointService = new Mock<IPowerPointPresentationService>();
        _mockPowerPointLiveService = new Mock<IPowerPointLiveService>();
        _mockNavigationService = new Mock<INavigationService>();
        _mockCaptureCoordinator = new Mock<ICaptureCoordinator>();

        _mockStateService.SetupGet(s => s.Status).Returns(() => _status);
        _mockStateService.SetupGet(s => s.ActiveSource).Returns(() => _activeSource);
        _mockStateService.SetupGet(s => s.SelectedSources).Returns(() => _selectedSources);
        _mockStateService.SetupGet(s => s.SelectedSourceCount).Returns(() => _selectedSources.Count);

        _mockCoordinator.SetupGet(c => c.Status).Returns(() => _status);
        _mockCoordinator.SetupGet(c => c.IsOutputWindowOpen).Returns(() => _isOutputOpen);
        _mockCoordinator.SetupGet(c => c.CurrentPresentationSource).Returns(() => _activeSource);
        _mockCoordinator.SetupGet(c => c.IsActiveSourcePowerPoint).Returns(() => _activeSource is PowerPointSource);
        _mockCoordinator.SetupGet(c => c.PowerPointCurrentSlideIndex).Returns(() =>
            _activeSource is PowerPointSource ppt
                ? (ppt.IsLiveSlideshow ? _liveServiceSlideIndex : _staticServiceSlideIndex)
                : 0);

        _mockPowerPointService.SetupGet(p => p.CurrentSlideIndex).Returns(() => _staticServiceSlideIndex);
        _mockPowerPointLiveService.SetupGet(l => l.CurrentSlideIndex).Returns(() => _liveServiceSlideIndex);
        _mockPowerPointLiveService.SetupGet(l => l.TotalSlideCount).Returns(() => _liveServiceTotalSlides);
    }

    private static PowerPointSource CreateDeck(string id, string title, int slideCount, bool isLive = false, bool withImages = true)
    {
        var paths = withImages
            ? Enumerable.Range(1, slideCount).Select(i => $@"C:\Slides\{id}_slide_{i}.png").ToArray()
            : Array.Empty<string>();

        return new PowerPointSource
        {
            Id = id,
            Title = title,
            FilePath = $@"C:\Decks\{id}.pptx",
            SlideCount = slideCount,
            SlideImagePaths = paths,
            CurrentSlideIndex = 1,
            IsLiveSlideshow = isLive,
            IsAvailable = true
        };
    }

    private PowerPointSlideControlViewModel CreateViewModel()
    {
        return new PowerPointSlideControlViewModel(
            _mockStateService.Object,
            _mockCoordinator.Object,
            _mockPowerPointService.Object,
            _mockNavigationService.Object,
            _mockPowerPointLiveService.Object,
            sourcesViewModel: null,
            settingsService: null,
            captureCoordinator: _mockCaptureCoordinator.Object,
            uiDispatcher: new ImmediateDispatcher());
    }

    [Fact]
    public void PreviewSelection_DoesNotAffectLiveOutput()
    {
        var deck = CreateDeck("deck1", "Quarterly Review", 10);
        _selectedSources = [deck];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = deck with { CurrentSlideIndex = 2 };
        _staticServiceSlideIndex = 2;

        using var vm = CreateViewModel();

        // Select slide 8 in filmstrip / preview
        vm.SelectPreviewSlideCommand.Execute(vm.Slides[7]);

        Assert.Equal(8, vm.PreviewSlideIndex);
        Assert.Equal(2, vm.LiveSlideIndex);
        Assert.True(vm.Slides[7].IsPreviewSelected);
        Assert.False(vm.Slides[7].IsLive);
        Assert.True(vm.Slides[1].IsLive);

        _mockCoordinator.Verify(c => c.PowerPointGoToSlideAsync(It.IsAny<int>()), Times.Never);
        _mockCoordinator.Verify(c => c.StartPresentationAsync(It.IsAny<CaptureSource?>()), Times.Never);
        _mockCoordinator.Verify(c => c.SwitchPresentationSourceAsync(It.IsAny<CaptureSource>()), Times.Never);
    }

    [Fact]
    public async Task TakeSlide_WhenSameDeckActive_NavigatesDirectlyToPreviewSlide()
    {
        var deck = CreateDeck("deck1", "Quarterly Review", 10);
        _selectedSources = [deck];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = deck with { CurrentSlideIndex = 2 };
        _staticServiceSlideIndex = 2;

        _mockCoordinator.Setup(c => c.PowerPointGoToSlideAsync(8))
            .Callback(() =>
            {
                _staticServiceSlideIndex = 8;
                _activeSource = deck with { CurrentSlideIndex = 8 };
            })
            .ReturnsAsync(true);

        using var vm = CreateViewModel();
        vm.SelectPreviewSlideCommand.Execute(vm.Slides[7]);

        await vm.TakeSlideCommand.ExecuteAsync(null);

        _mockCoordinator.Verify(c => c.PowerPointGoToSlideAsync(8), Times.Once);
        Assert.Equal(8, vm.PreviewSlideIndex);
        Assert.Equal(8, vm.LiveSlideIndex);
        Assert.True(vm.Slides[7].IsLive);
        Assert.False(vm.Slides[1].IsLive);
    }

    [Fact]
    public async Task TakeSlide_WhenAnotherSourceActive_SwitchesSourceAtRequestedSlide()
    {
        var deck = CreateDeck("deck1", "Product Launch", 8);
        var otherWindow = new WindowSource { Id = "win_1", Title = "Browser", WindowHandle = 123, IsAvailable = true };
        _selectedSources = [otherWindow, deck];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = otherWindow;

        _mockCoordinator.Setup(c => c.SwitchPresentationSourceAsync(It.IsAny<CaptureSource>()))
            .Callback<CaptureSource>(s =>
            {
                _activeSource = s;
                if (s is PowerPointSource ppt)
                {
                    _staticServiceSlideIndex = ppt.CurrentSlideIndex;
                }
            })
            .Returns(Task.CompletedTask);

        using var vm = CreateViewModel();
        Assert.True(vm.IsNonPowerPointOnAir);

        vm.SelectPreviewSlideCommand.Execute(vm.Slides[4]); // Slide 5
        await vm.TakeSlideCommand.ExecuteAsync(null);

        _mockCoordinator.Verify(c => c.SwitchPresentationSourceAsync(
            It.Is<PowerPointSource>(p => p.Id == "deck1" && p.CurrentSlideIndex == 5)), Times.Once);
        Assert.True(vm.IsPowerPointLiveOnAir);
        Assert.Equal(5, vm.LiveSlideIndex);
    }

    [Fact]
    public void MultipleDecks_SwitchingSelectedDeckDoesNotAlterLiveOutput()
    {
        var deck1 = CreateDeck("deck1", "Deck One", 6);
        var deck2 = CreateDeck("deck2", "Deck Two", 12);
        _selectedSources = [deck1, deck2];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = deck1 with { CurrentSlideIndex = 3 };
        _staticServiceSlideIndex = 3;

        using var vm = CreateViewModel();
        Assert.Equal(2, vm.AvailableDecks.Count);
        Assert.Equal("deck1", vm.SelectedDeck?.Id);
        Assert.True(vm.Slides[2].IsLive);

        // Switch preview to deck2
        vm.SelectedDeck = deck2;

        Assert.Equal("deck2", vm.SelectedDeck?.Id);
        Assert.Equal(12, vm.Slides.Count);
        Assert.All(vm.Slides, s => Assert.False(s.IsLive));
        Assert.Equal("deck1", vm.LivePowerPointSource?.Id);
        Assert.Equal(3, vm.LiveSlideIndex);
    }

    [Fact]
    public async Task PowerPointLive_SynchronizesAndNavigatesStepsWithoutMisleadingStaticImage()
    {
        var liveDeck = CreateDeck("live1", "Animated Deck", 5, isLive: true);
        _selectedSources = [liveDeck];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = liveDeck;
        _liveServiceSlideIndex = 2;
        _liveServiceTotalSlides = 5;

        using var vm = CreateViewModel();

        Assert.True(vm.IsLiveAnimatedSlideshow);
        Assert.False(vm.HasLiveStaticSlideImage);
        Assert.Null(vm.LiveStaticSlideImagePath);
        Assert.Equal(2, vm.LiveSlideIndex);
        Assert.Equal("Slide 2 of 5", vm.LiveSlideCounterText);

        await vm.NextLiveCommand.ExecuteAsync(null);
        _mockPowerPointLiveService.Verify(l => l.NextAsync(), Times.Never);
        _mockCoordinator.Verify(c => c.PowerPointNextSlideAsync(), Times.Once);

        // External or animation-step slide position change
        _liveServiceSlideIndex = 3;
        _mockPowerPointLiveService.Raise(l => l.SlidePositionChanged += null, EventArgs.Empty);

        Assert.Equal(3, vm.LiveSlideIndex);
        Assert.Equal("Slide 3 of 5", vm.LiveSlideCounterText);
        Assert.True(vm.Slides[2].IsLive);
    }

    [Fact]
    public void ExternalSlideNavigation_UpdatesLiveWithoutOverwritingPreview()
    {
        var deck = CreateDeck("deck1", "Deck One", 10);
        _selectedSources = [deck];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = deck with { CurrentSlideIndex = 1 };
        _staticServiceSlideIndex = 1;

        using var vm = CreateViewModel();
        vm.SelectPreviewSlideCommand.Execute(vm.Slides[6]); // Preview = 7
        Assert.Equal(7, vm.PreviewSlideIndex);

        // Simulate external advance (e.g. Presenter Dock or hotkey)
        _staticServiceSlideIndex = 4;
        _activeSource = deck with { CurrentSlideIndex = 4 };
        _mockPowerPointService.Raise(p => p.SlideChanged += null, EventArgs.Empty);

        Assert.Equal(4, vm.LiveSlideIndex);
        Assert.Equal(7, vm.PreviewSlideIndex); // Preview untouched
        Assert.True(vm.Slides[3].IsLive);
        Assert.True(vm.Slides[6].IsPreviewSelected);
    }

    [Fact]
    public void MissingOrUnavailableSlides_HandledGracefullyWithoutCrash()
    {
        var brokenDeck = CreateDeck("broken", "Missing Images", 3, withImages: false);
        _selectedSources = [brokenDeck];

        using var vm = CreateViewModel();

        Assert.Equal(3, vm.Slides.Count);
        Assert.Null(vm.PreviewSlideImagePath);
        Assert.False(vm.HasPreviewSlideImage);
        Assert.All(vm.Slides, s => Assert.False(s.HasImage));
    }

    [Fact]
    public void SlideshowTerminationAndOutputStop_ResetLiveIndicators()
    {
        var liveDeck = CreateDeck("live1", "Live Deck", 5, isLive: true);
        _selectedSources = [liveDeck];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = liveDeck;
        _liveServiceSlideIndex = 3;

        using var vm = CreateViewModel();
        Assert.True(vm.IsPowerPointLiveOnAir);
        Assert.True(vm.Slides[2].IsLive);

        // Slideshow ends externally and output stops
        _mockPowerPointLiveService.Raise(l => l.SlideshowEnded += null, EventArgs.Empty);
        _status = PresentationStatus.Idle;
        _isOutputOpen = false;
        _activeSource = null;
        _mockCoordinator.Raise(c => c.PropertyChanged += null, new PropertyChangedEventArgs(nameof(IPresentationCoordinator.Status)));

        Assert.False(vm.IsPowerPointLiveOnAir);
        Assert.True(vm.IsOutputIdle);
        Assert.All(vm.Slides, s => Assert.False(s.IsLive));
    }

    [Fact]
    public async Task ConcurrentTakeSlideCommands_PreventDuplicateExecution()
    {
        var deck = CreateDeck("deck1", "Deck One", 5);
        _selectedSources = [deck];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = deck with { CurrentSlideIndex = 1 };
        _staticServiceSlideIndex = 1;

        var gate = new TaskCompletionSource<bool>();
        _mockCoordinator.Setup(c => c.PowerPointGoToSlideAsync(It.IsAny<int>()))
            .Returns(gate.Task);

        using var vm = CreateViewModel();
        vm.SelectPreviewSlideCommand.Execute(vm.Slides[3]); // Slide 4

        var firstTask = vm.TakeSlideCommand.ExecuteAsync(null);
        Assert.False(vm.CanTakeSlide);

        // Attempt duplicate Take while first is still running
        var secondTask = vm.TakeSlideCommand.ExecuteAsync(null);

        gate.SetResult(true);
        await Task.WhenAll(firstTask, secondTask);

        _mockCoordinator.Verify(c => c.PowerPointGoToSlideAsync(4), Times.Once);
        Assert.True(vm.CanTakeSlide);
    }

    [Fact]
    public void NavigationAwayAndBack_PreservesSynchronizedState()
    {
        var deck = CreateDeck("deck1", "Deck One", 6);
        _selectedSources = [deck];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = deck with { CurrentSlideIndex = 2 };
        _staticServiceSlideIndex = 2;

        using var vmFirstVisit = CreateViewModel();
        Assert.Equal(2, vmFirstVisit.LiveSlideIndex);

        // Simulate live advance while user is on another page
        _staticServiceSlideIndex = 5;
        _activeSource = deck with { CurrentSlideIndex = 5 };

        using var vmSecondVisit = CreateViewModel();
        Assert.Equal(5, vmSecondVisit.LiveSlideIndex);
        Assert.True(vmSecondVisit.Slides[4].IsLive);
    }

    [Fact]
    public void EmptyState_NavigateToSources_InvokesNavigationService()
    {
        _selectedSources = [];
        using var vm = CreateViewModel();

        Assert.True(vm.HasNoDecks);
        Assert.False(vm.HasDecks);

        vm.NavigateToSourcesCommand.Execute(null);
        _mockNavigationService.Verify(n => n.NavigateToSources(null), Times.Once);
    }

    [Fact]
    public async Task LiveNavigation_WithSelectedSourcesUpdate_DoesNotRefreshOrResetPreview()
    {
        var deck = CreateDeck("deck1", "Deck One", 15);
        _selectedSources = [deck];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = deck with { CurrentSlideIndex = 8 };
        _staticServiceSlideIndex = 8;

        _mockCoordinator.Setup(c => c.PowerPointNextSlideAsync())
            .Callback(() =>
            {
                _staticServiceSlideIndex = 9;
                var updated = deck with { CurrentSlideIndex = 9 };
                _activeSource = updated;
                _selectedSources = [updated];
                _mockStateService.Raise(s => s.PropertyChanged += null,
                    new PropertyChangedEventArgs(nameof(IPresentationStateService.SelectedSources)));
                _mockPowerPointService.Raise(p => p.SlideChanged += null, EventArgs.Empty);
            })
            .ReturnsAsync(true);

        _mockCoordinator.Setup(c => c.PowerPointPreviousSlideAsync())
            .Callback(() =>
            {
                _staticServiceSlideIndex = 8;
                var updated = deck with { CurrentSlideIndex = 8 };
                _activeSource = updated;
                _selectedSources = [updated];
                _mockStateService.Raise(s => s.PropertyChanged += null,
                    new PropertyChangedEventArgs(nameof(IPresentationStateService.SelectedSources)));
                _mockPowerPointService.Raise(p => p.SlideChanged += null, EventArgs.Empty);
            })
            .ReturnsAsync(true);

        using var vm = CreateViewModel();

        // Initial: Preview = 1, Live = 8
        Assert.Equal(1, vm.PreviewSlideIndex);
        Assert.Equal(8, vm.LiveSlideIndex);
        var originalSlide1Item = vm.Slides[0];
        var originalSlidesCount = vm.Slides.Count;

        var previewChangedProperties = new List<string?>();
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(PowerPointSlideControlViewModel.PreviewSlideIndex)
                or nameof(PowerPointSlideControlViewModel.PreviewSlideImagePath)
                or nameof(PowerPointSlideControlViewModel.SelectedDeck))
            {
                previewChangedProperties.Add(e.PropertyName);
            }
        };

        // Click Next Slide -> Preview stays 1, Live becomes 9
        await vm.NextLiveCommand.ExecuteAsync(null);
        Assert.Equal(1, vm.PreviewSlideIndex);
        Assert.Equal(9, vm.LiveSlideIndex);
        Assert.Empty(previewChangedProperties);
        Assert.Same(originalSlide1Item, vm.Slides[0]);
        Assert.Equal(originalSlidesCount, vm.Slides.Count);

        // Click Previous Slide -> Preview stays 1, Live becomes 8
        await vm.PreviousLiveCommand.ExecuteAsync(null);
        Assert.Equal(1, vm.PreviewSlideIndex);
        Assert.Equal(8, vm.LiveSlideIndex);
        Assert.Empty(previewChangedProperties);
        Assert.Same(originalSlide1Item, vm.Slides[0]);

        // Select Slide 12 thumbnail -> Preview = 12, Live = 8
        vm.SelectPreviewSlideCommand.Execute(vm.Slides[11]);
        Assert.Equal(12, vm.PreviewSlideIndex);
        Assert.Equal(8, vm.LiveSlideIndex);
        Assert.True(vm.Slides[11].IsPreviewSelected);
        Assert.False(vm.Slides[11].IsLive);
        Assert.True(vm.Slides[7].IsLive);
    }

    [Fact]
    public void SameSlideSelectedAndLive_ShowsBothIndicators()
    {
        var deck = CreateDeck("deck1", "Deck One", 5);
        _selectedSources = [deck];
        _status = PresentationStatus.Active;
        _isOutputOpen = true;
        _activeSource = deck with { CurrentSlideIndex = 3 };
        _staticServiceSlideIndex = 3;

        using var vm = CreateViewModel();
        vm.SelectPreviewSlideCommand.Execute(vm.Slides[2]);

        Assert.True(vm.Slides[2].IsPreviewSelected);
        Assert.True(vm.Slides[2].IsLive);
        Assert.Equal("deck1", vm.ActiveLiveDeck?.Id);
    }
}
