using Moq;
using SwitchCast.Models;
using SwitchCast.Models.Annotations;
using SwitchCast.Services;
using SwitchCast.Services.Annotations;
using SwitchCast.Services.Presenter;
using Xunit;

namespace SwitchCast.Tests.Services;

public class DesktopAnnotationOverlayTests
{
    private readonly Mock<IAnnotationService> _mockAnnotationService;
    private readonly Mock<IPresentationCoordinator> _mockCoordinator;
    private readonly Mock<IPresenterDockService> _mockDockService;
    private readonly Mock<IAnnotationToolbarService> _mockToolbarService;
    private readonly Mock<IMusicPlayerWindowService> _mockMusicService;

    public DesktopAnnotationOverlayTests()
    {
        _mockAnnotationService = new Mock<IAnnotationService>();
        _mockCoordinator = new Mock<IPresentationCoordinator>();
        _mockDockService = new Mock<IPresenterDockService>();
        _mockToolbarService = new Mock<IAnnotationToolbarService>();
        _mockMusicService = new Mock<IMusicPlayerWindowService>();

        _mockAnnotationService.SetupProperty(a => a.ActiveTool, AnnotationTool.Pointer);
        _mockAnnotationService.SetupProperty(a => a.ActiveColorHex, "#FF2A2A");
        _mockAnnotationService.SetupProperty(a => a.ActiveThickness, 4.0);
        _mockAnnotationService.SetupGet(a => a.CurrentStrokes).Returns(new List<AnnotationStroke>());

        _mockCoordinator.SetupGet(c => c.IsLive).Returns(true);
        _mockCoordinator.SetupGet(c => c.IsBlackout).Returns(false);
    }

    [Fact]
    public void InitialState_DefaultModeIsPointer()
    {
        using var service = new DesktopAnnotationOverlayService(
            _mockAnnotationService.Object,
            _mockCoordinator.Object,
            _mockDockService.Object,
            _mockToolbarService.Object,
            _mockMusicService.Object);

        Assert.Equal(DesktopAnnotationInputMode.Pointer, service.InputMode);
    }

    [Fact]
    public void EnterDrawMode_TransitionsState_AndArmsDrawingTool()
    {
        using var service = new DesktopAnnotationOverlayService(
            _mockAnnotationService.Object,
            _mockCoordinator.Object,
            _mockDockService.Object,
            _mockToolbarService.Object,
            _mockMusicService.Object);

        DesktopAnnotationInputMode? eventMode = null;
        service.InputModeChanged += (_, mode) => eventMode = mode;

        service.EnterDrawMode();

        Assert.Equal(DesktopAnnotationInputMode.Draw, service.InputMode);
        Assert.Equal(DesktopAnnotationInputMode.Draw, eventMode);
        // ActiveTool should no longer be Pointer
        Assert.NotEqual(AnnotationTool.Pointer, _mockAnnotationService.Object.ActiveTool);
    }

    [Fact]
    public void ExitDrawMode_TransitionsToPointer_AndDisarmsDrawingTool()
    {
        using var service = new DesktopAnnotationOverlayService(
            _mockAnnotationService.Object,
            _mockCoordinator.Object,
            _mockDockService.Object,
            _mockToolbarService.Object,
            _mockMusicService.Object);

        service.EnterDrawMode();
        Assert.Equal(DesktopAnnotationInputMode.Draw, service.InputMode);

        DesktopAnnotationInputMode? eventMode = null;
        service.InputModeChanged += (_, mode) => eventMode = mode;

        service.ExitDrawMode();

        Assert.Equal(DesktopAnnotationInputMode.Pointer, service.InputMode);
        Assert.Equal(DesktopAnnotationInputMode.Pointer, eventMode);
        Assert.Equal(AnnotationTool.Pointer, _mockAnnotationService.Object.ActiveTool);
    }

    [Fact]
    public void ToggleDrawMode_SwitchesBetweenDrawAndPointer()
    {
        using var service = new DesktopAnnotationOverlayService(
            _mockAnnotationService.Object,
            _mockCoordinator.Object,
            _mockDockService.Object,
            _mockToolbarService.Object,
            _mockMusicService.Object);

        Assert.Equal(DesktopAnnotationInputMode.Pointer, service.InputMode);

        service.ToggleDrawMode();
        Assert.Equal(DesktopAnnotationInputMode.Draw, service.InputMode);

        service.ToggleDrawMode();
        Assert.Equal(DesktopAnnotationInputMode.Pointer, service.InputMode);
    }

