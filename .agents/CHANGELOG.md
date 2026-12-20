# SWITCHCAST — DEVELOPMENT CHANGELOG

All notable changes to the SwitchCast development harness and codebase will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/), adhering to standard change types:
eat, ix, efactor, perf, 	est, docs, chore, uild.

Older historical entries (prior to October 24, 2026) are archived in [docs/archive/CHANGELOG_ARCHIVE_2026-10.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/archive/CHANGELOG_ARCHIVE_2026-10.md).

## [1.6.0] - 2026-12-21

### Released (chore / release)
- Bumped application, manifest, installer, and fallback version metadata from `1.5.5` to `1.6.0`.
- Updated `README.md`, `CONTRIBUTING.md`, and `SECURITY.md` for v1.6.0 features, architecture, and privacy boundaries (`WDA_EXCLUDEFROMCAPTURE`).
- Created [docs/releases/v1.6.0.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/releases/v1.6.0.md) covering PowerPoint Slide Control, responsive Source Rack & Add Source dialog, Region Zoom (toolbar + native interactive/passive overlay), and synchronized Drawing annotation scaling.

---

## [1.5.5] - 2026-12-17

### Released (chore / release)
- Bumped application, manifest, installer, and fallback version metadata from `1.5.1` to `1.5.5`.
- Created [docs/releases/v1.5.5.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/releases/v1.5.5.md) covering the Modular Presenter Workspace, SwitchDeck redesign & Z-order/lifecycle fixes, Live Desktop Annotation Overlay, compact Music Player, Session Crash Diagnostics, and GPU swapchain teardown/deadlock fixes.
- Merged `feature/modular-presenter-workspace` into `main`, tagged `v1.5.5`, and pushed to `origin`.

---

## [Unreleased — Surgical Deck Regression & Native Crash Fixes] - 2026-10-26 (working version 1.5.10-unreleased)

### Fixed (fix / deck / ui / gpu / lifecycle)
- **SwitchDeck Early Return & Duplicate Show (`ViewModels/DashboardViewModel.cs`, `Services/PresentationCoordinator.cs`)**:
  - Guarded `OnSelectedPresentationSourceChanged` against triggering source switch while presentation status is `Starting`, preventing sequence invalidation that aborted `StartPresentationAsync` before transitioning to `Presenting` and auto-opening SwitchDeck.
  - Allowed `StartPresentationAsync` to proceed if sequence bump targets the identical source.
  - Removed duplicate `ShowWindow(SwitchDeck)` from `DashboardViewModel.StartPresentationAsync`.
- **Active Mode Z-Order Settling & Idle Self-Close (`Services/PresentationCoordinator.cs`, `Views/PresentationWindow.xaml.cs`)**:
  - Increased activation settling delay to 150ms before re-asserting SwitchDeck `HWND_TOPMOST` in Active and Active+Live modes.
  - Removed rogue `coordinator.CloseAll()` call from `PresentationWindow.Cleanup()` to ensure output window teardown does not close SwitchDeck when idle.
- **GPU Swapchain Teardown Serialization & Deadlock Prevention (`Services/Capture/Direct3D11GpuPresentationRenderer.cs`, `Services/PresentationWindowService.cs`, `Services/PresentationCoordinator.cs`)**:
  - Replaced blocking wait in `PresentationWindowService.RunOnUIThread` with non-blocking async dispatch.
  - Synchronized `SwapChainPanel` detachment, pipeline drain (`ClearState`/`Flush`), and added a 500ms guard against rapid start/stop.

---

## [Unreleased — SwitchDeck Reliability & GPU Stop/Start Teardown Crash Fix] - 2026-10-26 (working version 1.5.10-unreleased)

### Fixed (fix / deck / gpu / presenter / capture)
- **SwitchDeck Ordering & Activation Settling (`Services/PresentationCoordinator.cs`, `Views/PresenterDockWindow.xaml.cs`, `Services/PresenterDockService.cs`)**:
  - Show SwitchDeck last without stealing focus (`SW_SHOWNOACTIVATE`), followed by a 50ms settling delay and `HWND_TOPMOST` reassertion in Active/Active+Live modes; deck remains open and usable if target activation fails.
  - Removed duplicate SwitchDeck show invocation in `DashboardViewModel.StartPresentationAsync`, eliminating double `DockOpened` events.
  - Replaced blocking `ManualResetEventSlim.Wait(5s)` in `PresentationWindowService.RunOnUIThread` with non-blocking asynchronous dispatch, eliminating deadlock risk against `_transitionSemaphore`.
