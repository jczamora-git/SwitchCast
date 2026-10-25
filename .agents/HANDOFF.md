# SWITCHCAST — AGENT HANDOFF RECORD

---

## Task Details
- **Task**: Fix Regression: Starting Presentation Auto-Opens SwitchDeck & Presentation Output Starts
- **Branch**: `feature/modular-presenter-workspace`
- **Date**: 2026-10-26T02:55:00+08:00 (UTC+8)
- **Status**: Completed (Authoritative start source resolution falls back to live preview and registers to selected sources; dock auto-open coordinates via PresenterWindowCoordinator to restore minimized/auto-hidden states; native Win32 window activation uses SetWindowPos HWND_TOP to reliably elevate presentation output above enlarged MainWindow; 581 tests passing 100%, 0 build warnings/errors on Debug x64 and Release x64)

---

## 1. Objectives, Root Causes & Fixes

1. **Root Cause 1: Start Source Resolution Bypassed Live Preview (`ViewModels/DashboardViewModel.cs:466-476`, `Services/PresentationCoordinator.cs:304-317`)**:
   - *Problem*: In `DashboardViewModel.ResolveAuthoritativeStartSource()`, only sources already queued in `SelectedSources` were evaluated. When a source was displayed in the live Dashboard preview (`SelectedPreviewSource` or `_captureCoordinator.CurrentPreviewSource`) but not yet explicitly queued in `SelectedSources`, `ResolveAuthoritativeStartSource()` returned `null` and silently aborted inside `StartPresentationAsync()`. Neither presentation start nor SwitchDeck auto-open was ever invoked. Furthermore, `CanStartPresentation` evaluated to `false`.
   - *Fix*:
     - Updated `CanStartPresentation` and `StartPresentingTooltip` in `DashboardViewModel.cs` to evaluate preview source readiness (`SelectedPreviewSource` and `_captureCoordinator.CurrentPreviewSource`).
     - Updated `ResolveAuthoritativeStartSource()` to fall back to `SelectedPreviewSource`, `_captureCoordinator.CurrentPreviewSource`, and `_presentationStateService.ActiveSource`.
     - In `StartPresentationAsync()`, if the resolved target source is not in `_presentationStateService.SelectedSources`, it is registered via `_presentationStateService.AddSelectedSource(targetSource)`.
     - In `PresentationCoordinator.StartPresentationAsync(source)`, if `source` is null, added fallback to `_captureCoordinator.CurrentPreviewSource`.

2. **Root Cause 2: SwitchDeck Auto-Open Bypassed `IPresenterWindowCoordinator` (`ViewModels/DashboardViewModel.cs:513-516`, `Services/PresentationCoordinator.cs:503-506`)**:
   - *Problem*: Both `DashboardViewModel` and `PresentationCoordinator` called `_dockService.ShowDock()` directly instead of routing through `_presenterWindowCoordinator.ShowWindow(PresenterWindowKind.SwitchDeck)`. If the SwitchDeck was previously minimized or auto-hidden, calling `ShowDock()` failed to un-minimize or reveal the dock.
   - *Fix*:
     - Updated both `DashboardViewModel.StartPresentationAsync` and `PresentationCoordinator.StartPresentationAsync` to route through `_presenterWindowCoordinator.ShowWindow(PresenterWindowKind.SwitchDeck)` with fallback to `_dockService.ShowDock()`.

3. **Root Cause 3: Presentation Window Occluded Under Commit `73d78b8` (`Services/Win32WindowActivationService.cs:44-78`)**:
   - *Problem*: Commit `73d78b8` enlarged `MainWindow` to 1380 x 760 DIPs, centered on the primary monitor. `PresentationWindow` is 1280 x 720 DIPs, centered at the exact same coordinates and completely occluded within `MainWindow`'s bounds. In default `LiveOnly` mode, `SetForegroundWindow` alone without Z-order adjustment failed to reliably lift the output window above the focused `MainWindow`.
   - *Fix*:
     - Updated `Win32WindowActivationService.ActivateWindow(IntPtr hWnd)` to call `SetWindowPos(hWnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW)` prior to `SetForegroundWindow(hWnd)`.

---

## 2. Verification Evidence

1. **Compilation Verification (Debug x64)**:
   - Command: `dotnet build SwitchCast.csproj -c Debug -p:Platform=x64`
   - Result: Exit code 0, 0 warnings, 0 errors.

2. **Automated Regression Suite (Release)**:
   - Command: `dotnet test SwitchCast.Tests/SwitchCast.Tests.csproj -c Release`
   - Result: **581 passed, 0 failed, 0 skipped (100%)**.
   - Verified new regression tests:
     - `DashboardViewModelTests.ResolveAuthoritativeStartSource_WhenSelectedSourcesEmpty_ResolvesSelectedPreviewSource`
     - `DashboardViewModelTests.CanStartPresentation_WhenPreviewSourceAvailable_ReturnsTrueEvenIfNoSelectedSources`
     - `DashboardViewModelTests.StartPresentationAsync_WhenSelectedSourcesEmpty_AddsPreviewSourceToSelectedSourcesAndStartsPresentation`
     - `PresentationCoordinatorTests.StartPresentationAsync_WhenSourceNullAndSelectedSourcesEmpty_FallsBackToCurrentPreviewSource`
     - `PresentationCoordinatorTests.StartPresentationAsync_AutoOpensPresenterDockViaPresenterWindowCoordinator`
     - `PresentationCoordinatorTests.StartPresentationAsync_EnsuresPresentationOutputWindowIsShown`

3. **Compilation Verification (Release x64)**:
   - Command: `dotnet build SwitchCast.csproj -c Release -p:Platform=x64`
   - Result: Exit code 0, 0 warnings, 0 errors.

---

## 3. Scope Boundaries & Preserved Subsystems

- **GPU Pipeline**: Untouched (D3D11 device provider and swapchain composition unmodified).
- **Desktop Annotation Overlay**: Untouched (`DesktopAnnotationOverlayWindow` unmodified).
- **Background Music**: Untouched (`BackgroundMusicService`, audio pipeline, and floating player layout unmodified).
- **Window Positioning & Settings**: Untouched (`WindowPositioningHelper` safe minimum 1380x760 DIPs and Settings adaptive layouts preserved).

---

## 4. Manual Verification Checklist (Interactive Desktop Required)

1. **Primary Display Start**:
   - Launch SwitchCast.
   - Select an available window source for Preview.
   - Click "Start Presenting".
   - Verify Presentation Output window appears on top of MainWindow.
   - Verify SwitchDeck dock opens at the bottom/top of the screen.
2. **Second Monitor Presentation**:
   - Connect secondary display.
   - Move or target Presentation Output window to monitor 2.
   - Verify presentation outputs cleanly while SwitchDeck remains on the active presenter screen.
3. **DPI Scaling (100%, 125%, 150%)**:
   - Change Windows display scaling between 100%, 125%, and 150%.
   - Verify presentation output window and SwitchDeck dock rescale smoothly without clipping.
4. **Stop Presenting Lifecycle**:
   - Click "Stop Presenting" in SwitchDeck or Dashboard.
   - Verify presentation output window and presenter windows (SwitchDeck) close cleanly.
   - Verify MainWindow is restored to foreground.
5. **Background Music Continuity**:
   - Start music playback.
   - Start and stop presentation repeatedly.
   - Verify background music continues playing without stutter, restart, or mute.