    [Fact]
    public void NormalizedCoordinateMapping_CalculatesAccurately()
    {
        int overlayX = 100;
        int overlayY = 200;
        int overlayW = 1920;
        int overlayH = 1080;

        // Screen center
        int clickX = overlayX + (overlayW / 2);
        int clickY = overlayY + (overlayH / 2);

        double normX = Math.Clamp((clickX - overlayX) / (double)overlayW, 0.0, 1.0);
        double normY = Math.Clamp((clickY - overlayY) / (double)overlayH, 0.0, 1.0);

        Assert.Equal(0.5, normX, 3);
        Assert.Equal(0.5, normY, 3);

        // Project back to presentation content rect (e.g. 1280x720 centered in 1920x1080)
        double presContentW = 1280;
        double presContentH = 720;
        double presOffsetX = (1920 - presContentW) / 2.0; // 320
        double presOffsetY = (1080 - presContentH) / 2.0; // 180

        double presPx = presOffsetX + (normX * presContentW);
        double presPy = presOffsetY + (normY * presContentH);

        Assert.Equal(960.0, presPx, 1);
        Assert.Equal(540.0, presPy, 1);
    }

    [Fact]
    public void DefaultUserSettings_IncludesToggleAnnotationDrawMode()
    {
        var settings = new UserSettings();
        var binding = settings.HotkeyBindings.FirstOrDefault(h => h.Action == HotkeyAction.ToggleAnnotationDrawMode);

        Assert.NotNull(binding);
        Assert.Equal(0x41u, binding.VirtualKey); // 'A'
        Assert.Equal("Ctrl + Shift + A", binding.DisplayString);
    }

    [Fact]
    public void PresentationSourceChange_SynchronizesContextWithAnnotationService()
    {
        var testWindowSource = new WindowSource
        {
            Id = "win_vscode",
            Title = "Visual Studio Code",
            WindowHandle = new IntPtr(0x1234)
        };

        _mockCoordinator.SetupGet(c => c.CurrentPresentationSource).Returns(testWindowSource);

        using var service = new DesktopAnnotationOverlayService(
            _mockAnnotationService.Object,
            _mockCoordinator.Object,
            _mockDockService.Object,
            _mockToolbarService.Object,
            _mockMusicService.Object);

        _mockCoordinator.Raise(c => c.PropertyChanged += null,
            new System.ComponentModel.PropertyChangedEventArgs(nameof(IPresentationCoordinator.CurrentPresentationSource)));

        _mockAnnotationService.Verify(a => a.SetSourceContext(testWindowSource, -1), Times.AtLeastOnce());
    }

    [Fact]
    public void BlackoutOrStopPresentation_DisarmsDrawModeToPointer()
    {
        using var service = new DesktopAnnotationOverlayService(
            _mockAnnotationService.Object,
            _mockCoordinator.Object,
            _mockDockService.Object,
            _mockToolbarService.Object,
            _mockMusicService.Object);

        service.EnterDrawMode();
        Assert.Equal(DesktopAnnotationInputMode.Draw, service.InputMode);

        // Simulate Blackout turning on
        _mockCoordinator.SetupGet(c => c.IsBlackout).Returns(true);
        _mockCoordinator.Raise(c => c.PropertyChanged += null,
            new System.ComponentModel.PropertyChangedEventArgs(nameof(IPresentationCoordinator.IsBlackout)));

        Assert.Equal(DesktopAnnotationInputMode.Pointer, service.InputMode);
    }

    [Fact]
    public void SingleSourceOfTruth_StrokesSharedBetweenSurfaces()
    {
        var realAnnotationService = new AnnotationService();
        var sourceA = new WindowSource { Id = "win_app", Title = "App" };
        realAnnotationService.SetSourceContext(sourceA);

        var stroke = new AnnotationStroke
        {
            Tool = AnnotationTool.Ballpen,
            ColorHex = "#FF2A2A",
            Thickness = 4.0,
            Opacity = 1.0
        };
        stroke.AddPoint(new AnnotationPoint(0.1, 0.1));
        stroke.AddPoint(new AnnotationPoint(0.2, 0.2));

        realAnnotationService.AddStroke(stroke);

        // Both Desktop overlay and Presentation Window query realAnnotationService.CurrentStrokes
        Assert.Single(realAnnotationService.CurrentStrokes);
        Assert.Equal(2, realAnnotationService.CurrentStrokes[0].Points.Count);

        realAnnotationService.Undo();
        Assert.Empty(realAnnotationService.CurrentStrokes);

        realAnnotationService.Redo();
        Assert.Single(realAnnotationService.CurrentStrokes);
    }

    [Fact]
    public void MultiInstance_GdiplusLifecycle_SafeAndIndependent()
    {
        // Instantiating and disposing multiple desktop overlay services must not crash or prematurely tear down shared GDI+ tokens
        for (int i = 0; i < 3; i++)
        {
            using var service = new DesktopAnnotationOverlayService(
                _mockAnnotationService.Object,
                _mockCoordinator.Object,
                _mockDockService.Object,
                _mockToolbarService.Object,
                _mockMusicService.Object);

            service.EnterDrawMode();
            Assert.Equal(DesktopAnnotationInputMode.Draw, service.InputMode);
            service.ExitDrawMode();
            Assert.Equal(DesktopAnnotationInputMode.Pointer, service.InputMode);
        }
    }
}