- **GPU Renderer Teardown & Rapid Stop/Start Serialization (`Services/Capture/Direct3D11GpuPresentationRenderer.cs`, `Services/PresentationCoordinator.cs`)**:
  - Added Direct3D 11 `ClearState` and `Flush` prior to swapchain release. Synchronously wait up to 2s for UI thread to clear `SwapChainPanel` before freeing COM pointers.
  - Serialized presentation startup against active teardown (`_activeStopTask`) with a 200ms rapid stop/start delay guard.
  - Added diagnostics breadcrumbs for source switch start/complete/failed, renderer teardown start/complete, and swapchain lifecycle.

---

## [Unreleased — SwitchDeck Auto-Open Fix (GPU ON)] - 2026-10-26 (working version 1.5.9-unreleased)

### Fixed (fix / deck / presentation / threading)
- **SwitchDeck Auto-Open Race Condition When GPU Presentation Active (`Services/PresentationWindowService.cs`, `Services/Presenter/PresenterWindowCoordinator.cs`)**:
  - Synchronized `RunOnUIThread` in `PresentationWindowService` using `ManualResetEventSlim` when called from background threads so `ShowPresentationWindow()` blocks until `PresentationWindow` is constructed, swapchain attached, and activated before returning.
  - Eliminated race where `PresentationCoordinator.StartPresentationAsync()` proceeded to open SwitchDeck while `PresentationWindow` was still initializing Direct3D 11 GPU resources asynchronously, which previously caused `PresentationWindow` activation to preempt and obscure SwitchDeck.
  - Wrapped `SetDisplayMode`, `ToggleDisplayMode`, `MoveToMonitor`, and `RestoreToPrimaryMonitor` in `RunOnUIThread` for complete cross-thread safety.
  - Initialized fallback `_dispatcherQueue` in `PresenterWindowCoordinator` at field declaration.
  - Fixed test timing in `ErrorReportingServiceTests.LogRotation_LimitsIncidentFilesToTen` under heavy parallel load.

---
## [Unreleased — GPU Toggle Hot-Swap Fix & SwitchDeck Stop Button] - 2026-10-26 (working version 1.5.9-unreleased)

### Fixed (fix / gpu / presenter / capture)
- **Secondary Session Crash on Presentation Start (`Views/PresenterDockTriggerWindow.cs`)**:
  - Replaced instance WNDPROC delegate registered in static `RegisterClassEx` atom with a static `s_staticWndProc` and `s_instances` concurrent dictionary, eliminating the CoreCLR FailFast crash (`A callback was made on a garbage collected delegate`).
- **GPU Hot-Swap Safety & UI Thread Marshaling (`Services/Capture/Direct3D11GpuPresentationRenderer.cs`, `Services/PresentationWindowService.cs`)**:
  - Ensured `SetSwapChainOnPanel(IntPtr.Zero)` in `DetachFromPanelInternal()` is marshaled safely to the UI thread via `_dispatcherQueue`.
  - Added UI-thread marshaling to `PresentationWindowService.ShowPresentationWindow()` and `ClosePresentationWindow()`.

### Added (feat / deck / presentation)
- **SwitchDeck Stop Presentation Button (`Views/PresenterDockWindow.xaml`)**:
  - Added dedicated Stop Presentation button (`&#xE71A;`) in the expanded Presentation controls group wired to `ViewModel.StopPresentationCommand` with `IsEnabled` bound to `ViewModel.IsPresenting`.

---
## [Unreleased — Settings Page Missing Resource Crash Fix & Session Diagnostics I/O Deferral] - 2026-10-26 (working version 1.5.8-unreleased)

### Fixed (fix / settings / xaml / diagnostics)
- **Settings Page Native Fail-Fast Crash (`App.xaml`, `Views/SettingsPage.xaml.cs`)**:
  - Defined missing `AppWarningBrush` in `App.xaml` for both Dark (`#FFB900`) and Light (`#B75C00`) theme dictionaries, resolving `XamlParseException (0x802B000A)` and eliminating the `0xc000027b` native fail-fast crash when opening Settings.
  - Made `GetPipelineForeground` in `SettingsPage.xaml.cs` fully null-safe with color fallbacks if resources are uninitialized.
- **Session Diagnostics Constructor I/O Deferral (`Services/Diagnostics/SessionDiagnosticsService.cs`)**:
  - Removed synchronous `Directory.CreateDirectory` and `File.GetLastWriteTimeUtc` from the constructor, moving directory creation and build timestamp retrieval to on-demand write paths.

---
## [Unreleased — Performance Telemetry Clarity & Native Crash Incident Reconstruction] - 2026-10-26 (working version 1.5.7-unreleased)

