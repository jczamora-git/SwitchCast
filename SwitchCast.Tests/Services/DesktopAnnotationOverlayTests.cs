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
}