### Added (feat / diagnostics / telemetry)
- **Session Marker & Crash Reconstruction (`Services/Diagnostics/SessionDiagnosticsService.cs`, `Models/Diagnostics/SessionDiagnosticsModels.cs`)**:
  - Implemented persistent session marker (`current.json`) with `cleanExit = false` and 100-entry state transition ring buffer flushed on state changes.
  - Reconstructs unexpected crash incidents on subsequent launch using offline Windows Event Log (`wevtutil`) and `%LOCALAPPDATA%\CrashDumps` lookups.
  - Connected crash breadcrumbs to managed exception handlers, window coordinators, and lifecycle shutdown.
- **Separated Performance Drop Telemetry (`Services/Performance/`, `ViewModels/SettingsViewModel.cs`, `Views/SettingsPage.xaml`)**:
  - Separated Preview and Output dropped/superseded frame counters with accurate codebase tooltips; resets output drops on presentation start.
  - Added pure `FormatPresentationPipelineStatus` function distinguishing Idle (neutral), Active (accent), and GPU Fallback states.
  - Honest idle Direct3D hardware diagnostics displaying "Not initialized yet" prior to device initialization.

---
## [Unreleased — GPU Presentation Pipeline Transition & RO_E_CLOSED Crash Fix] - 2026-10-26 (working version 1.5.6-unreleased)

### Fixed (fix / capture / gpu-presentation / xaml)
- **Synchronized GPU Pipeline Transitions (`Services/Capture/PresentationOutputRendererCoordinator.cs`, `Services/Capture/CaptureSessionManager.cs`)**:
  - Subscribed renderer coordinator to `EnableGpuPresentationChanged`, deferring live reconfiguration while presentation is active.
  - Locked `CaptureSessionManager._isGpuPresentationSession` at `StartCapture` to match active renderer capabilities, preventing mid-flight frame-type desynchronization.
- **Eliminated Fail-Fast `RO_E_CLOSED` Crash (`Services/Capture/Direct3D11PresentationRenderer.cs`, `Services/PresentationCoordinator.cs`)**:
  - Added `RefreshRendererMode()` invoked on presentation start to reconfigure renderer backend before capture begins.
  - Wrapped `SoftwareBitmap.CreateCopyFromSurfaceAsync` with defensive catch/logging to guard against asynchronous surface disposal.
- **Settings UI & Fallback Diagnostics (`ViewModels/SettingsViewModel.cs`, `Views/SettingsPage.xaml`)**:
  - Disabled GPU toggle during active presentations (`CanToggleGpuPresentation`) and corrected status note when toggle is OFF.
  - Exposed `LastFailureReason` across renderers for visible fallback diagnostics.


### Fixed (fix / ui / mainwindow / responsive / high-dpi)
- **Responsive Navigation Shell (`MainWindow.xaml`, `MainWindow.xaml.cs`)**:
  - Automatically collapses left `NavigationView` to a 48 DIP icon-only rail when width < 1200 DIPs (`CompactNavThresholdWidthDip = 1200.0`), expanding when >= 1200 DIPs.
- **Lowered Safe Minimum & Separated Default Sizing (`Services/WindowPositioningHelper.cs`, `MainWindow.xaml.cs`, `Models/UserSettings.cs`)**:
  - Lowered minimum to 1000 x 620 DIPs (`MinMainWindowWidthDip = 1000.0;`, `MinMainWindowHeightDip = 620.0;`) based on page layout audit.
  - Separated default constants (`DefaultMainWindowWidthDip = 1380.0;`, `DefaultMainWindowHeightDip = 760.0;`).
  - Added `CalculateDefaultWindowSize` clamping default to max 85% of work area and never below minimum; `CalculateSavedWindowSize` clamps saved sizes to [minimum, work area].
- **Fluid Bottom Bar & Test Suite (`Views/MusicLibraryPage.xaml`, `SwitchCast.Tests/Services/WindowPositioningHelperTests.cs`)**:
  - Made Now Playing strip column definitions `*,Auto,*` with capped volume column, preventing clipping at compact widths.
  - Added 12-case matrix test suite verifying 1920x1040, 1366x728, and 1280x720 at 100%, 125%, 150%, and 175% scales.
- **Native Subclass Teardown (`MainWindow.xaml.cs`)**:
  - Added `RemoveWindowSubclass` in `WM_NCDESTROY` and `OnMainWindowClosed` and made `_subclassProc` readonly, eliminating `ExecutionEngineException` (0x80131506) on application exit.

## [Unreleased — Presentation Start, SwitchDeck Coordination & Window Activation] - 2026-10-26

### Fixed (fix / presentation / presenter-dock / window-activation)
- **Authoritative Start Source & Preview Fallback (`ViewModels/DashboardViewModel.cs`, `Services/PresentationCoordinator.cs`)**:
  - Resolved regression where starting presentation silently bailed out when preview source was active but unqueued; now falls back to preview source and registers it in `SelectedSources`.
  - Updated `CanStartPresentation` and `StartPresentingTooltip` to reflect preview source readiness.
- **SwitchDeck Auto-Open Coordination (`ViewModels/DashboardViewModel.cs`, `Services/PresentationCoordinator.cs`)**:
  - Replaced direct `_dockService.ShowDock()` bypasses with `_presenterWindowCoordinator.ShowWindow(PresenterWindowKind.SwitchDeck)`, restoring minimized/auto-hidden dock states reliably.
- **Presentation Output Z-Order Elevation (`Services/Win32WindowActivationService.cs`)**:
  - Added `SetWindowPos(hWnd, HWND_TOP, ...)` in `ActivateWindow` to reliably elevate the presentation output window above the expanded main window in Z-order.

## [Unreleased — MainWindow Sizing, Dashboard Cleanup & Page Layouts] - 2026-10-26

### Fixed (fix / ui / mainwindow / sizing / layout)
- **MainWindow Safe Minimum & Startup Sizing (`Services/WindowPositioningHelper.cs`, `MainWindow.xaml.cs`)**:
  - Enforced safe minimum and default window size of 1380 x 760 DIPs (`MinMainWindowWidthDip = 1380.0;`, `MinMainWindowHeightDip = 760.0;`).
  - Added pure mathematical helpers in `WindowPositioningHelper`: `ScaleDipToPixels`, `ClampToWorkArea`, `CalculateClampedDimensions`, `CalculateEffectiveMinTrackSize`, `CalculateStartupSize`, and `CalculateStartupBounds`.
  - Added native `WM_GETMINMAXINFO` handling in `MainWindow.xaml.cs` to set `ptMinTrackSize` dynamically scaled by DPI and clamped to monitor work area bounds.
  - Added `WM_DPICHANGED` and `WM_DISPLAYCHANGE` handling with `EnsureValidPlacementAfterDpiOrDisplayChange(hWnd)` to reposition and resize the window within the active monitor work area (preserving maximized state).
  - Updated `ApplyStartupWindowPlacement` to center or clamp saved coordinates.
- **Dashboard Presentation Header Cleanup (`Views/DashboardPage.xaml`, `ViewModels/DashboardViewModel.cs`)**:
  - Removed redundant "Restore Presenter Tools" button from `Views/DashboardPage.xaml`.
  - Removed unused `RestorePresenterWorkspace()` relay command from `ViewModels/DashboardViewModel.cs` while preserving coordinator `RestoreAll()`.
- **Music & Playlists Page Layout Rebuild (`Views/MusicLibraryPage.xaml`)**:
  - Rebuilt playlist header strip with constrained title (`MaxWidth="450"` + `TextTrimming="CharacterEllipsis"` + tooltip) and ON AIR badge, preventing collision with action buttons.
  - Rebuilt track row template with explicit column definitions (`32, 20, *, Auto, 56, 92`), tooltips for title/artist, fixed duration, and fixed action buttons.
  - Rebuilt bottom now-playing strip into 3 clear zones: Track Info (`260`), Transport (`*`), and Volume (`220`) on top row, and full-width seek slider with time label on bottom row.
  - Anchored "Add Playlist" button consistently at the bottom of the playlist pane.
- **Settings Page Responsive Layout & Text Wrapping (`Views/SettingsPage.xaml`, `Views/SettingsPage.xaml.cs`)**:
  - Added adaptive layout updates on content panel resize (`OnContentPanelSizeChanged`, `UpdateAdaptiveLayouts`).
  - Diagnostics (Category 5): summary cards use responsive 2-row grid (`DiagSummaryGrid`, `DiagSummaryCard3`); action buttons use non-clipping Grid; incident cards place badges without pushing actions, and actions (View Report, Copy) sit in Column 1 without overlapping text.
  - Hardware Capabilities Summary (Category 6): responsive grid (`HardwareSummaryGrid`, `HardwareSummaryCard3`) with text wrapping.
  - Live Performance Monitor: updated `PerfLeftCol` and `PerfRightCol` cards with `TextWrapping="Wrap"`, `LiveActiveBackendText` trimming and tooltip, and dynamic single-column fallback below 840 DIPs.

### Added (test / ui / sizing)
- **Unit Tests for MainWindow Sizing (`SwitchCast.Tests/Services/WindowPositioningHelperTests.cs`)**:
  - Added unit tests for minimum MainWindow dimensions (1380 x 760 DIPs).
  - Added tests for `ScaleDipToPixels` across 100%, 125%, 150%, and fallback scales.
  - Added tests for `ClampToWorkArea` within and exceeding monitor work area.
  - Added tests for `CalculateEffectiveMinTrackSize` on small monitor work areas (e.g. 1366x768).
  - Added tests for `CalculateStartupSize` clamping up saved small sizes and preserving larger sizes.
  - Added tests for `CalculateStartupBounds` with centering and coordinate clamping for negative/offset monitors.
  - 575 total automated tests passing 100%.

## [Unreleased — SwitchDeck Width & Music Window Size Pass] - 2026-10-25

### Fixed (fix / ui / presenter / dock / music)
- **SwitchDeck Sizing & Expanded Group Control Clipping (`Views/PresenterDockWindow.xaml`, `Views/PresenterDockWindow.xaml.cs`)**:
  - Increased standard dock width from 860 DIPs to 1080 DIPs (`StandardDockWidthDip = 1080.0;`), accommodating Presentation, Tools, and Navigation groups all expanded simultaneously without clipping Stop & Close (X) or Hide (-).
  - Implemented dynamic measurement fallback `CalculateDesiredDockWidthDip()` measuring `PrimaryToolbarGrid` to expand when contextual video controls or long titles require extra space.
  - Locked dock width to 1080 DIPs during standard group toggle combinations, eliminating resize loops, repositioning jumps, and jitter.
  - Updated `WM_GETMINMAXINFO` to clamp window min/max track sizes dynamically based on active calculated width (`_currentDockWidthDip * scale`) and work area width.
  - Replaced internal `StackPanel` in `ExpandedSourceButton` with a 3-column `Grid` and `TextTrimming="CharacterEllipsis"` on the source title so that on narrow screens the source title trims gracefully before window controls can be clipped.
  - Aligned top-edge reveal trigger horizontally with the center of the dock (`dockCenterX = _userPreferredX + _appWindow.Size.Width / 2`) in both default and user-moved positions.
- **Music Player Single Fixed Size Viewport (`Views/MusicPlayerWindow.xaml`, `Views/MusicPlayerWindow.xaml.cs`, `ViewModels/MusicPlayerWindowViewModel.cs`)**:
  - Standardized Music Player window to one fixed size (`360 x 420` DIPs: `FixedMusicWindowWidthDip = 360.0;`, `FixedMusicWindowHeightDip = 420.0;`) for both Now Playing and Playlists & Tracks views.
  - Removed `ApplyViewModeSizing()` and all `AppWindow.Resize` calls on view transitions, eliminating visible window size jumps.
  - Locked native `WM_GETMINMAXINFO` min/max track sizes strictly to `360 x 420` DIPs scaled to current DPI.
  - Added `WM_DISPLAYCHANGE` handler ensuring the fixed window safely repositions inside the nearest monitor work area if a monitor disconnects or resolution changes.
  - Added scrollable "CURRENT PLAYLIST QUEUE" (`ActivePlaylistTracks`) to `MainPlayerGrid` (Row 5) to fill the 420 DIP height elegantly without dead space, while `PlaylistViewGrid` (Row 1) scrolls all playlists and tracks in the same fixed frame.
  - Preserved continuous audio playback, shared `IBackgroundMusicService`, volume, shuffle, repeat, and progress uninterrupted across view navigation.

### Added (test / ui / tests)
- **Automated Tests (`SwitchCast.Tests/Services/PresenterDockSizingTests.cs`, `SwitchCast.Tests/Services/MusicPlayerWindowSyncTests.cs`)**:
  - Added unit tests for standard SwitchDeck dimensions (1080x38 DIPs) and Music Player fixed dimensions (360x420 DIPs).
  - Added tests verifying all three groups can be expanded simultaneously.
  - Added tests for rapid group toggles preserving state integrity without exceptions.
  - Added tests for DPI scaling arithmetic at 100%, 125%, 150%, and 200% DPI.
  - Added tests for reveal trigger horizontal center alignment arithmetic.
  - Added tests for `ActivePlaylistEmptyVisibility` in `MusicPlayerWindowSyncTests.cs`.
  - 559 total automated tests passing 100%.

## [Unreleased — Live Application Annotation Fix] - 2026-10-25

### Fixed (fix / annotations / desktop / input / hit-test)
- **Direct Desktop Application Window Annotation (`Services/Annotations/DesktopAnnotationOverlayWindow.cs`)**:
  - Resolved root cause of inability to draw over demonstrated source applications (VS Code, Chrome, etc.): in Win32 layered windows (`WS_EX_LAYERED`), Windows DWM automatically passes clicks through pixels with alpha = 0.
  - Filled/cleared the overlay background with `0x01000000` (alpha = 1, RGB = 0,0,0) in Draw mode, ensuring 100% visual imperceptibility while Windows DWM delivers all mouse input (`WM_NCHITTEST`, `WM_SETCURSOR`, `WM_LBUTTONDOWN`, `WM_MOUSEMOVE`, `WM_LBUTTONUP`) to the overlay window.
  - Cleared the overlay background with `0` (alpha = 0) and applied `WS_EX_TRANSPARENT` in Pointer mode, guaranteeing 100% clean click-through, scroll, drag, and click to the underlying application.
- **Immediate Mode Synchronous Redraw (`Services/Annotations/DesktopAnnotationOverlayWindow.cs`)**:
  - Updated `SetInputMode` to immediately trigger `Redraw()` on mode transitions so the layered window alpha changes synchronously between Draw (alpha = 1) and Pointer (alpha = 0).
  - Added `WM_CAPTURECHANGED` handler to cleanly commit in-progress strokes if focus or capture is lost during mouse drawing.
- **Cursor & GDI+ Lifecycle Safety (`Services/Annotations/DesktopAnnotationOverlayWindow.cs`)**:
  - Made `s_crosshairCursor` and `s_arrowCursor` static so they are reliably available across any window instances.
  - Implemented static ref-counted GDI+ token management (`s_gdiplusRefCount`, `s_gdiplusToken`) with thread-safe locking.
- **Source Context Synchronization & State Disarming (`Services/Annotations/DesktopAnnotationOverlayService.cs`)**:
  - Automatically invoked `_annotationService.SetSourceContext(source, slideIndex)` in `UpdateOverlayTarget()` to guarantee stroke isolation per-source even when Presentation Output is initializing.
  - Automatically disarmed Draw mode (`ExitDrawMode()`) and hid the overlay when presentation is stopped, blacked out, or the source window is minimized or closed.

### Added (test / annotations / tests)
- **Automated Tests (`SwitchCast.Tests/Services/DesktopAnnotationOverlayTests.cs`)**:
  - Added unit tests for source context synchronization on presentation source changes.
  - Added unit tests for blackout / stop presentation automatically disarming Draw mode.
  - Added unit tests verifying authoritative stroke storage and undo/redo sharing between surfaces.
  - Added unit tests verifying multi-instance GDI+ lifecycle safety.
  - 549 total automated tests passing 100%.

## [Unreleased — SwitchDeck Navigation & Music Playlist Stability Fix] - 2026-10-25

### Fixed (fix / presenter / dock / music / popup)
- **Music Player Playlist Button Crash & Hang (`Views/MusicPlayerWindow.xaml`, `Views/MusicPlayerWindow.xaml.cs`, `Models/Music/MusicPlaylist.cs`, `ViewModels/MusicPlayerWindowViewModel.cs`)**:
  - Replaced `DataContext="{x:Bind}"` on Buttons inside compiled DataTemplates with `Tag="{x:Bind}"`, eliminating WinUI 3's recursive `DataContextChanged` -> `SetDataRoot` -> `Bindings.Update()` UI thread stack overflow crash when loading the playlist view.
  - Added null guards across all calculated properties in `MusicPlaylist.cs` (`TotalDuration`, `TrackCount`, `TrackCountText`, `SummaryText`, `EmptyTracksVisibility`), preventing `NullReferenceException` during collection changes.
  - Added `DefSubclassProc` to `WM_GETMINMAXINFO` to guarantee `MINMAXINFO` is initialized before overriding track size bounds.
  - Wrapped playlist header in `PlaylistHeaderDragArea` and updated `UpdateNonClientRegions` to select the active view's drag area, preventing visual transform crashes when `MainPlayerGrid` is collapsed.
  - Added `SelectPlaylist` command to `MusicPlayerWindowViewModel` and bound playlist selection headers.
- **Source Mode Selector Execution & Click Interception (`ViewModels/PresenterDockViewModel.cs`, `Views/PresenterDockMenuWindow.xaml.cs`, `Services/Annotations/DesktopAnnotationOverlayService.cs`)**:
  - Provided synchronous `SetSwitchMode(PresenterSwitchMode targetMode)` on `PresenterDockViewModel`, updating `_presentationStateService.SetSwitchMode()` and dispatching `NotifyModeProperties()` immediately on the UI thread before background settings saving.
  - Exposed `ActiveMenuWindowHandle` across `PresenterDockWindow`, `IPresenterDockService`, and `PresenterDockService`.
  - Updated `DesktopAnnotationOverlayService.IsPointInPresenterWindow` to check `_dockService.ActiveMenuWindowHandle`, preventing transparent annotation overlay from intercepting clicks over SwitchDeck popup menus.
- **Desktop Annotation Overlay Native Class Procedure Safety (`Services/Annotations/DesktopAnnotationOverlayWindow.cs`)**:
  - Converted `WNDPROC` callback to static delegate `s_staticWndProc` mapped through concurrent instance dictionary `s_instances`, preventing test runner process termination from garbage-collected delegates.

### Changed (refactor / presenter / dock / navigation)
- **Dedicated Navigation Group Replacing More Menu (`Views/PresenterDockWindow.xaml`, `ViewModels/PresenterDockViewModel.cs`, `Views/PresenterDockMenuType.cs`)**:
  - Created collapsible `Navigation` group following the same text-based interaction and visual styling as `Presentation` and `Tools`.
  - Expanded view hosts direct action buttons: `Presentation Output` (`\uE714`) and `Control Dashboard` (`\uE80F`).
  - Presentation Output activates the existing output window without recreation or restart. Control Dashboard restores `MainWindow` without closing presenter windows or interrupting the presentation.
  - Removed obsolete More button (`ExpandedMoreButton`), `MoreMenuPanel`, and `PresenterDockMenuType.MoreOptions`.

### Added (test / presenter / tests)
- **Automated Tests (`SwitchCast.Tests`)**:
  - Added unit tests for Navigation group expand/collapse, command routing, and synchronous `SetSwitchMode` state transitions in `PresenterDockViewModelTests.cs`.
  - Added unit tests for `MusicPlaylist` null safety, `SelectPlaylist`, rapid 20x playlist view transitions without playback interruption, and track playback in `MusicPlayerWindowSyncTests.cs`.
  - 545 total tests passing 100%.

## [Unreleased — SwitchDeck Group Toggle & Control Refinement] - 2026-10-25

### Fixed (fix / presenter / dock / layout / popups)
- **Stuck Group Toggle Stability (`Views/PresenterDockWindow.xaml.cs`)**:
  - Hooked `DockCardBorder.LayoutUpdated` with `_nonClientRegionsPending` flag to ensure control measurements and arrangements finalize before registering interactive rectangles with Win32 `InputNonClientPointerSource`.
  - Filtered out zero-dimension elements (`fe.ActualWidth > 0 && fe.ActualHeight > 0`), eliminating window drag (`HTCAPTION`) interception over expanded buttons.
- **Modal Dialog Hosting Resolution (`Views/PresenterDockWindow.xaml.cs`)**:
  - Replaced clipped `ContentDialog` inside 38-DIP window with standalone topmost `PresenterDockConfirmationWindow.ShowConfirmationAsync(WindowHandle)`.
- **Music Floating Badge Removal (`Views/MusicPlayerWindow.xaml`, `MusicPlayerWindow.xaml.cs`)**:
  - Removed circular floating music badge (`BadgeBorder`), implementing clean native `ShowWindow(SW_HIDE)` / `SW_SHOWNOACTIVATE` window hiding and restoring while maintaining audio playback and playlist state.

### Changed (refactor / presenter / dock / ui / controls)
- **Text-Based Collapsed Group Headers (`Views/PresenterDockWindow.xaml`, `ViewModels/PresenterDockViewModel.cs`)**:
  - Presentation group displays `Presentation  ChevronDown` (collapsed) / `Presentation  ChevronUp | Pause | Blackout | Cursor | Fullscreen` (expanded).
  - Tools group displays `Tools  ChevronDown` (collapsed) / `Tools  ChevronUp | Drawing | Music` (expanded).
  - Clicking header button toggles only group expansion, never executing tools.
- **Direct Main-Dock Source Mode Selector (`Views/PresenterDockWindow.xaml`, `PresenterDockWindow.xaml.cs`)**:
  - Added compact `ExpandedModeButton` directly adjacent to source navigation controls displaying current mode (`A+L`, `A`, or `L`) with chevron.
  - Clicking opens external dropdown menu anchored downward without clipping.
- **Pointer Icon for Presentation Cursor (`ViewModels/PresenterDockViewModel.cs`, `Views/PresenterDockWindow.xaml`)**:
  - Replaced ambiguous eye icons with standard mouse pointer arrow cursor icon `\uE8B0` with high-contrast active styling.
- **Fullscreen in Presentation Controls (`Views/PresenterDockWindow.xaml`, `Views/PresenterDockMenuWindow.xaml`)**:
  - Moved Fullscreen toggle into the expandable Presentation group; removed redundant Fullscreen entries from More menu.
- **Simplified More Menu (`Views/PresenterDockMenuWindow.xaml`, `PresenterDockMenuWindow.xaml.cs`)**:
  - Removed Source Mode selection, Fullscreen, Cursor, and Minimize/Restore All options; compacted base height to 105 DIPs.
- **Music Button Pure Visibility Styling (`Views/PresenterDockWindow.xaml.cs`)**:
  - Music button styling now represents window visibility only (highlighted when open, neutral when hidden/closed).

### Added (test / presenter / tests)
- **Automated Tests (`SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs`)**:
  - Added 5 unit tests verifying 20x rapid repeated group expansion/collapse, text headers and chevrons, source mode badge, fullscreen state, and music hidden state (538 total passing).

## [Unreleased — SwitchDeck UI & Interaction Refinement] - 2026-10-25

### Added (feat / presenter / dock / ui / layout)
- **Wider SwitchDeck Layout & Adaptive Work-Area Clamping (`Views/PresenterDockWindow.xaml`, `PresenterDockWindow.xaml.cs`)**:
  - Increased default dock width to 860 DIPs (within the 820–950 DIP target range) with compact 38 DIP height, keeping the presenter companion clean and horizontal.
  - Implemented dynamic work-area width clamping (`Math.Max(400, (info.rcWork.Right - info.rcWork.Left) - 24)`) in both `ApplyWindowSizingAndPosition()` and `WM_GETMINMAXINFO` to guarantee the dock never overflows small laptop screens or low-resolution monitors.
  - Default positioning remains horizontally centered at the top of the presenter monitor work area, while preserving user-initiated dragging and repositioning.
- **Collapsible Control Groups A through E (`Views/PresenterDockWindow.xaml`, `ViewModels/PresenterDockViewModel.cs`)**:
  - **Group A (Source Control — Always Visible)**: Live status badge pill, Previous Source button, active source selector button with widened title display (up to 155 DIPs readable text with ellipsis) and chevron, Next Source button.
  - **Group B (Presentation Controls — Collapsible)**: Dedicated expand/collapse chevron control (`TogglePresentationGroupCommand`); expanded view provides instant one-click toggles for Pause/Resume, Blackout/Restore, Presentation Cursor toggle, and Fullscreen toggle; collapsed view renders a compact launcher icon with an active indicator dot when Pause or Blackout is engaged.
  - **Group C (Tools — Collapsible)**: Dedicated expand/collapse chevron control (`ToggleToolsGroupCommand`); expanded view exposes Drawing Tools and Music Player toggle buttons; collapsed view shows a compact launcher with an active indicator dot when Drawing Toolbar or Music Player is visible or audio is playing.
  - **Group D (Contextual Controls)**: Dynamic row section visible only when PowerPoint (`PowerPointRowVisibility`) or Video (`VideoPlaybackRowVisibility`) is active. PowerPoint offers Prev/Progress/Next slide controls; Video offers -10s/Play-Pause/+10s/Time/Mute controls.
  - **Group E (Window Controls)**: Distinct More Options (`...`), Hide SwitchDeck (`-`), and Stop & Close (`X`) with confirmation dialog.
- **Genuine Show/Hide Toggles (`Services/Presenter/AnnotationToolbarService.cs`, `Services/Presenter/MusicPlayerWindowService.cs`, `ViewModels/PresenterDockViewModel.cs`)**:
  - *Drawing Tools*: Button now functions as a true visibility toggle (Closed -> Show -> Minimize -> Restore). Minimizing the toolbar preserves all drawing strokes and session annotations without stopping presentation or unloading the drawing engine.
  - *Music Player*: Button functions as a true visibility toggle (Closed -> Show -> Minimize to 44x44 badge -> Restore). Audio playback, playlists, volume, and mute state remain completely uninterrupted when toggling window visibility.
- **High-Contrast Toggle Visuals (`Views/PresenterDockWindow.xaml.cs`)**:
  - All 6 toggle buttons (Blackout, Pause, Presentation Cursor, Fullscreen, Drawing Tools, Music Player) receive high-contrast solid Accent fill (`AccentFillColorDefaultBrush`) and pure white icons when active/ON.
  - Inactive/OFF state displays transparent background with full-contrast icons.
  - Audio playing state is explicitly separated from window visibility in both visual styling and tooltip text.
- **Improved Hidden SwitchDeck Handle (`Views/PresenterDockTriggerWindow.cs`, `PresenterDockWindow.xaml.cs`)**:
  - Enlarged trigger window dimensions from 50x5 DIPs to 120x20 DIPs centered at the top edge of the presenter monitor work area.
  - Rendered with rounded corners and a centered downward chevron `∨` glyph via Win32 GDI with 85% layered window opacity.
  - Hovering the handle immediately reveals the dock and keeps it visible until manually hidden again (`-`).
  - Removed awkward gray line/handle from underneath the visible dock.
- **Automated Tests (`SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs`)**:
  - Added 4 unit tests verifying group expand/collapse, active indicator dots, toggle command invocations, and window state synchronization (533 tests passing total).

