# SWITCHCAST — DEVELOPMENT CHANGELOG

All notable changes to the SwitchCast development harness and codebase will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/), adhering to standard change types:
`feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `chore`, `build`.

---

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

## [Unreleased — Presenter Workspace UX v3 (Bug Fixes, Minimal UI, Desktop Annotation Overlay)] - 2026-10-24

### Added (feat / presenter / annotations / overlay / win32 / hotkeys)
- **Desktop Annotation Overlay — Surface A (`Services/Annotations/DesktopAnnotationOverlayWindow.cs`, `DesktopAnnotationOverlayService.cs`, `IDesktopAnnotationOverlayService.cs`)**:
  - Implemented real on-screen annotation overlay enabling presenters to draw directly over demonstrated application windows (VS Code, Chrome, etc.) and connected displays.
  - Native Win32 layered transparent window (`WS_POPUP`, `WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`).
  - Dual Input Modes:
    - **Pointer Mode**: Click-through (`WS_EX_TRANSPARENT`). Strokes stay visible on screen while all mouse, scroll, and keyboard events pass directly to the underlying application.
    - **Draw Mode**: Removes `WS_EX_TRANSPARENT` to capture pen/pointer/mouse strokes. Returns `MA_NOACTIVATE` on `WM_MOUSEACTIVATE` so drawing never steals focus from the active app.
    - `Esc` key and right-click immediately exit Draw mode back to Pointer mode.
    - Registered global hotkey `Ctrl+Shift+A` (`HotkeyAction.ToggleAnnotationDrawMode`) to toggle Draw mode anytime without conflicting with `Ctrl+Shift+D` (Dock).
  - High-Performance Vector Rendering:
    - Anti-aliased GDI+ rendering (`SmoothingModeAntiAlias`) with premultiplied 32-bit ARGB DIBs (`PixelFormat32bppPARGB`) updated via `UpdateLayeredWindow`.
    - Only redraws when strokes change or when the target window moves/resizes (zero per-frame render loops).
  - Capture Exclusion (`WDA_EXCLUDEFROMCAPTURE`):
    - Configured `SetWindowDisplayAffinity(hwnd, 0x00000011)` so Windows Graphics Capture excludes the desktop overlay from capture frames, eliminating double-drawn strokes while Presentation Output renders crisp vector annotations.
  - Normalized Coordinate Synchronization:
    - Stores all points normalized `(0.0 to 1.0)` relative to the active source's visible rectangle.
    - Projects strokes with 1:1 precision on both Desktop Overlay (Surface A) and Presentation Output (Surface B).
    - Lightweight 100ms tracking timer follows target window movements, resizes, minimizes, and restores; automatically hides overlay if the target window is minimized or closed.
  - Z-Order Protection:
    - `WM_NCHITTEST` intercepts points over SwitchDeck, Drawing Toolbar, and Music Player returning `HTTRANSPARENT`, guaranteeing presenter toolbars remain fully interactive even in Draw mode.

### Fixed (fix / music / switchdeck / drawing / hotkeys)
- **Phase 1 — Functional Bugs & UI Clipping**:
  - **Music Player Unresponsiveness**: Resolved compiled bindings initialization order and caption region interference in `MusicPlayerWindow` so playlist toggle, minimize, and close controls respond immediately.
  - **Drawing Toolbar Clear All Undoability**: Wired `ClearAll()` through `IAnnotationService` so clearing annotations records the prior state and can be restored with a single Undo.
  - **Flyout Clipping**: Configured `ShouldConstrainToRootBounds="False"` on color palette and stroke presets flyouts in `AnnotationToolbarWindow` so they float outside toolbar boundaries into their own top-level HWND without clipping.
  - **SwitchDeck Hover/Hide Oscillation**: Replaced erratic hover timers with an explicit state machine (`Visible` -> `Hidden` -> `Revealed`), eliminating auto-collapse races.
- **Phase 2 — Fixed-Size Compact Music Player (`Views/MusicPlayerWindow.xaml`, `MusicPlayerWindow.xaml.cs`)**:
  - Locked player to a fixed 340x190 DIP size with disabled sizing borders.
  - In-window playlist view with grouped default and user-created playlists and back navigation.
  - Minimized state collapses to a 44x44 floating badge at 0.5 opacity with hover highlight, drag-to-move, and click-to-restore. Playback never interrupts or seeks during window state changes.
- **Phase 3 — Minimal SwitchDeck Redesign (`Views/PresenterDockWindow.xaml`, `Views/PresenterDockWindow.xaml.cs`, `PresenterDockMenuWindow.xaml`)**:
  - Streamlined primary dock row to essential controls (Status, Prev, Dropdown, Next, Pause, Blackout, Pen, Music, More `...`, Hide `-`, Close `X`).
  - Organized More menu into 5 distinct groups (Source mode, Presentation, PowerPoint, Video, Display).
  - Replaced full-width bottom pull handle with a discreet 50x5 DIP native layered Win32 HWND top-edge trigger (`PresenterDockTriggerWindow`) visible only when hidden.
  - Dock stays revealed once revealed until the user manually clicks Hide (`-`).
- **Phase 4 — Drawing Toolbar Polish (`Views/AnnotationToolbarWindow.xaml`, `AnnotationToolbarWindow.xaml.cs`)**:
  - Added intentional 4-dot drag grip handle at the top of the vertical toolbar.
  - Replaced foot/shoe icon glyph `&#xE890;` with recognizable highlighter marker glyph `&#xE891;`.
  - Added live preview indicator for selected stroke color and dynamic thickness preview circle.
- **Second Pass — Usability Refinements & PowerPoint Integration**:
  - **PowerPoint Live Slideshow Detection (`Services/Annotations/DesktopAnnotationOverlayService.cs`)**: Added Win32 `FindWindow("screenClass", null)` detection so the desktop overlay automatically tracks and aligns directly over active PowerPoint slideshows on the presenter's screen.
  - **Fixed 320 DIP Music Player with Dynamic Height Sizing (`Views/MusicPlayerWindow.xaml`, `MusicPlayerWindow.xaml.cs`)**: Set fixed 320 DIP width; dynamic height transitions between 190 DIPs (Now Playing) and 265 DIPs (Playlist View) with `WM_GETMINMAXINFO` clamping (strictly non-resizable by user).
  - **Playlist View Polish (`Models/Music/MusicPlaylist.cs`, `ViewModels/MusicPlayerWindowViewModel.cs`)**: Added `ACTIVE` badge to active playlist and friendly empty-state text when a playlist has no tracks.
  - **SwitchDeck Unmistakable Visual States (`ViewModels/PresenterDockViewModel.cs`, `Views/PresenterDockWindow.xaml`, `PresenterDockWindow.xaml.cs`)**:
    - Blackout ON is filled with solid Accent fill and white glyph.
    - Pause ON has distinct filled highlight.
    - Drawing armed is highlighted with solid Accent fill and white icon.
    - Music audio playback and mute state are explicitly separated from window visibility in both tooltips and styling.
  - **Drawing Toolbar Short-Display Protection (`Views/AnnotationToolbarWindow.xaml`, `AnnotationToolbarWindow.xaml.cs`)**: Wrapped vertical toolbar in a `ScrollViewer` and clamped toolbar height to `info.rcWork.Height - 32`, ensuring bottom controls (Clear All, Minimize, Close) never clip on short displays.

### Tested (test / automated / regression)
- Added unit tests in `DesktopAnnotationOverlayTests.cs`, `PresenterDockServiceTests.cs`, and `MusicPlayerWindowSyncTests.cs`.
- Total automated test suite passing: **529 tests (0 failures, 100% pass rate)**.
- Verified compilation on Debug x64 (0 warnings, 0 errors) and Release x64 (0 warnings, 0 errors).

## [Unreleased — Modular Presenter Workspace & Live Annotations] - 2026-10-24

### Added (feat / presenter / annotations / music / winui3 / mvvm)
- **Centralized Presenter Window Coordinator (`Services/Presenter/PresenterWindowCoordinator.cs`)**:
  - Implemented authoritative lifecycle coordinator managing `SwitchDeck`, `DrawingTools`, and `MusicPlayer`.
  - Supports individual/group state querying (`Closed`, `Visible`, `Minimized`), independent minimize/restore, group `MinimizeAll()` / `RestoreAll()`, and programmatic `CloseAll()`.
- **SwitchDeck Minimization & Multi-Window Launchers (`Views/PresenterDockWindow.xaml`, `PresenterDockViewModel.cs`)**:
  - Enabled native minimization (`OverlappedPresenter.IsMinimizable = true`) while maintaining borderless always-on-top presentation.
  - Added Minimize button, Drawing Tools launcher, Music & Playlists launcher, and More menu group minimize/restore actions.
- **Independent Floating Drawing Tools Toolbar (`Views/AnnotationToolbarWindow.xaml`, `AnnotationToolbarViewModel.cs`)**:
  - Created borderless floating toolbar for presenter annotations with non-client drag support.
  - Implemented Pointer mode, Pencil, Ballpen, Highlighter, Eraser, color palette flyout, stroke thickness presets, Undo, Redo, and Clear All.
- **Live Vector Annotation Overlay (`Views/PresentationWindow.xaml`, `PresentationWindow.xaml.cs`, `Services/Annotations/AnnotationService.cs`)**:
  - DirectComposition-accelerated vector canvas overlay (`AnnotationCanvas`) between presentation content (Layer 4) and Blackout (Layer 5).
  - Normalized coordinate system `(0.0 .. 1.0)` tied to visible content rectangle, dynamically resizing and aligning across DPI changes, fullscreen transitions, and window resizing without distortion.
  - Source-isolated and slide-isolated drawing state: annotations are partitioned per capture source and per PowerPoint slide.
  - Privacy guarantee: topmost Blackout covers 100% of content and annotations. Separate toolbars remain outside conferencing window-shares.
- **Independent Floating Music & Playlists Window (`Views/MusicPlayerWindow.xaml`, `MusicPlayerWindowViewModel.cs`)**:
  - Bound directly to authoritative `IBackgroundMusicService` sharing the single audio-only `MediaPlayer` without duplication.
  - Added Now Playing card, timeline scrubbing, volume/mute, shuffle/repeat, and playlist track selection.
- **Dashboard Workspace Recovery (`ViewModels/DashboardViewModel.cs`, `Views/DashboardPage.xaml`)**:
  - Persistent title-bar action to restore minimized presenter tools.
- **Automated Tests**:
  - Added unit test suites `PresenterWindowCoordinatorTests.cs`, `AnnotationServiceTests.cs`, and `MusicPlayerWindowSyncTests.cs` (516 automated tests passing).

## [v1.5.1 — OBS-Inspired GPU Rendering Implementation] - 2026-10-24

### Added (feat / graphics / direct3d11 / capture / presentation / telemetry)
- **Direct3D 11 GPU-Resident Presentation Pipeline**:
  - Implemented zero-allocation native COM vtable interop (`Services/Capture/Interop/NativeDirect3D11.cs`) for `ISwapChainPanelNative` (`63aad0b8-7c24-40ff-85a8-640d944cc325`), `IDirect3DDxgiInterfaceAccess`, `IDXGIFactory2`, `IDXGISwapChain1`, and `ID3D11Texture2D`.
  - Built `Direct3D11GpuPresentationRenderer`: allocates double-buffered DXGI composition swapchain attached to WinUI 3 `SwapChainPanel`, acquires native `ID3D11Texture2D` from WGC capture frames, copies into application-owned GPU staging texture via `CopyResource`, and presents via DirectComposition without CPU bitmap conversions.
  - Built `PresentationOutputRendererCoordinator`: orchestrates hardware GPU rendering and software compatibility fallback with automatic failover and warning diagnostics.
  - Integrated `PresentationSwapChainPanel` into `PresentationWindow.xaml` Layer 2 with aspect-ratio letterboxing math, preserving the single stable HWND, custom title bar, fullscreen/windowed modes, multi-monitor relocation, and topmost blackout canvas.
  - Decoupled preview readbacks in `CaptureSessionManager`: audience presentation receives immediate GPU frame dispatch, while dashboard preview readback is rate-limited to ~15 FPS (~66ms), skipping expensive CPU copies when not due.
  - Added user toggle `EnableGpuPresentation` in `SettingsViewModel` and `SettingsPage.xaml` (defaulting to `false` for initial evaluation).
  - Extended performance telemetry: tracks `GpuFramesCopied`, `GpuFramesSubmitted`, `GpuPresentsCompleted`, `PreviewReadbacks`, `GpuRenderFailures`, and `SoftwareFallbackActivations`.
  - Added unit test suite in `GpuPresentationPipelineTests.cs` and `PerformanceMetricsServiceTests.cs` (490 automated tests passing).

## [v1.5.0 — Lightweight Performance & Adaptive Rendering] - 2026-10-20

### Release (chore / release / packaging)
- **Community Governance Setup & Maintainer Tooling (`.github/`, `SECURITY.md`, `CONTRIBUTING.md`, `docs/`)**:
  - Authored `SECURITY.md` defining supported versions, 100% offline security architecture, private vulnerability reporting, and policy boundaries (no bug bounty, no response guarantees).
  - Authored `CONTRIBUTING.md` requiring all community contributions to arrive via Pull Requests, reserving sole merge and release authority with `@jczamora-git`, and defining Clean Architecture and 480+ unit test gates.
  - Added `.github/CODEOWNERS` assigning primary repository ownership and review authority to `@jczamora-git`.
  - Added GitHub Issue Forms in `.github/ISSUE_TEMPLATE/` (`bug_report.yml`, `feature_request.yml`, `config.yml`), verified against strict YAML validation.
  - Added `.github/pull_request_template.md` with layer boundary impact checks, test verification checklist, and privacy compliance.
  - Authored `docs/MAINTAINER_GUIDE.md` detailing maintainer authority, review protocols, release checklists, and explicit documentation of manual GitHub settings (Branch rulesets, Private vulnerability reporting, Actions workflow permissions).
  - Updated `README.md` with concise Contributing and Security references and installer/portable download options.
- **Installer SmartScreen & Authenticode Code Signing Readiness (`installer/`)**:
  - Implemented production Authenticode code-signing engine (`installer/sign-target.ps1`, `installer/sign-file.cmd`) utilizing Windows SDK `SignTool`, SHA-256 digests (`/fd SHA256`), and RFC 3161 trusted timestamping (`/tr http://timestamp.digicert.com /td SHA256`) with automatic fallback to Sectigo.
  - Configured Inno Setup script (`installer/SwitchCast.iss`) with conditional `SignTool=standard` and `SignedUninstaller=yes` to sign uninstaller and setup wizard executable.
  - Enhanced `installer/build-installer.ps1` with optional `-Sign` workflow, supporting Windows Certificate Store (CurrentUser/LocalMachine) and PFX files with password masking.
  - Added `-CheckSignatureOnly` mode to inspect Authenticode signature status of application binaries and installer.
  - Added strict signature verification gate (`signtool verify /pa /v`), failing production builds if signing or verification fails.
  - Preserved unsigned local development build workflow (`.\installer\build-installer.ps1`), clearly labeling unsigned development artifacts vs production-signed releases.
  - Documented SmartScreen cloud reputation mechanics, publisher identity, and code signing options (SignPath Foundation, Azure Trusted Signing, Commercial OV with HSM, Microsoft Store MSIX) in `installer/README.md` and `docs/releases/v1.5.0.md`.
- **v1.5.0 Windows Installer Wizard & GitHub Re-Release Automation**:
  - Authored Inno Setup 6 packaging system (`installer/SwitchCast.iss`, `installer/build-installer.ps1`, `installer/README.md`) generating standalone setup wizard `SwitchCast-Setup-v1.5.0-x64.exe` (42.37 MB).
  - Updated release workflow `.github/workflows/release.yml` to automatically provision Inno Setup, build the installer, and publish both the setup wizard and standalone portable zip archive.
  - Updated release documentation in `docs/releases/v1.5.0.md` highlighting setup wizard installation, Buy me a coffee link, and 480 test matrix.
- **v1.3.0 GitHub Release Publishing**:
  - Created and pushed annotated git tag `v1.3.0` pointing to commit `8bc358f21d832be4bf1f53326d0d007276f7ce5a`.
  - Triggered and verified successful GitHub Actions `Build & Release SwitchCast` workflow run (run ID `39408321410`).
  - Published official GitHub Release `SwitchCast v1.3.0` with markdown release notes (`docs/releases/v1.3.0.md`), `SwitchCast-v1.3.0-win-x64.zip`, and `SwitchCast-v1.3.0-win-x64.sha256`.
- **v1.5.0 & v1.4.0 Release Packaging**:
  - Published and packaged standalone distributions `SwitchCast-v1.4.0-win-x64.zip` and `SwitchCast-v1.5.0-win-x64.zip` with verified SHA-256 checksums.
  - Authored official release notes in `docs/releases/v1.4.0.md` and `docs/releases/v1.5.0.md`.
  - Bumped project versions in `SwitchCast.csproj`, `app.manifest`, `SettingsViewModel.cs`, and `README.md`.
  - Created annotated release git tags `v1.4.0` and `v1.5.0`.

### Added (feat / installer / packaging / ui / sidebar)
- **SwitchCast v1.5.0 Windows Installation Wizard (`installer/SwitchCast.iss`, `installer/build-installer.ps1`, `installer/README.md`)**:
  - Implemented professional, branded standalone setup wizard (`SwitchCast-Setup-v1.5.0-x64.exe`, 42.37 MB) utilizing Inno Setup 6 with LZMA2/ultra64 solid compression.
  - Established permanent fixed application identity `AppId={{E5D91C08-36D4-4B7E-9721-7B32F7FEA780}}` for clean future in-place upgrades without duplicate uninstall records.
  - Implemented per-user default installation (`%LOCALAPPDATA%\Programs\SwitchCast`) requiring no administrator UAC elevation for standard users, with optional elevation dialog for machine-wide setup.
  - Implemented running process watchdog using WMI (`IsAppRunning`), prompting presenters to cleanly close SwitchCast without force-killing active sessions.
  - Guaranteed user data preservation: user settings (`settings.json`), music playlists (`music_playlists.json`), and diagnostic logs under `%LOCALAPPDATA%\SwitchCast` are never touched or deleted during upgrades or uninstallation.
  - Created automated build pipeline `build-installer.ps1` that publishes self-contained WinUI 3 binaries, validates payload integrity, executes Inno Setup compiler, and computes SHA-256 checksums.
  - Authored comprehensive installer maintenance guide in `installer/README.md`.
- **Main Sidebar 'Buy me a coffee' Link (`MainWindow.xaml`, `MainWindow.xaml.cs`, `MainViewModel.cs`)**:
  - Added minimal `NavigationViewItem` inside `<NavigationView.FooterMenuItems>` positioned directly above the Settings item.
  - Features Segoe MDL2 Cafe glyph `&#xEC32;` in coral accent (`{ThemeResource AppAccentBrush}`), two-line label (12px "Buy me a coffee" + 10px "Support development"), and subtle external-link icon `&#xE8A7;`.
  - Configured with `SelectsOnInvoked="False"` so clicking does not select the item or navigate away from the current page.
  - Invokes `OpenCoffeeLinkCommand` opening `https://paypal.me/itsjczamora` in the default browser without interrupting presentations, music, or SwitchDeck.
  - Preserves standard WinUI 3 hover states, light/dark theme brushes, collapsed icon-only rendering, keyboard focus navigation, screen-reader accessibility (`AutomationProperties.Name`), and hover tooltip.
  - Added automated unit test suite `MainViewModelTests.cs` (4 passing tests).
- **Live Performance Telemetry UI Monitor (`SettingsPage.xaml`, `SettingsViewModel.cs`)**:
  - Implemented live performance telemetry panel directly within `Settings > Performance` when `EnablePerformanceDiagnostics` is toggled on.
  - Displays real, measured metrics:
    - **Resource Usage**: Process CPU usage (%) via `Process.TotalProcessorTime` normalized across all logical cores, physical working-set memory (MB), and transparent notification that per-process GPU % is not supported in user-mode without ETW tracing (preserving zero-overhead offline privacy without fabricating numbers).
    - **Presentation & Capture**: Live Presentation Output FPS (`Direct3D11PresentationRenderer`), Live Preview FPS (`Direct3D11PreviewRenderer`), Dropped/Superseded Frame Counter, Presentation Startup Latency (ms), and Last Source Switch Latency (ms).
    - **Graphics & D3D11 Pipeline**: Active backend description, hardware vs software WARP indication, detected DXGI primary adapter, D3D11 device reset count, and pipeline recovery health status.
  - Implemented authoritative idle states: Output FPS displays "Not Presenting" when presentation is stopped; Preview FPS displays "Idle" when not previewing; latencies display "Not Available" when unmeasured; GPU displays "Not Initialized" when uninitialized.
  - Implemented lightweight 1-second `DispatcherQueueTimer` bound to page lifecycle (`Loaded`, `Unloaded`) and Performance tab selection (Category 6), stopping sampling when navigating away to prevent CPU/memory spikes or memory leaks.
  - Implemented responsive layout using `VisualStateManager` (`AdaptiveTrigger MinWindowWidth="720"`): 2 columns on wide screens, stacked single-column on narrow screens with no horizontal scrollbar or overflow.
  - Added compact "Performance Monitor is Idle" placeholder card when telemetry is disabled.

### Fixed (sources / dropdown / lifecycle / invalid-hwnd / d3d11-reset)
- **Sources Category Synchronization & Collapsed Dropdown Label**:
  - Fixed blank category ComboBox when collapsed and unexpected default selection of Cameras.
  - Introduced stable `SourceCategoryOption` model (`Models/SourceCategoryOption.cs`) with observable `DisplayText = $"{Name} ({Count})"`.
  - Initialized `SelectedCategoryIndex = 1` (`Application Windows`) by default on fresh application sessions, displaying discovered application windows automatically.
  - Bound `CategoryComboBox` in `Views/SourcesPage.xaml` to `CategoryOptions` with `SelectedItem="{x:Bind ViewModel.SelectedCategoryOption, Mode=TwoWay}"` and `DisplayMemberPath="DisplayText"`.
  - Moved `ViewModel` assignment before `InitializeComponent()` in `Views/SourcesPage.xaml.cs` to guarantee binding initialization during page load.
  - Preserves category selection across session navigations (Dashboard <-> Sources) via singleton `SourcesViewModel` lifetime.
  - Hardened `ApplyFilter()` switch to default safely to Application Windows (`_ => _allWindows`), preventing invalid or -1 indices from defaulting to Cameras.
  - Guarded against negative or out-of-range indices in `OnSelectedCategoryIndexChanged`.
- **P0 Invalid Window Handle (`0x80070578`) Teardown Guard**:
  - Fixed `COMException (0x80070578): Invalid window handle` occurring after SwitchDeck Stop & Close.
  - Discovered root cause: presentation stop enqueued `ApplyWindowSizingAndPosition` on `DispatcherQueue` due to `IsActiveSourcePowerPoint` state change. When `CloseDock()` destroyed the HWND immediately afterward, the queued lambda invoked `_appWindow.Resize(...)` on the destroyed handle.
  - Added `_isClosed` flag in `PresenterDockWindow.xaml.cs`, unsubscribing handlers, nulling `_appWindow`, zeroing `WindowHandle = IntPtr.Zero`, and adding `IsWindow` checks.
  - Protected `PresenterDockConfirmationWindow.xaml.cs` and `PresentationWindow.xaml.cs` with zeroed handles and nulled `_appWindow` on window closure.
- **Direct3D 11 Reset Diagnostics & Device Recovery**:
  - Eliminated 6 false "Direct3D 11 device reset event recorded." warnings logged during capability probing/startup before presentation.
  - Refactored `SetRenderingMode()` in `Direct3D11DeviceProvider.cs` to avoid calling `ResetDevice()` and only recreate the device when an active device mode actually changes.
  - Enhanced `CaptureSessionManager.cs` to log comprehensive diagnostics on genuine device loss (`0x887A0005`, `0x887A0007`, `0x887A0006`) with HRESULT, Operation, Mode, Backend, Generation, RecoveryAttempt, and RecoveryResult without double-counting reset events.

### Added (feat / perf / graphics / directx / adaptive)
- **Hardware Capability Detection Service (`IGraphicsCapabilityService`, `GraphicsCapabilityService`)**:
  - Implemented zero-allocation native DXGI 1.1 COM adapter enumeration (`CreateDXGIFactory1`, `EnumAdapters1`, `DXGI_ADAPTER_DESC1`).
  - Probes physical/virtual graphics adapters, dedicated VRAM, shared system memory, vendor ID (Intel, NVIDIA, AMD, Microsoft), and hardware/software flags.
  - Probes Direct3D 11 hardware acceleration and exact feature levels (11.1, 11.0, 10.1, 10.0, 9.3).
  - Probes WARP software rasterizer device creation.
  - Automatically identifies integrated GPUs (iGPUs) based on shared memory architecture to adapt resource profiles without forcing CPU software rendering.
  - Caches capability queries and refreshes when device loss or display topology changes occur.
- **In-Memory Performance Telemetry Service (`IPerformanceMetricsService`, `PerformanceMetricsService`)**:
  - Implemented thread-safe, non-blocking atomic performance counter tracking (`Interlocked.Increment`, `Interlocked.Exchange`, `Stopwatch.GetTimestamp()`).
  - Measures application cold startup duration, presentation startup latency, source switch latency, preview FPS, output FPS, frame drops, queue depth, GPU device reset counts, and process memory.
  - Zero disk logging in hot frame acquisition path.
- **Adaptive Rendering Backend Selection (`RenderingMode`)**:
  - Added user-selectable modes: `Auto (Recommended)`, `Prefer Hardware`, and `Compatibility Mode`.
  - Upgraded `IDirect3D11DeviceProvider` and `Direct3D11DeviceProvider` to initialize Direct3D 11 devices based on selected mode:
    - `Auto`: Prefers hardware acceleration; automatically falls back to WARP software rasterizer if hardware initialization fails.
    - `Prefer Hardware`: Enforces hardware D3D11 device creation; reports exact HRESULT without silent software fallback.
    - `Compatibility Mode`: Directly initializes WARP software rasterizer (`D3D_DRIVER_TYPE_WARP`) for troubleshooting problematic or crashing GPU drivers.
  - Corrected `D3D_DRIVER_TYPE_WARP = 5` in `NativeCaptureMethods.cs` (previously misdeclared as 2).
  - Added `SetRenderingMode(mode)` supporting live backend switching with safe device recreation.
- **Performance Settings Page (`Views/SettingsPage.xaml`, `ViewModels/SettingsViewModel.cs`)**:
  - Added dedicated **Performance & Adaptive Rendering** category (Sidebar index 6, glyph `\uE9E9`).
  - Rendering mode selection `ComboBox` (`Auto (Recommended)`, `Prefer Hardware`, `Compatibility Mode`).
  - 3-card summary strip displaying Active Backend (`ActiveBackendText` & `HardwareAccelerationStatus`), Primary Graphics Adapter (Name & VRAM), and Direct3D Feature Level & Vendor.
  - Adaptive Resource Profile notification banner informing presenter of current GPU profile.
  - In-memory performance diagnostics toggle switch (`EnablePerformanceDiagnostics`).
  - "Refresh Hardware Info" button bound to `RefreshPerformanceDataCommand`.
  - Persisted `RenderingMode` and `EnablePerformanceDiagnostics` in `settings.json`.

### Optimized (perf / capture / pipeline / memory)
- **Direct Native Surface Copying**:
  - Updated `CaptureSessionManager.cs` to copy surfaces directly with `BitmapAlphaMode.Premultiplied` in a single native pass via `SoftwareBitmap.CreateCopyFromSurfaceAsync(surface, BitmapAlphaMode.Premultiplied)`.
  - Completely bypassed the secondary `SoftwareBitmap.Convert(...)` allocation and copy loop, saving ~8.3 MB per frame at 1080p and preventing unified memory bus thrashing on integrated GPUs.
- **Self-Healing Device Loss Recovery**:
  - Added automatic device-loss recovery in `CaptureSessionManager.cs` handling `DXGI_ERROR_DEVICE_REMOVED` (`0x887A0005`), `DXGI_ERROR_DEVICE_RESET` (`0x887A0007`), and `DXGI_ERROR_DEVICE_HUNG` (`0x887A0006`).
  - Automatically resets `_deviceProvider`, increments metrics, and recreates `Direct3D11CaptureFramePool` without closing or recreating `MainWindow` or `SwitchDeck`.
  - In `CaptureCoordinator.cs`, wired device reset and single recovery retry if capture start fails in `Auto` mode.

### Tests & Verification (test / build / quality-gates)
- **463 Passing Tests**: Expanded automated test suite from 443 to 463 tests (+20 new tests across `GraphicsCapabilityServiceTests`, `PerformanceMetricsServiceTests`, `Direct3D11DeviceProviderTests`, and `SettingsViewModelTests`).
- **Clean Compiler Validation**: Debug x64 and Release x64 builds verified with 0 warnings and 0 errors.

---

## [v1.4.0 — Fix Playlist Refresh After Import] - 2026-10-20

### Fixed (fix / ui / music / playlists / threading)
- **Automatic Refresh After Audio Import**:
  - Resolved WinUI 3 `ObservableCollection` cross-thread marshaling failure where `BackgroundMusicService.AddTracksAsync` added tracks on a worker thread after async metadata reading.
  - Added UI thread marshaling (`RunOnUIThreadAsync`) with `IUIThreadDispatcher` integration so `playlist.Tracks.Add(t)`, `playlist.NotifyTracksChanged()`, and `PlaylistChanged` execute synchronously on the WinUI 3 UI thread before import completes.
  - Replaced static `Tracks.Count` binding in `MusicLibraryPage.xaml` playlist template with observable `{x:Bind TrackCountText, Mode=OneWay}`, ensuring left navigation playlist counts update immediately upon import.
  - Fixed import status message in `MusicLibraryViewModel.cs` to accurately report the number of newly added tracks and target playlist name (e.g. `Imported 3 track(s). Added to "Default Playlist".`), or inform when files are already in the playlist (`Selected audio files are already in this playlist.`).
  - Added in-place reconciliation in `BackgroundMusicService.LoadPlaylistsAsync()` to match existing playlists and tracks by ID/path, preventing destructive object recreation, preserving `CurrentTrack` references, and never interrupting active music playback.

### Added (feat / ui / music / playlists)
- **Mini Refresh Button & Progress Ring**:
  - Added a compact refresh button (`\uE72C`, `SubtleButtonStyle`, 24x24) beside the PLAYLISTS heading in `MusicLibraryPage.xaml`.
  - Added subtle loading indicator (`ProgressRing`, 14x14) active during library reloads.
  - Bound to `MusicLibraryViewModel.RefreshPlaylistsCommand`, which reloads authoritative playlists from disk, preserves the currently selected playlist and track by ID, and provides non-intrusive `StatusMessage = "Playlists reloaded."`.
  - Added `TrackCountText` to `MusicPlaylist` with automatic notification on `NotifyTracksChanged()`.

### Tests & Verification (test / build / quality-gates)
- **443 Passing Tests**: Expanded automated test suite from 438 to 443 tests (+5 new tests covering `RefreshPlaylistsAsync`, duplicate imports, in-place reconciliation, and `TrackCountText` property notifications).
- **Clean Compiler Validation**: Debug x64 and Release x64 builds verified with 0 warnings and 0 errors.

---

## [v1.4.0 — Responsive Sources Page Refinement] - 2026-10-20

### Added (feat / ui / responsive / sources)
- **Application Windows Default Category**:
  - Configured `SourcesViewModel.SelectedCategoryIndex = 1` (Application Windows) as the default selected category when opening the Sources page.
  - Preserves user category selection when navigating between pages during the current session via singleton ViewModel lifecycle.
- **4-Area Page Hierarchy & Responsive Layout**:
  - Implemented 4-part hierarchy: Header (Title, description, actions), Dedicated Search & Filter Toolbar, Source Results, and Queue Summary Footer in `Views/SourcesPage.xaml`.
  - Responsive 3-tier layout measured against available page width (`UpdateResponsiveLayout`):
    - `Wide (>=840px)`: Single-row toolbar with search, 210px category dropdown, and Queued Only checkbox; header actions right-aligned; hotkey hint visible in queue summary footer.
    - `Medium (560-839px)`: Header actions wrap below title; search occupies full row; category dropdown and Queued Only occupy second row; hotkey hint collapsed.
    - `Narrow (<560px)`: Header actions wrap; search, category dropdown, and Queued Only stack vertically.
    - Preserves full readability and accessibility down to 895x690 windowed mode without horizontal scrolling.
- **Queued Only Filter**:
  - Added `ShowQueuedOnly` observable property in `SourcesViewModel.cs` and compact checkbox in toolbar.
  - Filters displayed sources to only currently queued presentation items without modifying presentation queue or active On Air source.
- **Polite Import Notifications**:
  - Implemented `HasImportNotice`, `ImportNoticeMessage`, and `ViewImportedSourceCommand` in `SourcesViewModel.cs`.
  - When PowerPoint or media is imported while active category or search query excludes it, shows non-intrusive `InfoBar` with a "View" button that adjusts category/search on user action rather than silently clearing search or forcing navigation.
- **Queue Summary Footer & Search Feedback**:
  - Added `QueueSummaryText` displaying `{count} sources queued` and search feedback text (`{count} results`) when filtering.

### Fixed (fix / ui / concurrency)
- **Selection Sync Re-Entrancy**:
  - Guarded `item.IsSelected` synchronization in `ApplyFilter()` with `_isSyncingSelection = true`, preventing item property changes from firing recursive filter passes or double-adding sources to presentation state.

### Tests & Verification (test / build / quality-gates)
- **437 Passing Tests**: Added unit tests for Queued Only filtering, QueueSummaryText formatting, search results feedback, tailored empty states, and polite import notice with View action. All 437 tests passing.
- **Zero Compiler Warnings/Errors**: Both Debug x64 and Release x64 builds verified clean (0 warnings, 0 errors).

---

## [v1.4.0 — UI & Playback Stability Recovery] - 2026-10-20

### Fixed (fix / ui / playback / transport / concurrency)
- **Immediate Import Refresh**:
  - `SourcesViewModel.AddPowerPointAsync`: Automatically selects PowerPoint category (or All Sources), clears search queries that would filter imported presentations, and refreshes `DisplayedSources` and category counts immediately on `DispatcherQueue`.
  - `MusicLibraryViewModel.SelectedPlaylistTracks`: Updated return type to `ObservableCollection<MusicTrack>`, ensuring WinUI `ListView` receives real-time collection mutation notifications on `DispatcherQueue` without needing page navigation or manual refresh.
- **Audio Stutter and 1-Second Rewind**:
  - Eliminated slider position feedback loop in `DashboardViewModel.cs` where two-way binding on `MusicPositionSeconds` triggered programmatic seek callbacks on every 250ms timer tick when Slider snapped floating values, constantly flushing the MediaPlayer audio buffer and causing 1-second skips.
  - Decoupled timer progress updates from seeking; seeking is now strictly restricted to genuine user scrubbing (`_isMusicScrubbing` via `PointerPressed` and `PointerCaptureLost`).
  - Added 50ms deduplication guard and structured diagnostic logging in `BackgroundMusicService.Seek`.

### Refactored (refactor / ui / xaml / responsive)
- **Redesigned Sources Filter**:
  - Replaced horizontal radio buttons with a compact category selector dropdown (`ComboBox`) featuring all 6 categories with live counts: All Sources, Application Windows, Displays & Monitors, Media Files, PowerPoint, Cameras.
  - Paired with a dedicated full-width search `TextBox` featuring an inline clear-search action button.
  - Responsive at narrow window sizes (895x690, 1024x768) and maximized (1920x1080) without horizontal clipping.
- **Enhanced Search Filtering**:
  - Real-time case-insensitive partial matching across source title, process name, process path, media file path, PowerPoint presentation path, monitor device name, and camera device ID.

### Added (feat / ui / deck / music)
- **SwitchDeck Direct Song Picker**:
  - Added bounded scrollable track list (`ListView` with `MaxHeight="115"`) inside the Music popup of `PresenterDockMenuWindow.xaml`.
  - Displays track title, duration, playing indicator, and one-click play action.
  - Allows direct song selection while presenting without interrupting PowerPoint, Camera, Video, or window capture.
- **Music Library UI Refinement**:
  - Added direct play button to each track row to play exact tracks directly, regardless of shuffle state.
  - Added green speaker playing indicator (`\uE767`) bound to `PlayingIndicatorVisibility` on actively playing tracks.
  - Added full file path hover tooltips on track titles.
- **Targeted Playback Diagnostics**:
  - Structured diagnostics in `BackgroundMusicService` and `MediaPresentationService` recording `TrackStarted`, `MediaOpened`, `MediaEnded`, `MediaFailed`, `PlaybackStateChanged`, `RepeatModeChanged`, `ShuffleChanged`, player initialization/disposal, and `Seek` requests (recording request source, previous position, requested position, track ID, sequence number, and thread ID).

### Tests & Verification (test / build / quality-gates)
- **432 Passing Tests**: Automated unit tests passing across all test fixtures (100% pass rate).
- **Zero Compiler Warnings/Errors**: Both Debug x64 and Release x64 builds verified clean (0 warnings, 0 errors).

---

## [v1.4.0 — Diagnostics & Logs UX Rework] - 2026-10-19

### Fixed (fix / ui / ux / diagnostics / settings)
- **Removed Dashboard Crash Recovery Banner**:
  - Eliminated intrusive recovery `InfoBar` from `DashboardPage.xaml` and its code-behind event handlers.
  - Removed `CheckForPreviousCrash()` query from `DashboardViewModel.cs` constructor, preventing historical disk incident records from popping up as crash banners on repeated restarts.
- **Centered Error Report Dialog**:
  - Configured `ErrorReportDialog.xaml` with `Width="580"`, `MinWidth="480"`, `MaxWidth="640"`, `HorizontalAlignment="Center"`, and `VerticalAlignment="Center"`.
  - Parented dialogs to `App.MainWindowInstance.Content.XamlRoot` ensuring consistent center alignment within `MainWindow`.
  - Resolved native HWND via `App.MainWindowInstance` for file save picker operations.

### Added (feat / diagnostics / settings / mvvm)
- **Centralized Diagnostics & Logs in Settings**:
  - Renamed Category 5 to "Diagnostics & Logs" in `Views/SettingsPage.xaml`.
  - Added header, description, and 3-card summary overview (Recent Incidents, Last Recorded Error, and Log Storage Location).
  - Implemented clean empty state ("No errors recorded") when no unhandled incidents exist.
  - Rendered incident history items with severity badges, component badges, incident ID, hex HRESULT, formatted timestamp, error title, and technical operation details.
  - Added confirmation `ContentDialog` before executing history purge.
- **Disk History Loading in `ErrorReportingService`**:
  - Enhanced `ErrorReportingService.GetRecentIncidents()` to read up to 10 stored `incident-*.json` files from disk, deduplicated with in-memory incidents, and sorted newest first.
  - Historical reports remain preserved on disk and accessible in Settings without intrusive startup popups.

### Tests & Verification (test / build / quality-gates)
- **429 Passing Tests**: All unit tests passing in `ErrorReportingServiceTests.cs`, `DashboardViewModelTests.cs`, and existing suites (100% pass rate).
- **Zero Compiler Warnings/Errors**: Both Debug x64 and Release x64 builds verified clean (0 warnings, 0 errors).

---

## [v1.4.0 — Music Library, Playlist Navigation, Startup Crash Fix & Incident Report UI Polish] - 2026-10-19

### Fixed (fix / ui / xaml / bindings / startup)
- **Resolved Dashboard Startup Crash (`COMException 0x80004005` in `LookupConverter`)**:
  - Eliminated missing `{StaticResource BoolToAccentBrushConverter}` dynamic converter reference on `DashboardPage.xaml`'s `IsMusicShuffleEnabled` binding.
  - Replaced with direct `Opacity="{x:Bind ViewModel.MusicShuffleOpacity, Mode=OneWay}"` and static `{ThemeResource AppAccentBrush}`, eliminating native WinRT `ResourceDictionary::Lookup` `E_FAIL` errors during initialization.
- **Fixed Incident Report Field Mapping**:
  - Sanitized `Active Source` field to `"None"` when null, empty, or corrupted by exception text, preventing `HResult=0x80004005, Message=Unspecified error` from leaking into presentation source metadata.
  - Correctly mapped `Error Code` to hex HRESULT (`0x80004005`).
- **Incident Report UI Polish**:
  - Redesigned `Views/Dialogs/ErrorReportDialog.xaml` to center within `MainWindow`.
  - Wrapped action buttons to prevent width overflow and clipping of the "Copy Report" button.
  - Relocated copy/save feedback into a non-overlapping bottom `InfoBar` so dialog content remains legible.
  - Collapsed Technical Details by default with scrollable diagnostic container.
  - Added persistence task synchronization and retry deletion to `ErrorReportingService` ensuring atomic log rotation and history clearance.

### Added (feat / music / library / navigation / mvvm)
- **Dedicated Music & Playlists Page & Navigation**:
  - Added "Music & Playlists" navigation item (`\uE8D6`) to `MainWindow.xaml` NavigationView.
  - Created `MusicLibraryPage.xaml`, `MusicLibraryPage.xaml.cs`, and `MusicLibraryViewModel.cs`.
  - Added `INavigationService.NavigateToMusicLibrary()` allowing navigation between Dashboard, Sources, Music & Playlists, and Settings without interrupting live presentation or background music playback.
- **Native Audio File Import**:
  - Implemented multi-file audio import using `Win32MediaPickerService` initialized with `MainWindow` HWND.
  - Supported audio formats: `.mp3`, `.wav`, `.m4a`, `.aac`, `.wma`.
  - Validated track uniqueness by full canonical file path, allowing files with identical names across different directories while preventing duplicate library entries.
  - Handled user cancellation gracefully without error banners.
- **Playlist Management & Persistence**:
  - Supported full playlist lifecycle: Create, Rename, Delete, Set Active, Add/Remove tracks, and Up/Down track reordering.
  - Reused existing Default Playlist singleton without redundant creation.
  - Preserved playlist configuration and playback settings across application restarts.
  - Added `MissingBadgeVisibility` on `MusicTrack` to gracefully flag missing or moved audio files without crashing.
- **Two-Way SwitchDeck Synchronization**:
  - Added "Manage Playlists" button in SwitchDeck music popup (`Views/PresenterDockMenuWindow.xaml`), activating `MainWindow` and navigating to `MusicLibraryPage` without restarting playback or interrupting live presentation.
  - Synchronized playlist renames, additions, deletions, and active selection between SwitchDeck and Music Library in real time.
- **Streamlined Dashboard Music Section**:
  - Replaced full playlist editor on `DashboardPage.xaml` with a compact playback overview and direct "Manage Playlists" shortcut.

### Tests & Verification (test / build / quality-gates)
- **426 Passing Tests**: Unit tests in `SwitchCast.Tests/ViewModels/MusicLibraryViewModelTests.cs`, `ErrorReportingServiceTests.cs`, `PresenterDockViewModelTests.cs`, and all existing suites passing (100% pass rate).
- **Zero Compiler Warnings/Errors**: Both Debug x64 and Release x64 builds verified with 0 warnings and 0 errors.

---

## [OBS-Inspired Lightweight Performance Audit] - 2026-10-19

### Documentation & Architecture Audit (docs / performance / architecture / capture / direct3d)
- **Completed Comprehensive Performance Audit (`docs/PERFORMANCE_OPTIMIZATION_PLAN.md`)**:
  - Analyzed current screen capture, preview rendering, webcam capture, PowerPoint slide display, and video playback pipelines.
  - Studied production patterns from OBS Studio (`winrt-capture.cpp`, `libobs-d3d11/`, `video-io.c`, `window-capture.c`, `obs-audio-controls.c`) without copying GPL code.
  - Categorized findings into Confirmed Defects (GPU-to-CPU-to-GPU frame roundtrips, CPU-bound NV12 conversions, synchronous slide decodes), Likely Bottlenecks, Untested Hypotheses, and Future Improvements.
  - Defined Adaptive Rendering Architecture with `AUTO`, `HARDWARE`, and `COMPATIBILITY` modes, fully accommodating integrated Intel/AMD GPUs alongside discrete graphics.
  - Formulated source-specific fallback matrix and technical limitation documentation for window occlusion, minimized windows, and hybrid multi-GPU laptops.
  - Preserved strict Video vs Background Music dual-player isolation.
  - Established a 16-metric empirical benchmark plan across Low-End, Mid-Range, and High-End hardware tiers.
  - Defined 4-phase incremental implementation roadmap; deferred all code changes to future phases.
- **Verification Gates Preserved**:
  - 411 unit and contract tests passing (100% pass rate).
  - Debug x64 and Release x64 builds verified with 0 warnings and 0 errors.

---

## [Dual-Player Isolation Guards & Mandatory Regression Matrix] - 2026-10-19

### Added (feat / audio / media / music / isolation / test)
- **Strict Dual-Player Service Isolation**:
  - `MediaPresentationService` and `BackgroundMusicService` operate as independent playback systems, each owning a distinct native `MediaPlayer` instance.
  - Zero shared `MediaPlayer` instances, `MediaSource` objects, mutable state, or disposal ownership.
- **Strict Command Ownership**:
  - Video controls exclusively command `MediaPresentationService` (`ToggleVideoPlaybackCommand`, `RestartVideoCommand`, `SeekBackward10Command`, `SeekForward10Command`, `ToggleMediaMuteCommand`, `StartScrubbing`, `CompleteScrubbing`).
  - Music controls exclusively command `BackgroundMusicService` (`ToggleBackgroundMusicPlayPauseCommand`, `NextBackgroundMusicTrackCommand`, `PreviousBackgroundMusicTrackCommand`, `ToggleBackgroundMusicShuffleCommand`, `CycleBackgroundMusicRepeatModeCommand`, `ToggleBackgroundMusicMuteCommand`, `StartMusicScrubbing`, `CompleteMusicScrubbing`).
  - Source switching (`NextSourceCommand`, `PreviousSourceCommand`, `SwitchSourceCommand`) and PowerPoint slide commands remain strictly decoupled from background music track transport.
- **Independent State and Settings Persistence**:
  - Video properties (`IsVideoPlaying`, `IsVideoPaused`, `IsVideoEnded`, `Position`, `Duration`, `Volume`, `IsMuted`) and Music properties (`IsPlaying`, `IsPaused`, `CurrentTrack`, `CurrentPlaylist`, `RepeatMode`, `IsShuffleEnabled`, `Position`, `Duration`, `Volume`, `IsMuted`) maintain independent state pipelines and notifications.
  - Video volume and mute persist via `settings.json`; music volume, mute, and playlists persist via `playlists.json`.
  - Added `BackgroundMusicVolume` and `IsBackgroundMusicMuted` to `UserSettings` and added explicit isolated persistence methods `SetMediaVolumeAsync`, `SetMediaMutedAsync`, `SetBackgroundMusicVolumeAsync`, and `SetBackgroundMusicMutedAsync` to `IApplicationSettingsService`.
- **Independent Playback Lifecycle**:
  - Source switching (`Window -> Video -> PowerPoint -> Camera -> Video`) never stops, resets, or recreates background music.
  - Music track changes never reset the On Air presentation source.
  - Video pause != music pause; music pause != video pause.
  - Video ended != advance music; music ended != advance presentation sources.
  - Coordinated strictly through the explicit `StopPresentationAsync` session-stop policy in `PresentationCoordinator`.
- **Mandatory 16-Test Regression Matrix**:
  - Added `SwitchCast.Tests/Services/DualPlayerIsolationTests.cs` covering all 16 specified tests (TEST 1 through TEST 16).
  - Test suite expanded from 395 to 411 passing tests (100% pass rate).
  - Debug x64 and Release x64 compilation verified with 0 warnings and 0 errors.

---

## [Startup Termination Hotfix — COMException 0x80004005 Fixed] - 2026-10-19

### Fixed (fix / winui / xaml / startup / bindings / diagnostics)
- **Eliminated Fatal Startup `COMException` (`0x80004005` `E_FAIL`)**:
  - **Identified Root Cause**: In `Views/DashboardPage.xaml`, references to missing static resource converters `{StaticResource BoolToAccentBrushConverter}` and `{StaticResource InvertedBoolToVisibilityConverter}` caused WinUI 3 XAML compiled bindings during `Loading` (`Bindings.Initialize()`) to query native COM `ResourceDictionary::Lookup` on the UI ASTA message loop. Missing resources throw native COM `E_FAIL` (`0x80004005`), which escaped as an unhandled terminating exception with exit code `-1` (`0xFFFFFFFF`).
  - **Replaced with Strongly-Typed ViewModel Properties & Method Binding**:
    - Added `EmptyPlaylistVisibility` and `PlaylistTracksVisibility` to `DashboardViewModel`.
    - Added `MusicShuffleOpacity` and `MusicRepeatOpacity` to `DashboardViewModel` with `ThemeResource AppAccentBrush`.
    - Replaced `InvertedBoolToVisibilityConverter` in `DataTemplate` with statically-qualified compile-time method binding `{x:Bind views:DashboardPage.InvertBoolToVisibility(IsAvailable), Mode=OneWay}`.
- **Synchronous Crash Telemetry Flush**:
  - Hardened `App.OnUnhandledException` to call `SwitchCastDiagnostics.LogCritical(...)` instead of `LogException`.
  - Updated `ErrorReportingService.FlushCriticalIncident(...)` to synchronously append full exception type, hex HRESULT, message, thread ID, and stack trace to the daily log file before returning, preventing log loss on immediate process termination.
- **Quality Gates**:
  - 395 unit tests passing (100% pass rate).
  - 3-cycle automated native Windows launch, verification, and clean close verified.
  - Native Release x64 binary execution verified: `PID=24940, HWND=462294, Responding=True`.

---

## [Critical Dock Close & Application Exit Hotfix] - 2026-10-16

### Fixed (fix / presenter-dock / window-lifetime / access-violation / winui / activation / test)
- **Eliminated Native `AccessViolationException` (`0xC0000005`) on Presenter Dock Stop & Close**:
  - **Decoupled Win32 HWND Ownership**: Removed `SetWindowLongPtr(GWLP_HWNDPARENT, ownerHwnd)` from `PresenterDockConfirmationWindow.xaml.cs`. Topmost z-order is cleanly and independently maintained via `OverlappedPresenter.IsAlwaysOnTop = true` and `WS_EX_TOOLWINDOW` without Win32 child/owner tearing during dock window destruction.
  - **Sequential Confirmation Window Teardown**: Updated `Dismiss(bool confirmed)` to close the confirmation window immediately and resolve the task completion source on `Closed` using `TaskCreationOptions.RunContinuationsAsynchronously`. This guarantees the confirmation window is completely closed and dismantled before `StopPresentationAsync` or `CloseDock` starts.
  - **Preserved `MainWindow` and `SwitchCast.exe` Process**: Verified that `MainWindow` receives no close requests during dock closure and stays running on the Control Dashboard.
- **Prevented Duplicate `MainWindow` Activation**:
  - Removed redundant `_dockService.ShowDashboard()` call from `PresenterDockViewModel.CloseDockAsync()` when an active presentation is being stopped.
  - `StopPresentationAsync` acts as the single authoritative activator of `MainWindow` and navigates to the Dashboard.
- **Added Window Lifecycle Diagnostics**:
  - Added structured diagnostic logging with HWND, PID, and lifecycle states across `MainWindow`, `PresentationWindow`, `PresenterDockWindow`, and `PresenterDockConfirmationWindow`.
- **Regression Test Coverage**:
  - Added `DockCloseLifecycleHotfixTests.cs` (7 tests covering active cancel, stop & close, dashboard stop, idle dock close, repeated stress cycles, native HWND validity, and shutdown bypass).
  - Total test suite expanded to 379 passing tests (0 failures).

---

## [P0 Native Crash Recovery — AccessViolationException After Stop Presenting] - 2026-10-16

### Fixed (fix / native-crash / winui / direct3d / lifetime / cleanup / concurrency / test)
- **Eliminated Native `AccessViolationException` (`0xC0000005`) in `Microsoft.WinUI.dll`**:
  - **Asynchronous `SetBitmapAsync` Racing Window Destruction**: `Direct3D11PresentationRenderer.Clear()` previously queued an asynchronous delegate `await _softwareBitmapSource.SetBitmapAsync(emptyBitmap)` onto the UI thread while `PresentationWindowService.ClosePresentationWindow()` invoked `Window.Close()`. When native composition executed against the torn-down visual tree of `PresentationWindow`, `Microsoft.WinUI.dll` crashed attempting to write to freed memory.
  - **Explicit Visual Tree Teardown**: Added `Cleanup()` to `PresentationWindow.xaml.cs` (called idempotently on `ClosePresentationWindow` and `Closed`). Detaches `PresentationOutputImage.Source = null`, `PresentationDirectImage.Source = null`, and `PresentationVideoPlayer.SetMediaPlayer(null)` to sever native DComp and MediaPlayer swapchain connections before destroying the window HWND. Unsubscribes `ViewModel.PropertyChanged` and `ThemeChanged`, calls `Bindings.StopTracking()`, and disposes `ViewModel`.
  - **Safe Atomic Generation Clear**: Rewrote `Direct3D11PresentationRenderer.Clear()` to atomically increment `_currentGeneration` and reset `_isProcessingFrame = 0` without queuing asynchronous `SetBitmapAsync(emptyBitmap)` calls into tearing-down visual trees.
  - **Reordered Stop Lifecycle**: In `PresentationCoordinator.ExecuteStopPresentationAsync`:
    1. Cancel camera startup timeout and drain pending camera frames -> stop Camera capture.
    2. Stop Windows Graphics Capture (`StopPreviewAsync`).
    3. Stop PowerPoint live slideshow and clear presentation.
    4. Stop Video and clear Image.
    5. Invalidate render generations (`Clear()`).
    6. Transition presentation status to `Idle`.
    7. Close and clean up `PresentationWindow`.
    8. Activate MainWindow and navigate to Dashboard.
  - **Stop Idempotency**: Guarded `StopPresentationAsync` with `_stopLock` and `_activeStopTask` deduplication. Concurrent calls from Dashboard, Dock, hotkeys, or manual window close await the same single task.
  - **Expected TaskCanceledException Classification**: Explicitly caught `OperationCanceledException` (including `TaskCanceledException`) in `Direct3D11PresentationRenderer` and `Direct3D11PreviewRenderer`, logging as normal lifecycle cancellation without generating false error incidents.
  - **Eliminated Duplicate Dashboard Activation**: Fixed Presenter Dock close to only invoke secondary `ShowDashboard()` when closing while idle; when closing while presenting, `StopPresentationAsync` acts as the single authoritative dashboard activator.
  - **Regression Test Coverage**: Added `StopLifecycleNativeCrashRecoveryTests.cs` (6 targeted tests verifying source stop order, camera/video/PowerPoint/WGC drainage before window close, and concurrent Stop deduplication). Total test suite expanded to 372 automated tests (100% pass rate).

---

## [Dock Modal & UI Consistency Hotfix] - 2026-10-15

### Fixed (fix / presenter-dock / modal-hosting / win32 / windowing / layout / responsive)
- **Decoupled Centered Presenter Dock Close Modal**:
  - Replaced inline `ContentDialog` inside `PresenterDockWindow` with a dedicated standalone `PresenterDockConfirmationWindow` (`OverlappedPresenter`, `IsAlwaysOnTop = true`, borderless, ToolWindow style).
  - Centered dialog dynamically on the monitor work area where the Presenter Dock is located.
  - Eliminated the dock height expansion hack, non-client caption click interference, and focus deadlocks.
  - Added modal owner window disablement (`EnableWindow`), Escape key cancellation, and proper keyboard navigation (focus on Cancel).
- **Standardized Maximized MainWindow Layout**:
  - Unified `DashboardPage`, `SourcesPage`, and `SettingsPage` with a consistent centered 1160 DIP responsive container (`Grid HorizontalAlignment="Stretch"` hosting `StackPanel MaxWidth="1160" HorizontalAlignment="Stretch" Padding="28,20,28,28"`).
  - Fixed `SettingsPage` category navigation column to 200 DIPs with full flexible detail panel stretching across all categories.
  - Locked card alignment and eliminated horizontal shifting between Settings categories.
- **Official SwitchCast Website Link**:
  - Replaced the General & About repository row with the official website link (`https://switchcast.wasmer.app/`).
  - Added `WebsiteUrl` and `OpenWebsiteCommand` to `SettingsViewModel` with launcher exception resilience.
  - Updated `SettingsViewModelTests` to assert the official website URL.

---

## [Full Stability & Regression Recovery Pass] - 2026-10-15

### Fixed (fix / lifecycle / presenter-dock / crash-watchdog / camera-queue / powerpoint / video-stutter / test)
- **Authoritative Lifecycle Contract (Actions A - D)**:
  - **Action A (Stop Presenting)**: Fully stops active source, releases capture/media/slideshow/camera resources, closes presentation output window, restores and activates `MainWindow`, navigates to Control Dashboard, and preserves process and queue data without duplicate window creation.
  - **Action B (Dock X Confirmation)**:
    - Active presentation triggers modal confirmation dialog: "Stop presentation and close Dock?" with options "Cancel" (preserves dock and live presentation) and "Stop & Close" (stops presentation via `StopPresentationAsync`, closes output window, closes dock, activates Dashboard).
    - Dynamically expands `PresenterDockWindow` bounds to 210 DIPs during confirmation to prevent dialog clipping caused by native `WM_GETMINMAXINFO` height restrictions.
    - Idle dock closes immediately upon X click without confirmation prompt.
  - **Action C (Application Shutdown)**: MainWindow confirmed exit coordinates clean teardown of all secondary windows without dock confirmation or Dashboard reactivation.
  - **Action D (Show/Hide Hotkey)**: Hotkey dock toggle remains non-destructive and never initiates presentation teardown.
- **Diagnostics Crash & Hang Protection**:
  - **Synchronous Critical Flush**: Added `FlushCriticalIncident` to `IErrorReportingService` and `LogCritical` to `SwitchCastDiagnostics`. Terminating exceptions (`AppDomain.UnhandledException` with `e.IsTerminating == true`) write incident files synchronously directly to disk, ensuring diagnostics are persisted prior to process termination.
  - **Proactive UI Hang Watchdog**: Added `UIHangWatchdog` running an independent background timer that monitors WinUI `DispatcherQueue` message loop heartbeats. Emits warnings at 5s latency and critical deadlock incident reports at 15s latency.
  - **Startup Crash Notification**: Added `GetPreviousCrashReports()` and connected it to `DashboardViewModel` to display an InfoBar banner on startup if previous unacknowledged crash incidents exist, with direct action to open `ErrorReportDialog`.
- **Camera Frame Task Observation & Bounded Queue**:
  - Replaced fire-and-forget `_ = _outputRenderer.RenderBitmapAsync(bitmap)` in `PresentationCoordinator.OnCameraFrameArrived` with a sequential, bounded latest-frame-wins asynchronous rendering loop.
  - Superceded frames are immediately disposed via `bitmap.Dispose()` and backpressure is reported via `_cameraCaptureService.NotifyFrameCompleted()`.
  - Render exceptions are caught and reported to diagnostics.
  - Presentation status switches to `Active` only after the first camera frame is rendered successfully.
- **PowerPoint State Retention Across Switches**:
  - Added `UpdateSelectedSource` in `IPresentationStateService` / `PresentationStateService`.
  - Synchronized slide index in `SelectedSources` during slide navigation so switching to Video/Camera and returning to PowerPoint preserves the current slide.
  - Cleared pending camera frames and validated target source before camera rendering to eliminate transition races.
- **Video Playback Performance**:
  - Throttled high-frequency `PositionChanged` dispatches in `MediaPresentationService` to at most 4 times/sec (250ms), preventing UI thread message loop starvation.
- **Quality Gates & Behavior Contracts**:
  - Added `FullStabilityRegressionContractTests.cs` covering Scenarios A-E. Total test suite expanded to **366 automated tests** (100% pass rate).
  - Debug x64 and Release x64 builds compile with **0 errors and 0 warnings**.

---

## [PowerPoint Switching Hotfix & Production Error Diagnostics System] - 2026-10-15

### Fixed (fix / ui-threading / powerpoint-switching / dispatcher / dashboard / mvvm / test)
- **PowerPoint Source-Switching Threading Resolution (COMException 0x8001010E / RPC_E_WRONG_THREAD)**:
  - **Confirmed Root Cause**: In `DashboardViewModel.OnPresentationStatePropertyChanged`, property change events from `PresentationStateService.ActiveSource` arriving from a background worker thread synchronously mutated `SelectedPresentationSource`. Because `SelectedPresentationSource` was two-way bound (`Mode=TwoWay`) to `ComboBox.SelectedItem` in `DashboardPage.xaml`, WinUI attempted to update the native XAML control from off the UI thread, immediately throwing `COMException 0x8001010E (RPC_E_WRONG_THREAD)`. This exception bubbled up out of `SetActiveSource` into `PresentationCoordinator.SwitchPresentationSourceAsync`, which set `Status = Error`, causing the Floating Presenter Dock to display `ERROR` during transitions back to PowerPoint (Demo.pptx -> Video -> Camera -> Demo.pptx).
  - **Remediation**:
    - Dispatched all programmatic `SelectedPresentationSource` and `SelectedPreviewSource` mutations in `DashboardViewModel` onto `DashboardPage`'s owning UI `DispatcherQueue` via `RunOnUIThread(...)`.
    - Implemented reentrancy guard flag `_isSyncingPresentationSource` preventing programmatic synchronization from triggering spurious user-initiated `SelectionChanged` / `SwitchPresentationSourceAsync` transition cascades.
    - Repaired `SwitchPresentationSourceAsync` to eliminate premature return after aligning `SelectedPresentationSource`, ensuring the presentation coordinator actually receives the source switch invocation.
    - Verified all 6 source types (Window, Display, Image, Video, PowerPoint, Camera) transition reliably across 20 continuous cycles with no threading exceptions, no duplicate switches, and persistent presentation state.

### Added (feat / error-reporting / diagnostics / privacy / redaction / winui / settings / test)
- **Production-Ready Error Reporting and Diagnostics Subsystem**:
  - **Central Architecture**: Implemented `IErrorReportingService`, `ErrorReportingService`, `IDiagnosticRedactionService`, `DiagnosticRedactionService`, `IDiagnosticReportBuilder`, and `DiagnosticReportBuilder` registered as singletons in `App.xaml.cs`.
  - **Structured Incident Capture**: Domain model `DiagnosticIncident` captures unique incident IDs (`SC-YYYYMMDD-XXXXXXXX`), UTC timestamp, app version, OS/architecture, error category, severity (`Info`, `Warning`, `Error`, `Critical`), component, operation, HRESULT hex (`0x8001010E`), safe message, stack trace, source transitions, and bounded 100-event recent timeline.
  - **Privacy-First Redaction**: Automatically scrubs Windows usernames (`[USER]`), user profile directories (`%USERPROFILE%`), email addresses (`[REDACTED_EMAIL]`), auth tokens, passwords, and API keys (`[REDACTED_SECRET]`) from all diagnostics before export or display.
  - **Local-Only Bounded Storage**: 100% offline logging directly to `%LOCALAPPDATA%\SwitchCast\Logs` (`switchcast-YYYYMMDD.log`, `incident-<id>.json`, `incident-<id>.txt`) with safe 10-incident file rotation and 30-day log purging. Zero remote telemetry.
  - **Unhandled Exception Resilience**: Wired `AppDomain.CurrentDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException`, and `App.UnhandledException` into the central diagnostics recorder with reentrancy protection.
  - **User-Facing Error Reporting Dialog**: Built `ErrorReportDialog.xaml` (WinUI 3 ContentDialog) featuring friendly error message, incident ID / error code badge, collapsible sanitized technical details, Copy Report (`DataPackage`), Save Report (`FileSavePicker` with fallback to local exports), Report on GitHub (pre-populated sanitized issue template), and Report to Developer (clear indication of unconfigured direct server). Presentation Output window is never interrupted by error modals.
  - **Settings Diagnostics Category**: Added Category 5 ("Diagnostics & Reports") to `SettingsPage.xaml` and `SettingsViewModel.cs` providing log location overview, local privacy notice, recent incident list, incident details inspection, one-click copy, and "Open Logs Folder" via shell execute.
  - **Automated Regression Suite**: Added `ErrorReportingServiceTests.cs` and expanded `PresentationStartupAndThreadingTests.cs`, bringing test count to **353 passing automated tests** (100% pass rate). Both Debug and Release builds compile with 0 errors and 0 warnings.

---

## [PowerPoint & Presenter Dock Regression Hotfix] - 2026-10-15

### Fixed (fix / powerpoint / presenter-dock / lifecycle / layout / threading / test)
- **PowerPoint COM Switching Crash Resolution**:
  - Hardened `CameraCaptureService.StopCaptureInternalAsync` with guarded disposal try/catch blocks logging any WinRT/COM shutdown exceptions via `SwitchCastDiagnostics.LogException` without breaking transition flow.
  - Updated `PowerPointPresentationService.LoadPresentationAsync` to automatically trigger `ImportPresentationAsync(source.FilePath)` if `SlideImagePaths` is empty before going live.
  - Hardened `UpdateSlideImageAsync` in `PowerPointPresentationService` to verify UI `DispatcherQueue` before attempting `BitmapImage` instantiation.
  - Added high-fidelity structured diagnostics with hex HRESULT (`0x{ex.HResult:X8}`), managed thread ID, source ID, source type, and stack trace in `PresentationCoordinator.StartPresentationAsync` and `SwitchPresentationSourceAsync`.
  - Guarded all async commands in `PresenterDockViewModel` (`SwitchSourceAsync`, `NextSourceAsync`, `PreviousSourceAsync`, `PowerPointNextSlideAsync`, `PowerPointPreviousSlideAsync`, `TogglePauseAsync`, `ToggleBlackoutAsync`, `StopPresentationAsync`) with `try / catch` logging via `SwitchCastDiagnostics.LogException`.
- **Centralized Automatic Presenter Dock Startup**:
  - Centralized dock opening in `PresentationCoordinator.StartPresentationAsync`: automatically opens the existing Dock instance once when presentation starts for all 6 source types (Window, Display, Image, Video, PowerPoint, Camera) whenever `AutoOpenPresenterDock != false`.
  - Added `SetDispatcherQueue` to `IPresenterDockService` and `PresenterDockService`, wired from `_mainWindow.DispatcherQueue` in `App.xaml.cs`.
  - Implemented UI thread dispatch marshaling in `PresenterDockService.ShowDock()`, `CloseDock()`, and `ToggleDock()`, guaranteeing thread-safe window instantiation and activation from any thread.
  - Preserved manual close behavior: source switches do not reopen a manually closed dock; stopping and starting a new presentation reopens the dock.
- **Floating Dock PowerPoint Controls & Empty Black Secondary Row Fix**:
  - Moved `ViewModel` assignment and `ViewModel.SetDispatcherQueue(DispatcherQueue)` before `InitializeComponent()` in `PresenterDockWindow.xaml.cs`, and called `Bindings.Update()` immediately after, ensuring WinUI compiled bindings (`x:Bind`) attach to `ViewModel.PropertyChanged`.
  - Added direct typed properties `PowerPointRowVisibility` and `VideoPlaybackRowVisibility` to `PresenterDockViewModel` and bound them directly in `PresenterDockWindow.xaml`.
  - Updated `PresenterDockWindow.OnViewModelPropertyChanged` to trigger `Bindings.Update()` and dynamic window sizing upon changes to `HasSecondaryRow`, `IsActiveSourcePowerPoint`, `IsActiveSourceVideo`, `PowerPointRowVisibility`, or `VideoPlaybackRowVisibility`.
  - Raised `IsActiveSourcePowerPoint`, `IsActiveSourceCamera`, `PowerPointProgressText`, and `DirectImageSource` in `PresentationCoordinator` on `ActiveSource` change.
  - Updated `PresentationViewModel.NotifyAllLayers` to notify `DirectImageSource`, `PresentationImageSource`, and `MediaPlayer`.
- **Automated Regression Suite**:
  - Added `PowerPointDockRegressionTests.cs` (16 new automated tests) covering all 6 source types auto-opening dock, PowerPoint static and Live switching, guarded command safety, and secondary row visibility, bringing total test count to **342 passing automated tests** (0 failures, 0 skipped). Both Debug and Release builds compile with 0 errors and 0 warnings.

---

## [Presentation Pipeline Hotfix] - 2026-10-15

### Fixed (fix / ui-threading / first-source-start / dispatcher / camera / video / test)
- **COMException 0x8001010E (RPC_E_WRONG_THREAD) Resolution**:
  - Introduced `IUIThreadDispatcher` abstraction with `DispatcherQueueAdapter`, `ImmediateUIThreadDispatcher`, and thread-safe registration.
  - Implemented explicit UI dispatcher ownership for `DashboardViewModel` (MainWindow's dispatcher), `PresentationViewModel` (PresentationWindow's dispatcher), `PresenterDockViewModel` (Dock's dispatcher), and `SourcesViewModel`.
  - Marshaled all UI-bound `PropertyChanged` notifications to the respective owning UI threads, preventing worker threads from executing WinUI compiled bindings (`x:Bind`) on `TextBlock.Text`, `Visibility`, `Slider.Value`, etc.
  - Separated video player initialization and state notification in `MediaPresentationService.PlayVideoAsync`, isolating `MediaStateChanged` invocations outside the try-catch block and eliminating false-positive "Failed to play video (0x8001010E)" alerts.
  - Replaced unsafe `if (dispatcher is null) action();` fallbacks across ViewModels and services with safe drops/diagnostics so background worker threads never attempt direct UI mutations.
- **First Queued Source Auto-Start & Authoritative Source Resolution**:
  - Fixed presentation startup so clicking "Start Presenting" with queued sources immediately takes the first queued source live without requiring manual dropdown selection or re-selection.
  - Added `DashboardViewModel.ResolveAuthoritativeStartSource()` prioritizing explicit valid queued selection -> first queued source in `SelectedSources` -> null.
  - Protected `SelectedPresentationSource` against spurious null pushes caused by WinUI `ComboBox` visual template updates.
  - Enhanced `PresentationCoordinator.StartPresentationAsync` to automatically resolve to the first queued item when invoked without explicit source and the current active source is not queued.
  - Enforced idempotency during presentation startup: disabled `CanStartPresentation` while `IsStarting` is true to prevent duplicate startup requests.
- **Automated Regression Suite**:
  - Added `PresentationStartupAndThreadingTests.cs` (16 new automated tests) covering startup target resolution, queue selection priority, duplicate start prevention, off-thread state dispatching, video/camera/PowerPoint first source starts, and video error classification isolation, bringing the total suite to **326 passing unit tests** (0 failed, 0 skipped). Both Debug and Release builds compile with 0 errors and 0 warnings.

---

## [Critical Camera Runtime Hotfix] - 2026-10-15

### Fixed (fix / camera / winrt / direct3d / presentation-coordinator / test)
- **Catch-22 Frame Rejection Deadlock Resolved**:
  - Repaired `PresentationCoordinator.OnCameraFrameArrived` which previously rejected and discarded all incoming camera frames while `Status` was `Starting` (`Status != Active`).
  - Allowed frame processing during both `Starting` and `Active` states.
  - Defined explicit camera transition rules: when the first camera frame is rendered, `Status` transitions from `Starting` to `Active` (LIVE), and the floating dock immediately updates to `LIVE`.
  - Added an 8-second bounded startup timeout (`ArmCameraStartupTimeout` via `CancellationTokenSource`) transitioning to `Error` if the camera stalls or fails to deliver frames.
- **NV12 Format Conversion & COMException Fix**:
  - Explicitly requested `MediaEncodingSubtypes.Bgra8` in `CameraCaptureService.StartCaptureAsync` via `CreateFrameReaderAsync(frameSource, MediaEncodingSubtypes.Bgra8)`, offloading color conversion to native Windows Media Foundation hardware transforms.
  - Eliminated invalid `SoftwareBitmap.Convert(rawBitmap, Bgra8, Premultiplied)` calls on planar `BitmapPixelFormat.Nv12` frames (which threw 30 first-chance `COMException` events/sec in `WinRT.Runtime.dll`).
  - Implemented managed CPU fallbacks (`ConvertNv12ToBgra8`, `ConvertYuy2ToBgra8`) using `CopyToBuffer` and ITU-R BT.601 math, guaranteeing 100% exception-free conversion even if native hardware conversion is unavailable.
  - Added Direct3D surface fallback: if `SoftwareBitmap` is null and `Direct3DSurface` is present, safely copies via `SoftwareBitmap.CreateCopyFromSurfaceAsync(surface, BitmapAlphaMode.Premultiplied)`.
  - In `Direct3D11PresentationRenderer.RenderBitmapAsync`, ensured format check guards prevent `SoftwareBitmap.Convert` from being invoked on non-BGRA8 formats on the UI thread.
- **Duplicate Transition Storm & Idempotency**:
  - Made `StartPresentationAsync`, `SwitchPresentationSourceAsync`, and `ExecuteSourceSwitchAsync` idempotent: if a presentation is already `Starting` or `Active` with the requested target source ID, duplicate start calls are ignored while ensuring the presentation output window remains visible.
  - Unconditionally stopped camera capture and cancelled pending timeout watchers when switching away from camera to Window, Monitor, Media, or PowerPoint sources.
- **Structured Unhandled Exception Diagnostics**:
  - Wired `UnhandledException` in `App.xaml.cs` to log exact hex HRESULT (`0x{ex.HResult:X8}`), exception type, message, and stack trace via `SwitchCastDiagnostics.LogException`.
- **Automated Regression Suite**:
  - Added unit and regression tests in `PowerPointCameraHotfixRegressionTests.cs` verifying Camera Starting-to-Active transition on first rendered frame, duplicate start/switch idempotency, and switching from Camera to PowerPoint, bringing total test count to **310 passing automated tests** (0 failures, 0 skipped). Both Debug and Release builds compile with 0 errors and 0 warnings.

---

## [PowerPoint & Camera Runtime Hotfix] - 2026-10-15

### Fixed (fix / powerpoint / camera / com-diagnostics / persistence / test)
- **PowerPoint Slide Counter Synchronization (Issue A)**:
  - Repaired `PresentationCoordinator.PowerPointProgressText` to read directly from authoritative services (`IPowerPointPresentationService` and `IPowerPointLiveService`).
  - Wired `_powerPointService.SlideChanged` to update `_presentationStateService.ActiveSource` with the new slide index, keeping the Floating Presenter Dock synchronized.
  - Rebuilt `PowerPointLiveService` using a single persistent STA worker thread with an action pump, polling `SlideShowWindow.View.CurrentShowPosition` to capture external slideshow navigation (clicks, keys, remotes) without false advances on animations.
- **PowerPoint Source Persistence (Issue B)**:
  - Added `ImportedPowerPointPaths` to `UserSettings` and registered `SourcesViewModel` as `Singleton` in `App.xaml.cs`.
  - Rehydrated imported PowerPoint decks on startup and refresh from `UserSettings`.
  - Disentangled source library membership from queue state so unqueueing does not delete imported presentations, and missing files are marked as unavailable rather than removed.
- **Camera Display & Pipeline Stabilization (Issue C)**:
  - Eliminated blank output and application freezing by introducing an atomic backpressure gate (`Interlocked.CompareExchange`) in `CameraCaptureService`, preventing queue flooding and UI dispatcher saturation.
  - Moved pixel format conversion off the UI thread: converted webcam frames (NV12, YUY2) into independent `BitmapPixelFormat.Bgra8` + `BitmapAlphaMode.Premultiplied` `SoftwareBitmap` instances on background threads before passing to `Direct3D11PresentationRenderer`.
  - Enforced deterministic disposal of `SoftwareBitmap` in `Direct3D11PresentationRenderer.RenderBitmapAsync` and wired backpressure release (`FrameRenderCompleted`).
  - Added format optimization (~720p/1080p @ 30fps) and resource teardown when stopping or switching.
- **COM Exception Diagnostics & Threading Corrections (Issue D)**:
  - Implemented `SwitchCastDiagnostics.LogException` providing structured logging of exception type, exact hex HRESULT (`0x{ex.HResult:X8}`), thread ID, message, and stack trace across all COM and hardware operations.
  - Resolved `RPC_E_WRONG_THREAD` (0x8001010E) in `PowerPointPresentationService` by dispatching `BitmapImage` creation onto the WinUI UI thread via `DispatcherQueue`.
  - Resolved `RPC_E_WRONG_THREAD` in `MediaPresentationService.ClearVideoInternal` by executing player pause and source cleanup via `RunOnUIThread`.
- **Automated Regression Suite**:
  - Added `PowerPointCameraHotfixRegressionTests.cs` bringing total test count to **307 passing automated tests** (0 failures, 0 skipped). Both Debug and Release builds compile with 0 errors and 0 warnings.

---

## [Local Presentation Expansion] - 2026-10-15

### Added (feat / architecture / multi-monitor / powerpoint / camera / presenter-controls / test)
- **Phase P1 — Smart External Display Mode & Configurable Automation**:
  - Implemented multi-monitor topology discovery via Win32 `MONITORINFOEX` geometry in `ExternalDisplayService`.
  - Filtered clone/mirrored displays and automatically identified eligible extended monitors.
  - Automatically positioned existing `PresentationWindow` on external displays without recreating or flickering its native HWND.
  - Added configurable auto-fullscreen (`AutoFullscreenOnExternalDisplay`) and preferred presentation display settings in `SettingsPage.xaml`.
  - Handled monitor disconnection gracefully by recovering `PresentationWindow` to the primary display in safe windowed mode.
- **Phase P2 — PowerPoint Static Slide Presentation (.pptx)**:
  - Added first-class `PowerPointSource` model with slide count, current slide index, and cached image path management.
  - Implemented MD5-based slide cache preventing redundant renders and reducing disk space.
  - Built COM STA slide export renderer (`PowerPointComSlideRenderer`) with robust COM lifecycle and process isolation.
  - Implemented boundary-safe slide navigation (`NextSlideAsync`, `PreviousSlideAsync`, `GoToSlideAsync`).
- **Phase P3 — PowerPoint Live Slideshow Integration**:
  - Built attended windowed slideshow integration (`PowerPointLiveService`) using official PowerPoint COM automation.
  - Enforced windowed mode (`ppShowTypeWindow = 2`) preventing PowerPoint from hijacking external audience displays.
  - Added direct slide and animation progression controls.
- **Phase P4 — Camera Source Integration**:
  - Added native `CameraSource` model with device identifier and internal webcam vs external USB detection.
  - Implemented camera enumeration and device hotplug watcher (`CameraDiscoveryService`) via `DeviceInformation.CreateWatcher`.
  - Implemented frame acquisition pipeline (`CameraCaptureService`) using `MediaCapture` + `MediaFrameReader`, piping `SoftwareBitmap` frames directly to `Direct3D11PresentationRenderer`.
  - Enforced camera privacy policies, activating camera capture only when live On Air.
- **Phase P5 — Unified Source Queue & Adaptive Presenter Controls**:
  - Unified ordered queue handling 6 distinct source types: Window, Monitor, Image, Video, PowerPoint, Camera.
  - Adapted Floating Presenter Dock with contextual secondary row for PowerPoint slide advance (`Slide X of Y`), preserving strict separation between queued source switching and slide advance.
  - Added PowerPoint import and Camera categories to `SourcesPage.xaml`.
  - Expanded automated test suite from 281 to **299 automated unit tests** (100% pass rate). Both Debug and Release builds compile with 0 errors and 0 warnings.

---

## [1.2.1] - 2026-10-10

- **Media Source Presentation Output Activation**: Updated source switching behavior so that choosing an Image or Video media source under `ActiveAndLive` or `ActiveOnly` mode activates and brings the existing `PresentationWindow` to the foreground (restoring if minimized) instead of failing to activate non-existent external application windows. In `ActiveOnly` mode, the presentation output activates without taking media live, altering `ActiveSource`, or restarting playback; if closed, it opens in Standby mode. `LiveOnly` mode preserves background switching without stealing focus. Ordinary application window and monitor sources retain established Win32 foreground activation behavior.
- **Floating Dock Focus Handoff**: Dismissed and detached popup menu in `PresenterDockMenuWindow` prior to executing source transitions, preventing dock dropdown teardown from stealing foreground focus away from the activated presentation output.
- **Dashboard Start/Stop Presenting Dynamic Icon**: Corrected misleading static Play icon when presenting is live on `DashboardPage.xaml`. Dynamic compiled binding `{x:Bind ViewModel.PresentationButtonGlyph, Mode=OneWay}` updates the icon between Play (`\uE768`) and Stop square (`\uE71A`) in lockstep with the button label and authoritative presentation status (`HasActivePresentation`), while preserving coral button styling and layout.
- **Presenter Dock Close Dashboard Activation**: When clicking the Floating Presenter Dock X button, automatically restore and activate the existing `MainWindow` Control Dashboard (restoring if minimized, navigating to Dashboard, and requesting foreground) while preserving active live presentations (capture, video playback, and `PresentationWindow` remain live). Guarded against activation during application shutdown and preserved hotkey toggle semantics.
- **Floating Presenter Dock Double-Click Maximization**: Prevented caption double-click from maximizing or entering fullscreen on `PresenterDockWindow` by subclassing the dock HWND (`WM_NCLBUTTONDBLCLK` on `HTCAPTION`, `SC_MAXIMIZE` interception, `WM_GETMINMAXINFO` clamping, and removal of `WS_MAXIMIZEBOX`). Native hold-and-drag and Presentation Window fullscreen toggle remain fully functional.
- **Mixed-Source Next/Previous Navigation**: Repaired Next/Previous queue cycling between Window, Monitor, Image, and Video sources by maintaining a single authoritative sequence across all types, resolving `ActiveSource` clearing during capture stop, and supporting direct live transitions for media without failing on HWND activation.

### Added
- **Native Application Icon Branding**: Packaged multi-resolution Windows application icon `Assets/SwitchCast.ico` embedding 16x16, 24x24, 32x32, 48x48, 64x64, 128x128, and 256x256 resolutions derived from `Assets/SwitchCast_1.png`. Configured project deployment in `SwitchCast.csproj` and added automated tests in `ApplicationBrandingTests.cs`.
- **Presenter Dock Direct Source Unqueue**: Enabled presenters to remove individual sources directly from the Floating Dock "Queued Sources" dropdown via interactive checkmark checkboxes. Preserved On-Air presentation continuity, maintained open dropdown for multi-item unqueue, and synchronized state immediately with the Main Dashboard and Sources tab.

---

## [1.2.0] - 2026-10-10

### Added
- **Local Media Presentation Integration**: Import PNG, JPG, BMP, GIF images and MP4, MKV, MOV, WMV, AVI videos directly into the unified presentation queue.
- **Local Video Audio Playback & Synchronization**: Integrated audio output for video sources with volume slider (0–100%) and instant mute toggle controls.
- **Dock-Controlled Fullscreen Presentation Mode**: Native borderless fullscreen toggle (`AppWindowPresenterKind.FullScreen`) for `PresentationWindow` with title-bar auto-collapsing and aspect-ratio preservation.
- **Adaptive Video Transport Controls**: Added timeline scrubber, Play/Pause, Restart, Forward 10s, and Backward 10s controls to the Floating Presenter Dock when a video source is on-air.

### Improved
- **Floating Presenter Dock Caption Dragging**: Replaced custom pointer routing with genuine Windows App SDK `InputNonClientPointerSource` non-client regions for smooth, natural title-bar dragging without sticky click-to-move anomalies.
- **Dashboard Empty-State UX**: Replaced blank selector box with styled empty-state dropdown matching the Floating Dock, plus direct `+ Add Source` navigation button.
- **Preview Workspace Layout**: Fixed text clipping in empty workspace panel with automatic wrapping.

### Fixed
- **Floating Dock Playback Timeline Cross-Thread COMException (0x8001010E)**: Permanently resolved `RPC_E_WRONG_THREAD` crashes during video playback by eliminating background thread-pool timers, replacing them with a single UI-owned `Microsoft.UI.Dispatching.DispatcherQueueTimer`, and eliminating unsafe off-thread execution fallbacks.

---

## [Floating Dock Playback Slider Cross-Thread COMException Permanent Hotfix] - 2026-10-09

### Fixed (fix / threading / winui / test / docs)
- **Eliminate COMException 0x8001010E (RPC_E_WRONG_THREAD)**:
  - Eliminated the fallback `System.Threading.Timer` (`_playbackProgressTimer`), `OnFallbackTimerTick`, and unsafe synchronous execution in `RunOnUIThread`.
  - Replaced reflection/dynamic dispatch with strongly typed `Microsoft.UI.Dispatching.DispatcherQueue` and `Microsoft.UI.Dispatching.DispatcherQueueTimer`.
  - Configured `PresenterDockWindow` to pass its UI thread `DispatcherQueue` on window initialization.
  - Ensured all UI-bound `PropertyChanged` notifications occur strictly on the owning UI thread, with clean drop semantics on `TryEnqueue` failure rather than fallback to worker thread execution.
  - Implemented safe timer disposal on dock close to prevent orphan callbacks.
- **Automated Unit & Regression Tests**:
  - Added unit tests in [SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs) validating UI dispatcher ownership, timer ticks, scrubbing state, off-thread marshaling, and TryEnqueue failure handling.
  - **255 automated unit tests passing with 100% success rate**.

---

## [Dashboard Source Selector Empty-State UX Fix] - 2026-10-09

### Fixed / Added / Improved (fix / UI / UX / test / docs)
- **Main Dashboard Source Selector Empty-State UX**:
  - Replaced the blank gray selector rectangle when zero sources are queued with an informative `DropDownButton` and styled Flyout matching the Floating Presenter Dock empty state in [Views/DashboardPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/DashboardPage.xaml).
  - Surface displays `Queued Sources (0)`, icon `\uE7F4`, title `No queued sources`, description `Add application windows, displays, images, or videos from the Sources tab.`, and action button `+ Add Presentation Source`.
- **Primary Presentation Control Bar "+ Add Source" Button**:
  - Added a compact `+ Add Source` button to the main control bar navigating directly to `SourcesPage` via `INavigationService`.
  - Automatically highlights the Sources tab in the `NavigationView` sidebar.
- **Start Presenting Validation & Tooltip**:
  - Disabled Start Presenting when 0 presentation sources are queued and presentation is inactive.
  - Added dynamic tooltip: `Add a presentation source first.` when empty vs `Start Live Presentation` / `Stop Live Presentation`.
- **Preview Workspace Description Wrapping**:
  - Fixed clipped text in `EmptyWorkspacePanel` by adding `TextWrapping="Wrap"` and `MaxWidth="420"`.
  - Renamed action button to `Add Presentation Sources`.
- **Automated Unit & Regression Tests**:
  - Added tests in [SwitchCast.Tests/ViewModels/DashboardViewModelTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/DashboardViewModelTests.cs) verifying empty state properties, placeholder text, enablement rules, and queue count transitions.
  - **250 automated unit tests passing with 100% success rate**.

---

## [Floating Presenter Dock Finalization] - 2026-10-09

### Fixed / Added / Improved (fix / feat / UI / test / docs)
- **Native Windows Caption Dragging**:
  - Replaced legacy pointer routing and manual `SendMessage(WM_NCLBUTTONDOWN)` with genuine Windows App SDK `Microsoft.UI.Input.InputNonClientPointerSource` non-client regions in [Views/PresenterDockWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml.cs).
  - Configured dock surface as `NonClientRegionKind.Caption` and interactive controls as `NonClientRegionKind.Passthrough`.
  - Completely resolved sticky dragging / click-to-move bug without mouse-follow anomalies.
- **Unified Permanent Dock Layout**:
  - Removed dual Compact vs Expanded mode switching, toggle buttons, and legacy settings rows.
  - Established permanent single-row layout baseline (680 DIPs width) with full presenter actions, fullscreen toggle, source selector, and switching mode dropdown.
- **Adaptive Video Playback & Timeline Controls**:
  - Added source-aware second row for video sources in [Views/PresenterDockWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml) with Restart (`00:00`), Seek Backward 10s (`\uEB9E`), Play/Pause (`\uE768`/`\uE769`), Seek Forward 10s (`\uEB9D`), timeline slider scrubber, and timecode progress (`00:00 / 00:00`).
  - Height automatically transitions between 52 DIPs (standard sources) and 86 DIPs (video sources) with dynamic hit-test region updates.
- **Automated Unit & Regression Tests**:
  - Updated [SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs) covering video transport commands, seeking, duration, and scrubbing state.
  - **247 automated unit tests passing with 100% success rate**.

---

## [Phase 6.3: Fullscreen Presentation Output] - 2026-10-09

### Added / Improved (feat / UI / test / docs)
- **Native AppWindow Fullscreen Presenter**:
  - Implemented `AppWindowPresenterKind.FullScreen` and `AppWindowPresenterKind.Default` in [Views/PresentationWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresentationWindow.xaml.cs).
  - Strongly typed `PresentationDisplayMode` enum (`Windowed`, `Fullscreen`) in [Models/PresentationDisplayMode.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/PresentationDisplayMode.cs).
  - Integrated `DisplayMode`, `DisplayModeChanged`, `SetDisplayMode()`, and `ToggleDisplayMode()` in `IPresentationWindowService` and `PresentationWindowService`.
- **Custom Title Bar Collapsing & 100% Viewport Geometry**:
  - Dynamic collapsing of custom title bar (`TitleBarRow.Height = new GridLength(0)`, `AppTitleBar.Visibility = Visibility.Collapsed`, `SetTitleBar(null)`) in fullscreen mode.
  - Audience-facing presentation canvas (Capture frames, Static Images, Video `MediaPlayerElement`, Standby, Blackout) expands to occupy full monitor bounds with uniform aspect ratio preserved.
- **Floating Presenter Dock Fullscreen Controller**:
  - Added minimalist Fullscreen icon button (`\uE740` Enter / `\uE73F` Exit) in Expanded dock mode in [Views/PresenterDockWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml).
  - Added Fullscreen toggle action in `PresenterDockMenuWindow` More Options popup.
  - Authoritative ViewModel command `ToggleFullscreenCommand` synchronized with `IPresentationWindowService.DisplayModeChanged`.
  - Button dynamically enables/disables based on `IsOutputWindowOpen`.
- **Keyboard Recovery & Multi-Monitor Preservation**:
  - Added `Escape` key shortcut when `PresentationWindow` is focused to safely exit fullscreen without affecting global hotkeys.
  - Native multi-monitor positioning preserved when toggling fullscreen on secondary displays.
- **Continuous Capture & Media Continuity**:
  - Preserves the EXACT same Win32 HWND, capture session, and media playback stream across transitions.
- **Automated Unit & Regression Tests**:
  - Added [SwitchCast.Tests/Services/PresentationFullscreenTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/PresentationFullscreenTests.cs) verifying display mode state machine, command execution, and open/close synchronization.
  - Test suite expanded to **247 automated unit tests** (100% pass rate).

---

## [Phase 6.2: Media Audio Playback] - 2026-10-09

### Added / Fixed / Improved (feat / fix / audio / UI / test / docs)
- **Local Media Audio Playback**:
  - Resolved silent video playback by removing hardcoded `IsMuted = true` in `MediaPresentationService`.
  - Initialized `Windows.Media.Playback.MediaPlayer` with unmuted audio playback connected to the default Windows audio output device.
- **Authoritative Media Audio Controller**:
  - Implemented `Volume`, `IsMuted`, `SetVolume(double volume)`, `SetMuted(bool isMuted)`, and `ToggleMute()` on `IMediaPresentationService` and `MediaPresentationService`.
  - Added `MediaVolume` and `IsMediaMuted` properties to `UserSettings` with asynchronous local persistence through `IApplicationSettingsService`.
- **Dashboard Audio Controls**:
  - Added Mute/Unmute button (`\uE74F` / `\uE767`), volume slider (0..100%), and percentage readout in the Video Playback Controls bar in [Views/DashboardPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/DashboardPage.xaml).
- **Floating Presenter Dock Audio Integration**:
  - Added compact mute/unmute button directly on the dock toolbar in [Views/PresenterDockWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml) (visible conditionally when a video source is On Air).
  - Added video audio volume slider and mute toggle in [Views/PresenterDockMenuWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockMenuWindow.xaml) More Options popup without altering single-row dock dimensions.
- **Audio Lifecycle, Blackout Privacy & Source Switching Safety**:
  - Synchronized video pause/resume with audio pause/resume.
  - Blackout suppresses video frames and mutes audio immediately; ending blackout resumes prior audio state.
  - Stop presenting stops video/audio and disposes active media player.
  - Multi-source switching (`Video -> Image`, `Video -> Window`, `Video -> Video`) terminates previous audio playback immediately to prevent dual audio streams or orphaned background playback.
- **Automated Unit & Regression Tests**:
  - Added [SwitchCast.Tests/Services/MediaAudioPlaybackTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/MediaAudioPlaybackTests.cs) verifying audio initialization, volume clamping, mute toggling, ViewModel synchronization, lifecycle pause/resume/blackout/stop, and source transitions.
  - Test suite expanded to **246 automated tests** with 100% pass rate.

---

## [Phase 6.1: Complete Media Presentation Integration] - 2026-10-09

### Added / Improved (feat / fix / test / docs)
- **Unified Media Presentation Queue & Navigation**:
  - Validated and streamlined authoritative single presentation queue across all 4 source types: `WindowSource`, `MonitorSource`, `ImageMediaSource`, and `VideoMediaSource`.
  - Dynamic source icon glyph (`ActiveSourceGlyph`) on Floating Presenter Dock button (`\uEB9F` for Image, `\uE714` for Video, `\uE7F4` for Window, `\uE790` for Display).
  - Proper category labels and glyph bindings on `PresenterDockMenuWindow` ListView items.
  - Multi-source cycling verified across `NextSource` (`Ctrl+Shift+Right`), `PreviousSource` (`Ctrl+Shift+Left`), and direct index selection (`Ctrl+Shift+1..5`) without race conditions.
- **Three Switching Modes Media Support**:
  - `Active + Live`: Takes media live immediately. Window activation gracefully skips file-backed sources without errors or focusing unrelated windows.
  - `Live Only`: Takes media live without changing application window focus.
  - `Active Only`: Updates selected queue cursor only without changing On-Air presentation output.
- **Fail-Closed & Video Playback Controls**:
  - Video Play, Pause, Resume, Restart, Loop toggle, and timecode position integrated with on-air state in Control Dashboard.
  - Fail-closed error handling for non-existent, moved, or corrupted files without application crashing or presentation HWND disruption.
- **Automated Regression Test Suite**:
  - Added [SwitchCast.Tests/Services/PresentationCoordinatorMediaTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/PresentationCoordinatorMediaTests.cs) coverage for 4-source mixed navigation, previous navigation, direct index switching, and switching modes.
  - Expanded test suite to **239 automated unit tests** (100% pass rate).

---

## [Floating Presenter Dock Native Dragging Hotfix] - 2026-10-09

### Fixed / Improved (fix / UI / test / docs)
- **Floating Presenter Dock Surface & Gesture Dragging**:
  - Implemented routed pointer event handlers (`AddHandler` with `handledEventsToo: true`) on `DockCardBorder` in [Views/PresenterDockWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml.cs).
  - Instant native dragging (`ReleaseCapture` + `WM_NCLBUTTONDOWN` / `HTCAPTION`) when pressing on non-interactive surfaces (background, padding, status badge, status dot, dividers).
  - Smooth click-versus-drag detection on interactive controls (buttons, dropdown triggers, action icons) using physical pixel movement threshold (5px / `DragThresholdSquared = 25`).
  - Normal clicks execute intended actions (opening menus, switching sources, pause, blackout, stop) without moving the window.
  - Intentional hold-and-drag gestures across the dock toolbar seamlessly initiate native Windows OS dragging without firing button clicks upon release.
  - Zero modification to `MainWindow` or `PresentationWindow` title-bar implementations.

---

## [Global Text Truncation & Layout Overflow Fix] - 2026-10-09

### Fixed / Improved (fix / UI / test / docs)
- **Dashboard Source Dropdown Constraints & Ellipsis**:
  - Replaced unconstrained string display in `ComboBox` with custom `ItemTemplate` across Target Source Selector, Live Preview switcher, and Ready-to-Preview switcher in [Views/DashboardPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/DashboardPage.xaml).
  - Applied bounded max-widths (`MaxWidth="300"`, `MaxWidth="260"`, `MaxWidth="280"`), 2-column item grid layouts (`Auto, *`), `TextTrimming="CharacterEllipsis"`, `TextWrapping="NoWrap"`, `MaxLines="1"`, and complete title tooltips via `ToolTipService.ToolTip="{x:Bind Title}"`.
  - Replaced unbounded horizontal `StackPanel` in Status Strip Active Source with a 2-column `Grid` (`ColumnDefinitions="Auto, *"`) ensuring proper single-line ellipsis and full title tooltip.
  - Added tooltip and single-line trimming to Queued Presentation Sources mini-strip.
- **Sources Page Row Trimming**:
  - Added `TextWrapping="NoWrap"`, `TextTrimming="CharacterEllipsis"`, `MaxLines="1"`, and tooltips to Title and Subtitle in [Views/SourcesPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SourcesPage.xaml).
  - Ensured flexible star-column layout never pushes the Queue checkbox outside the row or screen.
- **Floating Presenter Dock Title Trimming**:
  - Constrained `ExpandedSourceButton` text block with `MaxWidth="135"` and `CompactSourceButton` text block with `MaxWidth="85"` in [Views/PresenterDockWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml).
  - Added `ToolTipService.ToolTip="{x:Bind Title}"` and `ToolTipService.ToolTip="{x:Bind Type}"` to `ListView` items in [Views/PresenterDockMenuWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockMenuWindow.xaml).
- **Source Identity & Model Integrity**:
  - Preserved 100% of underlying full window titles, HWNDs, process IDs, and source queue identifiers in models (`WindowSource`, `MonitorSource`, `ImageMediaSource`, `VideoMediaSource`) and ViewModels.
- **Automated Unit & Regression Tests**:
  - Added [SwitchCast.Tests/ViewModels/SourceTitleTruncationTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/SourceTitleTruncationTests.cs) verifying short, long, extremely long, empty, and unicode/emoji titles, model preservation, and ViewModel tooltip integrity.
  - Expanded test suite to **234 automated unit tests** (100% pass rate).

---

## [Floating Presenter Dock Dragging & Stop Presentation Workflow] - 2026-10-09

### Added / Improved (feat / UI / test / docs)
- **Floating Presenter Dock Dragging Refinement**:
  - Removed dedicated drag handle icon (`\uE76F`) and its layout column/spacing from both Expanded (7 columns) and Compact (6 columns) dock modes in [Views/PresenterDockWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml).
  - Implemented native Windows non-client window dragging (`ReleaseCapture` + `WM_NCLBUTTONDOWN` / `HTCAPTION`) from non-interactive toolbar surfaces (card border, status badge pill, status dot, and padding).
  - Implemented visual tree hit-testing (`IsInteractiveControl`) that strictly protects all interactive controls (`ButtonBase`, `ComboBox`, `TextBox`, `Slider`, `ToggleSwitch`, `ListViewItem`, `MenuFlyoutItem`) from dragging triggers, preserving normal button clicks, hovers, and flyout interactions.
- **Unified Stop Presenting Workflow & Automatic Dashboard Activation**:
  - Unified Stop Presenting across Control Dashboard, Floating Presenter Dock, Presenter Dock Menu, and Global Hotkey (`Ctrl+Shift+S`).
  - Authoritative Stop sequence in `PresentationCoordinator.StopPresentationAsync()` safely terminates active capture or media playback, sets presentation status to `Idle`, closes the `PresentationWindow` (it no longer remains visible on Standby), restores `MainWindow` if minimized, brings the Control Dashboard to the foreground via `IWindowActivationService.ActivateMainWindow()`, and navigates to `DashboardPage`.
  - Suppressed MainWindow activation during application exit confirmation (`ApplicationLifecycleService.ExecuteShutdownAsync` calls `StopPresentationAsync(isShuttingDown: true)`).
- **Automated Unit & Regression Tests**:
  - Added [SwitchCast.Tests/Services/StopPresentationWorkflowTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/StopPresentationWorkflowTests.cs) covering all Stop triggers, source types (Window, Monitor, Image, Video), paused/blackout states, idempotency, and application shutdown suppression.
  - Expanded test suite to **223 automated unit tests** (100% pass rate).

---

## [Phase 6 — Direct Media Sources & Settings UI Refinement] - 2026-10-09

### Added / Improved (feat / UI / test / docs)
- **Windows 11 Settings-Style Theme Selector & Appearance Layout**:
  - Replaced cramped vertical theme RadioButtons in [Views/SettingsPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SettingsPage.xaml) with a compact right-aligned WinUI 3 `ComboBox` (140 DIP width) matching Windows 11 Settings.
  - Corrected Grid column geometry to allocate flexible Star width to the title and description, preventing vertical word wrapping.
  - Linked two-way to `SettingsViewModel.SelectedThemeIndex` for immediate theme switching across `System`, `Light`, and `Dark` with local persistence.
- **Direct Local Image & Video Presentation Sources**:
  - Extended domain models with `ImageMediaSource` and `VideoMediaSource` in [Models/MediaFileSource.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/MediaFileSource.cs) supporting dimensions, duration, and file size formatting.
  - Implemented [Services/Media/MediaDiscoveryService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Media/MediaDiscoveryService.cs) for asynchronous metadata extraction via Windows imaging and storage APIs.
  - Implemented [Services/Media/Win32MediaPickerService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Media/Win32MediaPickerService.cs) using native WinUI 3 `FileOpenPicker` with HWND desktop interop.
  - Implemented [Services/Media/MediaPresentationService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Media/MediaPresentationService.cs) managing `BitmapImage` decoding and native `Windows.Media.Playback.MediaPlayer` (muted by default).
  - Extended [Views/PresentationWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresentationWindow.xaml) with mutually exclusive visual layers: Screen Capture `Image`, Direct Static `Image`, `MediaPlayerElement`, Standby Overlay, and topmost Blackout Overlay.
  - Added video playback controls to [Views/DashboardPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/DashboardPage.xaml) (Play/Pause, Restart, Loop, timecode position, and progress).
  - Preserved single stable Presentation Output HWND across mixed source switching (`Window` <-> `Image` <-> `Video` <-> `Monitor`).
  - Preserved Blackout and Pause privacy rules: pausing video playback and preventing rendering/audio leaks during blackout.
- **Sources Page Media Category & Persistence**:
  - Added "Media Files" category tab to [Views/SourcesPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SourcesPage.xaml) alongside Application Windows and Displays.
  - Added "Add Media" import button, compact file cards, queue toggles, and remove actions.
  - Persisted imported media file paths in `UserSettings.ImportedMediaPaths` for automatic reloading on startup.
- **Automated Unit & Regression Tests**:
  - Added [SwitchCast.Tests/Models/MediaFileSourceTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Models/MediaFileSourceTests.cs).
  - Added [SwitchCast.Tests/Services/MediaDiscoveryServiceTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/MediaDiscoveryServiceTests.cs).
  - Added [SwitchCast.Tests/Services/PresentationCoordinatorMediaTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/PresentationCoordinatorMediaTests.cs).
  - Added [SwitchCast.Tests/ViewModels/SourcesViewModelMediaTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/SourcesViewModelMediaTests.cs).
  - Expanded test suite from 170 to **209 automated unit tests** (100% pass rate).

---

## [v1.0.0 — Final UI Polish, Creator Attribution & First GitHub Release] - 2026-10-09

### Added / Improved (feat / UI / test / docs / release)
- **Settings Page UX & Visual Refinement**:
  - Replaced bulky radio-button circles in the Settings sidebar with a compact `ListView` navigation list (38 DIP row height, 14 DIP icons, clean hover/selected states).
  - Aligned Appearance color mode options (System | Light | Dark) with clean horizontal spacing.
  - Aligned Window and Presenter preference toggles with responsive text wrapping to prevent horizontal clipping.
  - Streamlined Keyboard Shortcuts list (~46 DIP row height) with action descriptions, filter search, and monospace key badges.
- **Creator Attribution & Authoritative Metadata**:
  - Added full creator attribution: **John Christopher King Zamora**.
  - Added repository link: [https://github.com/jczamora-git/SwitchCast](https://github.com/jczamora-git/SwitchCast).
  - Added `OpenRepositoryCommand` launching the GitHub repository via `Windows.System.Launcher.LaunchUriAsync`.
  - Configured single authoritative version metadata in `SwitchCast.csproj` (`Version 1.0.0`, `AssemblyVersion 1.0.0.0`, `InformationalVersion 1.0.0`).
  - Added factual privacy architecture statement (`100% Offline & Local • Zero Telemetry • No Network Access`).
- **Release Packaging (win-x64)**:
  - Published self-contained Release package via `dotnet publish SwitchCast.csproj -c Release -r win-x64 --self-contained true`.
  - Generated distribution archive `releases/SwitchCast-v1.0.0-win-x64.zip` (SHA-256: `6C416C1A274A931EB9B487CCD9A0B5ADAFB8E423A54559386591A67850E495DE`).
- **Documentation & Remote Configuration**:
  - Created comprehensive [README.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/README.md) with overview, features, technology stack, keyboard shortcuts, usage guide, and creator attribution.
  - Created [docs/RELEASE_NOTES_v1.0.0.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/RELEASE_NOTES_v1.0.0.md).
  - Configured `origin` remote: `https://github.com/jczamora-git/SwitchCast.git`.
- **Automated Unit Tests**:
  - Added [SwitchCast.Tests/ViewModels/SettingsViewModelTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/SettingsViewModelTests.cs) verifying About metadata, Creator, RepositoryUrl, Subtitle, and Privacy statement.
  - Total test suite: 170 automated unit and regression tests passing (100% pass rate).

---

## [Dynamic Application Icon Pipeline Repair] - 2026-10-09

### Fixed / Improved (fix / UI / test / docs)
- **Resolved DispatcherQueue Resolution & UI Thread Marshalling**:
  - Fixed root-cause defect where `Win32WindowIconService` was initialized in the `App` constructor before `DispatcherQueue.GetForCurrentThread()` became available, causing `_dispatcherQueue` to remain `null` and falling back to direct background thread `SoftwareBitmapSource.SetBitmapAsync` calls that threw `RPC_E_WRONG_THREAD` and silently returned `null`.
  - Added `SetDispatcherQueue` and lazy fallback resolution in [Services/Win32WindowIconService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Win32WindowIconService.cs).
  - Wired `_mainWindow.DispatcherQueue` binding in [App.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/App.xaml.cs) upon window activation.
  - Implemented explicit UI-thread marshalling in [ViewModels/SourcesViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SourcesViewModel.cs) `LoadIconsAsync` when setting `item.IconSource`, ensuring WinUI 3 XAML compiled binding (`x:Bind`) property changed events execute strictly on the UI thread.
- **Model Property Synchronization**:
  - Implemented `OnIconSourceChanged` in [ViewModels/SelectableSourceItem.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SelectableSourceItem.cs) to automatically synchronize `HasIconSource` and `HasNoIconSource` boolean flags and notify XAML bindings whenever `IconSource` is assigned.
- **Dual-Tier Thread-Safe Caching**:
  - Added immutable raw `byte[]` pixel cache (`_rawPixelCache`) in `Win32WindowIconService` alongside `_iconSourceCache`, allowing raw BGRA32 icon data to be cached with zero thread affinity across all workers and windows.
- **Automated Unit & Regression Tests**:
  - Added [SwitchCast.Tests/Services/WindowIconExtractionTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/WindowIconExtractionTests.cs) and updated [SwitchCast.Tests/ViewModels/SelectableSourceItemTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/SelectableSourceItemTests.cs) to verify automatic `HasIconSource` and `HasNoIconSource` updates.
  - All 169 unit and regression tests passing (100% pass rate).

---

## [Window Positioning & Native Application Icon] - 2026-10-09

### Added / Improved (feat / UI / test / docs)
- **Centered Presentation Output Window Positioning**:
  - Implemented automatic, DPI-aware initial centering for `PresentationWindow` in [Views/PresentationWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresentationWindow.xaml.cs) using [Services/WindowPositioningHelper.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/WindowPositioningHelper.cs).
  - Determines target monitor from `MainWindow` (if active) with fallback to primary display (`MonitorFromWindow`), retrieving usable work area (`MONITORINFO.rcWork`) excluding taskbar offsets.
  - Supports multi-monitor configurations with arbitrary or negative virtual coordinates, arbitrary DPI scale factors (100%, 125%, 150%), and work-area boundary clamping if requested dimensions exceed the screen.
  - Preserved single-instance lifecycle: centering applies strictly on initial window open; existing open windows are brought forward via `IWindowActivationService` without recentering or interrupting ongoing screen shares.
- **Native Windows Application Icon & Consistent Branding**:
  - Created high-quality multi-resolution Windows icon asset at [Assets/SwitchCast.ico](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Assets/SwitchCast.ico) matching the custom title-bar coral badge (`#FF7A59`) and screen-share glyph (`\uE7F4`). Contains 7 standard resolutions (16x16, 24x24, 32x32, 48x48, 64x64, 128x128, 256x256) with 32-bit ARGB alpha transparency.
  - Configured `<ApplicationIcon>Assets\SwitchCast.ico</ApplicationIcon>` and `<Content Include="Assets\SwitchCast.ico"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory></Content>` in [SwitchCast.csproj](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.csproj) to embed the icon in `SwitchCast.exe` for Windows Explorer, Taskbar, and Task Manager.
  - Configured native window icons on `MainWindow` and `PresentationWindow` using `_appWindow.SetIcon(...)`, ensuring crisp branded identities in Alt+Tab, Taskbar entries, and window titles.
- **Automated Unit & Regression Tests**:
  - Created [SwitchCast.Tests/Services/WindowPositioningHelperTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/WindowPositioningHelperTests.cs) verifying centering math across 1080p, 1440p, 1366x768, negative coordinates, DPI scaling, and work-area clamping.
  - Created [SwitchCast.Tests/Services/ApplicationBrandingTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/ApplicationBrandingTests.cs) verifying `Assets/SwitchCast.ico` file header integrity, 7 embedded resolution frames, and `.csproj` build configuration.
  - All 167 unit and regression tests passing (100% pass rate).

---

## [Dynamic Application Icons Runtime Fix] - 2026-10-09

### Fixed / Added (fix / UI / test / docs)
- **WinUI 3 UI Thread Marshalling for SoftwareBitmapSource**:
  - Fixed thread affinity fault (`RPC_E_WRONG_THREAD`) in [Services/Win32WindowIconService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Win32WindowIconService.cs) where `SoftwareBitmapSource` and `SetBitmapAsync` were called on a ThreadPool worker thread following asynchronous pixel extraction, which threw a COM exception and defaulted all items to fallback glyphs.
  - Marshalled `SoftwareBitmapSource` creation and bitmap initialization to the UI thread via `_dispatcherQueue.TryEnqueue(...)`.
- **QueryFullProcessImageNameW for Cross-Architecture Process Paths**:
  - Upgraded [Services/Win32WindowDiscoveryService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Win32WindowDiscoveryService.cs) and `Win32WindowIconService` with `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` and `QueryFullProcessImageNameW`, resolving Access Denied failures on 32-bit and non-elevated user applications.
- **Multi-Tier Win32 Icon Resolution & Alpha Handling**:
  - Implemented multi-tier icon resolution (`WM_GETICON` -> `GetClassLongPtr` -> `ExtractIconExW` -> `SHGetFileInfoW`).
  - Added `GetIconInfo` bit-depth validation to preserve true alpha channel transparency for modern 32-bit ARGB icons (Chrome, Visual Studio, Explorer, Antigravity) while synthesizing opaque alpha for legacy masked icons.
  - Ensured safe native handle ownership (`DestroyIcon` on owned shell/executable handles, never on borrowed window/class handles).
- **Dual-Key Caching & Bounded Concurrent Loading**:
  - Dual-keyed cache (`windowSource.Id` and `exe_{ProcessPath}`) reusing extracted process icons across multiple windows in 0ms.
  - Upgraded [ViewModels/SourcesViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SourcesViewModel.cs) `LoadIconsAsync` with `SemaphoreSlim(8)` to load window icons concurrently without blocking the UI.
- **Automated Unit Tests**:
  - Expanded [SwitchCast.Tests/Services/WindowIconServiceTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/WindowIconServiceTests.cs) with real `explorer.exe` icon extraction, cache reuse, and cancellation handling, expanding the test suite to 156 passing tests (100% pass rate).

---

## [Presentation Output Custom Title Bar UI Hotfix] - 2026-10-09

### Fixed / Added (fix / UI / test / docs)
- **Modern Integrated Custom Title Bar on Presentation Output**:
  - Replaced the default bright white Windows native caption title bar on [Views/PresentationWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresentationWindow.xaml) with a sleek integrated Fluent Design title bar matching `MainWindow`.
  - Configured `ExtendsContentIntoTitleBar = true` and `SetTitleBar(AppTitleBar)` in [Views/PresentationWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresentationWindow.xaml.cs).
  - Styled native Windows caption buttons via `AppWindow.TitleBar` (transparent background, theme-synchronized glyph foregrounds and hover/pressed states, double-click maximize/restore, window dragging, and Windows 11 Snap Layouts).
- **Theme Awareness & Dynamic Theme Switching**:
  - Subscribed `PresentationWindow` to `IApplicationSettingsService.ThemeChanged` to dynamically adapt the title bar surface, title text, and caption button glyphs when toggling between Dark and Light modes.
  - Linked root grid and header brushes to semantic design system tokens (`AppBackgroundBrush`, `AppTextPrimaryBrush`, `AppSubtleDividerBrush`, `AppAccentBrush`).
- **Audience Presentation Canvas & Geometry Integrity**:
  - Maintained clear separation between title bar (`Grid.Row="0"`, 38 DIPs) and the presentation canvas (`Grid.Row="1"`, `*`).
  - Preserved all 3 presentation layers: Standby Screen, Live Video Canvas (`Image` with `Stretch="Uniform"` and frozen paused indicator pill), and Blackout Canvas.
  - Preserved native window title `"SwitchCast Presentation Output"` without applying `WDA_EXCLUDEFROMCAPTURE`, guaranteeing continued instant discovery and capture in Zoom, Microsoft Teams, and Google Meet.
- **Automated Unit Tests**:
  - Expanded [SwitchCast.Tests/ViewModels/PresentationViewModelTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/PresentationViewModelTests.cs) with dynamic property change tests for presentation state and coordinator events, bringing total passing tests to 154 (100% pass rate).

---

## [Desktop UX Hotfix — Presenter Actions Bring-to-Front, Centered Startup & Dynamic Application Icons] - 2026-10-09

### Added (feat / UI / test / docs)
- **Presenter Actions Bring-to-Front & Window Focus Handoff**:
  - Fixed Presenter Actions ("Control Dashboard" and "Presentation Output") in [Views/PresenterDockMenuWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockMenuWindow.xaml.cs) by detaching owner HWND parent (`GWLP_HWNDPARENT = IntPtr.Zero`) prior to menu closure, preventing Windows from automatically reclaiming focus to the floating dock.
  - Enhanced [Services/Win32WindowActivationService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Win32WindowActivationService.cs) and [App.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/App.xaml.cs) `ActivateMainWindow()` to restore minimized windows (`SW_RESTORE`) and request foreground activation (`SetForegroundWindow`) without creating duplicate `MainWindow` instances.
  - Enhanced [Services/PresentationWindowService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/PresentationWindowService.cs) with injected `IWindowActivationService`, ensuring existing `PresentationWindow` instances are restored and brought forward without recreating the window or disrupting capture.
- **Centered MainWindow Startup & DPI-Aware Saved Placement**:
  - Implemented DPI-aware startup window placement in [MainWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/MainWindow.xaml.cs).
  - Calculates target monitor usable work area center coordinates via `MonitorFromWindow` and `GetMonitorInfo` (`centerX = workArea.Left + (workArea.Width - windowWidth) / 2`, `centerY = workArea.Top + (workArea.Height - windowHeight) / 2`), supporting secondary displays with negative coordinates and taskbar offsets.
  - Added `WindowPositionX`, `WindowPositionY`, and `RememberWindowPosition` in [Models/UserSettings.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/UserSettings.cs) and [Services/ApplicationSettingsService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/ApplicationSettingsService.cs), restoring valid positions with automatic work-area boundary clamping or recovering to center when a saved display is disconnected.
- **Dynamic Native Application Icons Engine**:
  - Implemented [Services/IWindowIconService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IWindowIconService.cs) and [Services/Win32WindowIconService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Win32WindowIconService.cs) to extract authentic Windows application icons via local Win32 / Shell APIs:
    1. Window icon: `SendMessageTimeout` with `WM_GETICON` (`ICON_SMALL2` -> `ICON_SMALL` -> `ICON_BIG`) with 200ms timeout.
    2. Class icon: `GetClassLongPtr` (`GCLP_HICONSM` -> `GCLP_HICON`).
    3. Shell icon: `SHGetFileInfo` / process executable icon extraction.
    4. Safe native handle ownership: `DestroyIcon` strictly released on owned shell handles, never on borrowed window/class icons.
    5. GDI 32-bit DIB section extraction with full alpha-channel validation and conversion to WinUI `SoftwareBitmapSource`.
    6. In-memory thread-safe caching (`ConcurrentDictionary`) keyed by source ID.
  - Updated [ViewModels/SelectableSourceItem.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SelectableSourceItem.cs) and [ViewModels/SourcesViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SourcesViewModel.cs) to load icons asynchronously upon discovery refresh.
  - Updated [Views/SourcesPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SourcesPage.xaml) to display true-color native 20x20 application icons with theme-adaptive fallback glyphs for displays or unresolved windows.
- **Automated Unit & Regression Tests**:
  - Added [SwitchCast.Tests/Services/WindowIconServiceTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/WindowIconServiceTests.cs), [SwitchCast.Tests/Services/MainWindowPositioningMathTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/MainWindowPositioningMathTests.cs), [SwitchCast.Tests/Services/PresenterDockActionsActivationTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/PresenterDockActionsActivationTests.cs), and [SwitchCast.Tests/ViewModels/SourcesViewModelIconTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/SourcesViewModelIconTests.cs).
  - Expanded the test suite from 135 to 152 automated passing tests (100% pass rate).

---

## [Window Hierarchy & Safe Application Shutdown] - 2026-10-09

### Added (feat / UI / test / docs)
- **Application Window Hierarchy & Main Window Exit Authority**:
  - Implemented synchronous close interception (`AppWindow.Closing` with `args.Cancel = true`) on `MainWindow`.
  - Added native WinUI 3 `ContentDialog` confirmation:
    - Presenting prompt: `"Your live presentation will stop, and all SwitchCast windows will close. Are you sure you want to exit?"`
    - Idle prompt: `"Are you sure you want to exit SwitchCast?"`
    - Safe "Cancel" default action vs. "Exit SwitchCast" primary action.
    - Protected against re-entrant confirmation dialogs during rapid `X` clicks or `Alt+F4`.
- **Centralized Application Lifecycle Coordinator**:
  - Implemented [Services/IApplicationLifecycleService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IApplicationLifecycleService.cs) and [Services/ApplicationLifecycleService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/ApplicationLifecycleService.cs) registered as a singleton in DI container.
  - Governs deterministic, idempotent teardown: stopping presentation, stopping capture, closing secondary windows, unregistering hotkeys, and persisting user settings.
- **Secondary Window Close Isolation**:
  - **Presenter Dock**: Closing the dock closes only the dock window and any open popups; leaves active capture, presentation output, and MainWindow untouched.
  - **Presentation Output**: Closing the output window safely stops active presentations, clears the renderer, sets status to `Idle`, and leaves `MainWindow` open.
- **Automated Unit Tests**:
  - Added [SwitchCast.Tests/Services/ApplicationLifecycleServiceTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/ApplicationLifecycleServiceTests.cs) verifying 6 lifecycle scenarios (initial state, approval, confirmation tracking, teardown coordination, idempotency, exception resilience), bringing total passing tests to 135 (100% pass rate).

---

## [Phase 5.3 Hotfix — Floating Dock Dropdown Overflow & External Menu Positioning] - 2026-10-09

### Fixed (fix / UI / test / docs)
- **Windows App SDK Root Bounds Workaround & Native Window Host**:
  - Resolved popup clipping defect on Floating Presenter Dock where dropdowns were restricted to the 46–52 DIP window height due to `IsConstrainedToRootBounds` being true in Windows App SDK.
  - Implemented [Views/PresenterDockMenuWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockMenuWindow.xaml) and [Views/PresenterDockMenuWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockMenuWindow.xaml.cs) as a lightweight borderless topmost WinUI 3 Window with `WS_EX_TOOLWINDOW` and dock HWND ownership (`GWLP_HWNDPARENT`).
- **DPI-Aware Positioning & Monitor Bounds Clamping**:
  - Implemented [Services/PresenterDockMenuPositioner.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/PresenterDockMenuPositioner.cs) supporting DPI scaling (`GetDpiForWindow`), monitor work area calculation (`GetMonitorInfo`), right-edge shift-in, left-edge clamp, and automatic flip-above when the dock is positioned near the bottom of the screen.
- **Unconstrained Presenter Dropdown Menus**:
  - **Queued Sources**: Scrollable `ListView` displaying queued capture sources with title, type, and active checkmarks, with empty state when 0 sources are queued.
  - **Switching Mode**: 3-mode selector (`ActiveAndLive`, `ActiveOnly`, `LiveOnly`) with titles, descriptions, and active checkmarks.
  - **More Options**: Direct actions for Stop Live Presentation, Control Dashboard, and Presentation Output Window.
- **Lifecycle & Dismissal Safety**:
  - Integrated automatic dismissal on `WindowActivationState.Deactivated`, `Escape` key press, item selection, dock dragging, dock collapse/expand, and dock closure.
- **Automated Unit Tests**:
  - Added [SwitchCast.Tests/Services/PresenterDockMenuPositionerTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/PresenterDockMenuPositionerTests.cs) verifying 5 positioning and boundary clamping scenarios, expanding the test suite to 129 passing tests (100% pass rate).

---

## [Main Application UI/UX Refinement] - 2026-10-09

### Added (feat / UI / test / docs)
- **Modern Windows Desktop Shell & Custom Integrated Title Bar**:
  - Implemented custom integrated application top title bar in [MainWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/MainWindow.xaml) and [MainWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/MainWindow.xaml.cs) using `ExtendsContentIntoTitleBar = true` and `SetTitleBar(AppTitleBar)`.
  - Configured native caption buttons via `AppWindow.TitleBar` with transparent backgrounds and dynamic theme-synchronized foreground and hover colors.
  - Retained standard Windows behavior: window dragging, double-click to maximize/restore, minimize, maximize, close, and Windows 11 Snap Layouts.
- **Centralized Fluent Design System Tokens (`App.xaml`)**:
  - Added dark (`#101010` - `#141414`) and light theme dictionaries in [App.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/App.xaml) providing semantic brushes: `AppBackgroundBrush`, `AppSidebarBrush`, `AppSurfaceBrush`, `AppSurfaceElevatedBrush`, `AppHoverBrush`, `AppBorderBrush`, `AppSubtleDividerBrush`, `AppAccentBrush` (coral `#FF7A59`), `AppBadgeBackgroundBrush`, and `AppPreviewCanvasBrush`.
  - Reusable styles for `SubtleButtonStyle`, `PrimaryAccentButtonStyle`, `DestructiveButtonStyle`, and `KeyBadgeBorderStyle`.
- **Workflow-First Presenter Dashboard**:
  - Redesigned [Views/DashboardPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/DashboardPage.xaml) with compact top status summary strip (Live/Paused/Blackout/Standby status, active source, queued count, output window status).
  - Enlarged focal 16:9 aspect ratio preview canvas with overlay controls, live status badge, and clear empty/ready states.
  - Prominent primary action bar with coral "Start Presenting" / red "Stop Presenting", target source picker, and pause/blackout controls.
  - Lightweight queued sources mini-strip.
- **Compact Desktop Source Picker**:
  - Redesigned [Views/SourcesPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SourcesPage.xaml) with unified filter toolbar (category selector for Windows vs Displays + instant search text box).
  - Compact ~52px list rows with single-line truncated titles, process metadata, and queue checkboxes.
- **Two-Pane Categorized Settings (OpenCode Inspired)**:
  - Redesigned [Views/SettingsPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SettingsPage.xaml) into a two-pane layout with category navigation panel (`General`, `Appearance`, `Window`, `Presenter Controls`, `Keyboard Shortcuts`).
  - Added compact setting rows with right-aligned toggles and subtle horizontal dividers.
  - Implemented searchable keyboard shortcuts table with key badge pills and "Reset to Defaults" action.
  - Updated [ViewModels/SettingsViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SettingsViewModel.cs) with category navigation and search filtering.
- **Automated Unit Tests**:
  - Added tests in [SwitchCast.Tests/ViewModels/SettingsViewModelTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/SettingsViewModelTests.cs) for category navigation visibility and shortcut filtering, bringing total passing tests to 124 (100% pass rate).

---

## [Phase 5.3 — Minimal Presenter Dock & Three-Mode Source Switching] - 2026-10-09

### Added (feat / UI / test / docs)
- **Three-Mode Source Switching Architecture (`PresenterSwitchMode`)**:
  - Implemented [Models/PresenterSwitchMode.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/PresenterSwitchMode.cs) supporting `LiveOnly` (default), `ActiveAndLive`, and `ActiveOnly`.
  - Implemented [Services/IWindowActivationService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IWindowActivationService.cs) and [Services/Win32WindowActivationService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Win32WindowActivationService.cs) handling native `SetForegroundWindow` and `ShowWindowAsync` (`SW_RESTORE`).
  - Added navigation cursor (`SelectedSource`), foreground tracking (`ForegroundSource`), and live on-air (`ActiveSource`) separation in [IPresentationStateService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IPresentationStateService.cs) and [PresentationStateService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/PresentationStateService.cs).
  - Integrated three-mode routing in `PresentationCoordinator.ExecuteSourceSwitchAsync`, ensuring Dock buttons, quick switcher flyout, and Global Hotkeys (`Ctrl+Shift+Right`, `Ctrl+Shift+Left`, `Ctrl+Shift+1..5`) follow the active mode.
- **Minimal Single-Row Presenter Toolbar (Both Modes)**:
  - Redesigned [Views/PresenterDockWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml) into an ultra-compact single-row toolbar in both Expanded (660×52 DIP) and Compact (460×46 DIP) modes.
  - Enforced single-line source titles with `TextTrimming="CharacterEllipsis"`, `TextWrapping="NoWrap"`, and `MaxLines="1"` with rich multi-line tooltips.
  - Added mode dropdown selector buttons with concise badges ("A+L", "A", "L"), informative tooltips, and checkmarked selection flyouts on both modes.
  - Added icon-first buttons for Pause/Resume, Blackout, Stop Presenting, and More actions (Dashboard, Output window) with full accessibility tooltips.
- **Automated Unit & Regression Tests**:
  - Added [SwitchCast.Tests/Services/WindowActivationServiceTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/WindowActivationServiceTests.cs).
  - Expanded [SwitchCast.Tests/Services/PresentationCoordinatorTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/PresentationCoordinatorTests.cs) with tests for all three switching modes, window activation error resilience, and monitor source fallbacks.
  - Expanded [SwitchCast.Tests/Services/PresentationStateServiceTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/PresentationStateServiceTests.cs) and [SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs), expanding the automated test suite to 122 passing tests (100% pass rate).

---

## [Phase 5.1 — Floating Presenter Dock UI & Window Chrome Fix] - 2026-10-08

### Fixed (fix / UI / test)
- **Window Chrome & Native Title Bar Removal**:
  - Configured `presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false)`, removing the duplicate OS caption title bar that was previously consuming ~32px and vertically compressing the dock content.
  - Implemented custom drag region on the top header bar delegating directly to the Windows window manager via `ReleaseCapture()` and `SendMessage(WindowHandle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero)`.
- **DPI-Aware Window Scaling & Work-Area Centering**:
  - Implemented `GetDpiForWindow` scaling (`scale = dpi / 96.0`) ensuring physical pixel allocations (`AppWindow.Resize`) accurately reflect DIP targets across 100%, 125%, 150%, and 200% displays.
  - Centered default opening position at top of current monitor work area via `MonitorFromWindow` and `GetMonitorInfo`.
- **2-Row Expanded & 1-Row Compact Presenter Modes**:
  - **Expanded Mode** (620×110 DIP): 2-row layout with top drag header (SwitchCast branding, live status pill, mode toggle, close button) and bottom action row (source quick switcher flyout, next/previous buttons, pause, blackout, stop, show output, show dashboard).
  - **Compact Mode** (480×54 DIP): Sleek 1-row mini toolbar with essential switching, playback controls, and expand toggle.
  - Added setting persistence for compact mode preference via `UserSettings.StartDockInCompactMode`.
- **Decoupled Dashboard Focus Navigation**:
  - Added `ShowDashboard()` / `RequestShowDashboard` on `IPresenterDockService` and `PresenterDockService`, cleanly routing dashboard activation to `_mainWindow?.Activate()` without direct UI dependencies.
- **XAML Resource Resolution & SubtleButtonStyle Fix**:
  - Resolved `Microsoft.UI.Xaml.Markup.XamlParseException` (HRESULT `0x802B000A`) caused by referencing non-existent `{ThemeResource SubtleButtonStyle}`.
  - Defined explicit local `DockSubtleButtonStyle` inside `<Grid.Resources>` of [Views/PresenterDockWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml) and added `SubtleButtonStyle` in [App.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/App.xaml) `<Application.Resources>` as an application-wide fallback.
  - Audited and verified all theme resources and brush keys across the entire Presenter Dock view.
- **Automated Unit Tests**:
  - Added `ShowDashboardCommand_CallsDockServiceShowDashboard` to [SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs), bringing total passing tests to 110 (100% pass rate).

---

## [Phase 5 — Global Hotkeys & Floating Presenter Dock] - 2026-10-08

### Added (feat / test / docs)
- **Native Win32 Global Hotkeys Engine**:
  - Implemented [Models/HotkeyModels.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/HotkeyModels.cs), [Services/IHotkeyService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IHotkeyService.cs), and [Services/Win32HotkeyService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Win32HotkeyService.cs) registering system-wide hotkeys via Win32 `RegisterHotKey` / `UnregisterHotKey`.
  - Hosted on a lightweight message-only window (`HWND_MESSAGE` = `-3`) with pinned `WndProc` delegate, capturing `WM_HOTKEY` (0x0312) messages without polling, hooks, or window focus dependencies.
  - Actions supported: Next Source (`Ctrl+Shift+Right`), Previous Source (`Ctrl+Shift+Left`), Pause/Resume (`Ctrl+Shift+P`), Blackout (`Ctrl+Shift+B`), Stop Presenting (`Ctrl+Shift+S`), Toggle Presenter Dock (`Ctrl+Shift+D`), Focus Dashboard (`Ctrl+Shift+M`), and Direct Source Switching (`Ctrl+Shift+1..5`).
- **Floating Presenter Companion Dock**:
  - Implemented [Views/PresenterDockWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml) and [Views/PresenterDockWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml.cs) as a top-level native WinUI 3 Window with `OverlappedPresenter.IsAlwaysOnTop = true`, fixed compact size (440x88), custom title bar drag handle (`AppTitleBar`), and borderless styling.
  - Built [ViewModels/PresenterDockViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/PresenterDockViewModel.cs) with status badge (Live/Paused/Blackout/Idle), direct switch flyout with live queued sources, next/previous buttons, pause toggle, blackout toggle, stop presenting, and show presentation output.
- **Single-Instance Presenter Dock Window Service**:
  - Implemented [Services/IPresenterDockService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IPresenterDockService.cs) and [Services/PresenterDockService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/PresenterDockService.cs) to manage opening, closing, and toggling dock visibility cleanly.
- **Presenter Controls & Hotkey Configuration in Settings**:
  - Added Section C in [Views/SettingsPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SettingsPage.xaml) and [ViewModels/SettingsViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SettingsViewModel.cs) for enabling global hotkeys, auto-opening dock on presentation start, keeping dock always-on-top, and displaying the active hotkey binding table.
  - Added persistence properties to [Models/UserSettings.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/UserSettings.cs).
- **Sequential Source Switching in Presentation Coordinator**:
  - Added `SwitchToNextSourceAsync()`, `SwitchToPreviousSourceAsync()`, and `SwitchToSourceIndexAsync(int index)` to [IPresentationCoordinator.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IPresentationCoordinator.cs) and [PresentationCoordinator.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/PresentationCoordinator.cs), routing directly through the serialized Latest-Request-Wins pipeline.
- **Automated Unit Test Suites**:
  - Added [SwitchCast.Tests/Services/HotkeyServiceTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/HotkeyServiceTests.cs) (hotkey lifecycle, binding models, event triggers).
  - Added [SwitchCast.Tests/Services/PresenterDockServiceTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/PresenterDockServiceTests.cs) (dock service lifecycle).
  - Added [SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/ViewModels/PresenterDockViewModelTests.cs) (presenter dock commands and state sync).
  - Expanded [SwitchCast.Tests/Services/PresentationCoordinatorTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/PresentationCoordinatorTests.cs) for quick next/previous switching, expanding the total test suite to 109 tests (100% pass rate).

---

## [Phase 4.7 — Rapid Source Switching Crash Fix & Concurrency Hardening] - 2026-10-08

### Fixed (fix / test / docs)
- **WinRT 0xC000027B Stowed Exception & Native Lifetime Hardening**:
  - Eliminated premature disposal of `emptyBitmap` in `Clear()` across `Direct3D11PreviewRenderer` and `Direct3D11PresentationRenderer`, which was disposing the underlying COM `SoftwareBitmap` while `SoftwareBitmapSource.SetBitmapAsync` was in-flight on the compositor.
  - Ensured `SoftwareBitmapSource.Dispose()` is strictly scheduled on the UI thread's `DispatcherQueue`.
- **Latest-Request-Wins Source Switching Serialization**:
  - Implemented transition sequence numbers (`_transitionSequenceNumber`, `_presentationSequenceNumber`) and requested target sources in `CaptureCoordinator` and `PresentationCoordinator`.
  - Coalesces rapid sequential requests (A -> B -> C) by dropping superseded intermediate switches immediately upon acquiring the transition semaphore, preventing duplicate/overlapping native capture session creation and frame pool destruction.
- **Synchronous Exception Boundaries in Event Handlers**:
  - Converted `OnFrameArrived` and `OnCaptureFrameArrived` from `async void` to synchronous `void` with top-level try/catch blocks, eliminating unobserved asynchronous exception escapes to the UI SynchronizationContext.
- **Session Generation Filtering in Renderers**:
  - Enhanced `ICapturePreviewRenderer` and `IPresentationOutputRenderer` with session generation checks (`long generation = 0`), discarding stale in-flight UI frame renders arriving after a session transition.
- **Automated Concurrency Regression Tests**:
  - Added [SwitchCast.Tests/Services/RapidSwitchingConcurrencyTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/RapidSwitchingConcurrencyTests.cs) with 16 automated concurrency test scenarios, expanding the test suite to 86 tests (100% pass rate).

---

## [Phase 4.6 — Performance & Stability Optimization] - 2026-10-08

### Added (perf / test / docs)
- **RefCountedSoftwareBitmap Memory Management**:
  - Implemented [RefCountedSoftwareBitmap.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/RefCountedSoftwareBitmap.cs) providing thread-safe reference-counted lifetime management around WinRT `SoftwareBitmap` instances.
  - Guarantees deterministic disposal across multiple asynchronous UI and capture consumers without GC finalizer delays or unmanaged memory growth (eliminated up to 250 MB/s allocation leak).
- **Decoupled Non-Blocking UI Delivery Pipeline**:
  - Refactored [Direct3D11PreviewRenderer.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/Direct3D11PreviewRenderer.cs) and [Direct3D11PresentationRenderer.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/Direct3D11PresentationRenderer.cs) to eliminate `TaskCompletionSource` blocking waits from capture worker threads.
  - Implemented atomic presentation gates via `Interlocked.CompareExchange`, completely eliminating worker threadpool starvation and `0xC000027B` stowed exception crash vectors.
- **Priority Separation & Preview Rate-Limiting**:
  - Implemented ~15 FPS (66ms interval) rate limiter for Dashboard Preview monitoring, reducing preview GPU-to-CPU and UI thread workload by 75%.
  - Preserved unthrottled (~30-60 FPS) delivery for dedicated Presentation Output.
- **Session Generation Tracking**:
  - Added incrementing session generation counters in [CaptureSessionManager.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/CaptureSessionManager.cs) to discard stale frames arriving across rapid source switching boundaries.
- **Direct3D Device Recovery**:
  - Added `ResetDevice()` in [Direct3D11DeviceProvider.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/Direct3D11DeviceProvider.cs) for resilient handling of DXGI device removal/reset events.
- **Performance Baseline Documentation**:
  - Documented authoritative before/after audit report in [docs/PERFORMANCE_BASELINE.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/PERFORMANCE_BASELINE.md).
- **Automated Regression Tests**:
  - Added [SwitchCast.Tests/Services/RefCountedSoftwareBitmapTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/RefCountedSoftwareBitmapTests.cs) and expanded `CaptureCoordinatorTests.cs` and `PresentationCoordinatorTests.cs`, bringing total passing tests to 70 (100% pass rate).

---

## [Stabilization & Capture Recovery] - 2026-10-08

### Fixed (fix / perf / test)
- **Direct3D11CaptureFrame Premature Disposal & Exception Storms**:
  - Eliminated synchronous `using var frame` disposal in `CaptureSessionManager.cs` that previously destroyed native WinRT `IDirect3DSurface` COM objects during asynchronous `SoftwareBitmap.CreateCopyFromSurfaceAsync` surface extraction.
  - Bound frame lifetime to complete surface copies, eliminating downstream `ObjectDisposedException`, `ArgumentException`, and `TaskCanceledException` storms.
  - Implemented `Interlocked.CompareExchange` backpressure pacing with frame pool draining to prevent threadpool starvation and real-time lag.
- **Unified Owned SoftwareBitmap Distribution**:
  - Upgraded `FrameArrivedEventArgs` to deliver independently owned `SoftwareBitmap` instances.
  - Added `RenderBitmapAsync(SoftwareBitmap)` to `ICapturePreviewRenderer` and `IPresentationOutputRenderer`, allowing both dashboard preview and presentation output to share a single GPU-to-CPU copy without redundant concurrent surface reads.
- **Accurate Presentation Status**:
  - Ensured `PresentationCoordinator` and `DashboardViewModel` transition cleanly from `Starting` to `Active` only when capture frames are confirmed.

### Added (feat / test)
- **Win32 GDI Diagnostic Capture Service**:
  - Implemented [IWin32DiagnosticCaptureService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/IWin32DiagnosticCaptureService.cs) and [Win32DiagnosticCaptureService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/Win32DiagnosticCaptureService.cs) based on reference patterns from AutoSnap (`PrintWindow` with `PW_RENDERFULLCONTENT (0x02)` and `BitBlt` fallbacks) with direct conversion of 32-bit DIB sections into WinUI 3 `SoftwareBitmap`.
- **Automated Unit Tests**:
  - Added [SwitchCast.Tests/Services/Win32DiagnosticCaptureServiceTests.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/Services/Win32DiagnosticCaptureServiceTests.cs) and expanded `CaptureCoordinatorTests.cs`, bringing the test suite to 61 tests (100% pass rate).

---

## [Phase 4] - 2026-10-08

### Added (feat / test / docs)
- **Dedicated Presentation Output Window**:
  - Implemented [Views/PresentationWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresentationWindow.xaml) and [Views/PresentationWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresentationWindow.xaml.cs) as a separate, shareable native WinUI 3 Window titled `"SwitchCast Presentation Output"`.
  - Configured 1280x720 initial client dimensions (16:9), resizable, moveable across monitors, without `WDA_EXCLUDEFROMCAPTURE` to ensure direct discovery in Google Meet, Zoom, and Microsoft Teams.
  - Implemented visual states: Standby Screen ("Ready to Present"), Live Video Canvas (`Stretch="Uniform"` letterbox/pillarbox), Paused indicator pill, and 100% opaque Blackout overlay.
- **Single-Instance Presentation Window Service**:
  - Implemented [IPresentationWindowService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IPresentationWindowService.cs) and [PresentationWindowService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/PresentationWindowService.cs) to ensure idempotent window opening, activation/focus, and clean teardown on closure.
- **Unified Frame Delivery Architecture & Presentation Renderer**:
  - Enhanced [ICaptureCoordinator.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/ICaptureCoordinator.cs) with `FrameArrived` event distribution, enabling a single underlying capture session to supply both local preview and shareable output renderers simultaneously without redundant captures.
  - Implemented [IPresentationOutputRenderer.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/IPresentationOutputRenderer.cs) and [Direct3D11PresentationRenderer.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/Direct3D11PresentationRenderer.cs) providing real-time GPU frame conversion, frame pacing, freeze-frame pause retention, and blackout clearing.
- **Presentation Coordinator & Presenter Controls**:
  - Implemented [IPresentationCoordinator.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IPresentationCoordinator.cs) and [PresentationCoordinator.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/PresentationCoordinator.cs) managing presentation lifecycle (`Idle`, `Starting`, `Active`, `Paused`, `Blackout`, `Error`), continuous source switching, and synchronized state transitions.
- **Dashboard Presentation UI & XAML MVVM Binding Fix**:
  - Updated [DashboardPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/DashboardPage.xaml) with Section B (Presentation Output Controls), output window status indicator, Start/Stop presentation actions, Pause/Resume toggle, and Blackout button.
  - Resolved reported XLS0432 diagnostics and verified all XAML bindings against `DashboardViewModel.cs`.
- **Automated Unit Tests**:
  - Expanded test suite from 38 to 57 unit tests in [SwitchCast.Tests](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests) verifying presentation coordinator, presentation window states, and dashboard commands (100% pass rate).

### Fixed (fix)
- **RoGetActivationFactory HSTRING Marshaling**: Replaced invalid `[MarshalAs(UnmanagedType.HString)] string` P/Invoke parameter with native `IntPtr` handle and safe allocation/deletion lifecycle (`WindowsCreateString` and `WindowsDeleteString`), resolving runtime `MarshalDirectiveException` (0x80131535).

---

## [Phase 3] - 2026-10-08

### Added (feat / test / docs)
- **Native Windows Graphics Capture Engine**:
  - Implemented COM interop [IGraphicsCaptureItemInterop.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/Interop/IGraphicsCaptureItemInterop.cs) for `GraphicsCaptureItem` creation from `HWND` and `HMONITOR`.
  - Implemented [GraphicsCaptureItemFactory.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/GraphicsCaptureItemFactory.cs) validating window validity and owning PID cross-checks to prevent HWND reuse security hazards.
  - Implemented [Direct3D11DeviceProvider.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/Direct3D11DeviceProvider.cs) providing hardware-accelerated Direct3D 11 devices with WARP fallback and WinRT `IDirect3DDevice` projections.
  - Implemented [CaptureSessionManager.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/CaptureSessionManager.cs) managing `Direct3D11CaptureFramePool`, cursor capture toggles, dynamic surface resizing, and fail-closed disposal on source close.
  - Implemented [Direct3D11PreviewRenderer.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/Direct3D11PreviewRenderer.cs) converting GPU surfaces into `SoftwareBitmapSource` with real-time frame pacing.
  - Implemented [CaptureCoordinator.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Capture/CaptureCoordinator.cs) governing serialized state machine transitions (`Idle`, `Starting`, `Capturing`, `Stopping`, `Failed`).
- **Dashboard Live Preview UI**:
  - Implemented live video surface in [Views/DashboardPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/DashboardPage.xaml).
  - Added source switcher ComboBox allowing instant preview switching between queued sources.
  - Added "Start Live Preview", "Stop Preview" buttons, live indicator pill, and error InfoBars.
  - Integrated [ViewModels/DashboardViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/DashboardViewModel.cs) with reactive visibility and error notifications.
- **Automated Unit Tests**:
  - Expanded test suite from 30 to 38 unit tests in [SwitchCast.Tests](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests) covering preview commands, source switching, and coordinator failure transitions (100% pass rate).
- **Git Baseline Repository**:
  - Created `.gitignore` and established baseline commit (`651e1a1: chore: establish SwitchCast Phase 2 baseline`).

---

## [Phase 2] - 2026-10-08

### Added (feat / test / docs)
- **Native Window Discovery Engine**:
  - Implemented [IWindowDiscoveryService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IWindowDiscoveryService.cs) and [Win32WindowDiscoveryService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Win32WindowDiscoveryService.cs) using `EnumWindows`, `IsWindowVisible`, `GetWindowTextW`, `DwmGetWindowAttribute` (`DWMWA_CLOAKED`), `GetWindowLongPtr` (`WS_EX_TOOLWINDOW`), and process name retrieval.
  - Excluded SwitchCast self-windows and empty title/system utility windows safely.
- **Native Monitor Discovery Engine**:
  - Implemented [IMonitorDiscoveryService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/IMonitorDiscoveryService.cs) and [Win32MonitorDiscoveryService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Win32MonitorDiscoveryService.cs) using `EnumDisplayMonitors` and `GetMonitorInfo`.
  - Accurately captures monitor bounds, dimensions, and primary/secondary flags across arbitrary virtual desktop coordinates.
- **Presenter Selection & Reconciliation Architecture**:
  - Enhanced [PresentationStateService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/PresentationStateService.cs) with `IsSourceSelected`, `ToggleSourceSelection`, and `ReconcileAvailability(IReadOnlySet<string> activeDiscoveredIds)` to retain selections when sources are closed or disconnected.
- **Sources Management UI & Filtering**:
  - Upgraded [Views/SourcesPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SourcesPage.xaml) with dynamic category counters (`Application Windows (N)`, `Displays & Monitors (M)`), title/process real-time search box, manual refresh button, progress indicator, and queued presentation footer.
  - Added [SelectableSourceItem.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SelectableSourceItem.cs) with interactive checkbox bindings.
- **Dashboard Source Queue Integration**:
  - Bound [Views/DashboardPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/DashboardPage.xaml) to authoritative queued sources in [DashboardViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/DashboardViewModel.cs).
- **Automated Unit Tests**:
  - Expanded unit test suite from 19 to 30 tests in [SwitchCast.Tests](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests) with 100% pass rate.

### Fixed (fix)
- Investigated Visual Studio SplitView XAML binding diagnostic and identified root cause in Windows App SDK 1.5 package (`Microsoft.WinUI\Themes\generic.xaml:35014`). Documented as upstream framework bug with zero runtime functional impact.
- Added `VCInstallPath` overrides in `Directory.Build.props` to ensure seamless .NET desktop builds in Visual Studio installations without C++ MSVC toolchains.

---

## [Phase 1] - 2026-10-08

### Added (feat / test / build)
- **WinUI 3 Modern Desktop Application Shell**:
  - Replaced legacy WinForms stub with .NET 8 WinUI 3 project targeting `net8.0-windows10.0.19041.0` with Windows App SDK 1.5.
  - Implemented [MainWindow.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/MainWindow.xaml) with responsive `NavigationView` and theme application.
  - Added [app.manifest](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/app.manifest) with PerMonitorV2 DPI awareness.
- **Dependency Injection & MVVM**:
  - Configured DI container in [App.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/App.xaml.cs) using `Microsoft.Extensions.DependencyInjection`.
  - Implemented ViewModels using `CommunityToolkit.Mvvm`: [MainViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/MainViewModel.cs), [DashboardViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/DashboardViewModel.cs), [SourcesViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SourcesViewModel.cs), [SettingsViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SettingsViewModel.cs).
- **Core Domain & Presentation State Management**:
  - Added models: [PresentationStatus.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/PresentationStatus.cs), [SourceType.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/SourceType.cs), [CaptureSource.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/CaptureSource.cs), [WindowSource.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/WindowSource.cs), [MonitorSource.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/MonitorSource.cs), [UserSettings.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Models/UserSettings.cs).
  - Implemented [PresentationStateService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/PresentationStateService.cs) for centralized, thread-safe presentation state and source queuing.
- **Settings & Theme Infrastructure**:
  - Implemented [ApplicationSettingsService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/ApplicationSettingsService.cs) providing local JSON settings persistence under `%LOCALAPPDATA%\SwitchCast\settings.json`.
  - Added dynamic System / Light / Dark theme switching with immediate UI updating and restart persistence.
- **Fluent Desktop UI Views**:
  - [DashboardPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/DashboardPage.xaml): Presentation status cards, empty workspace banner, quick actions with phase tooltips.
  - [SourcesPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SourcesPage.xaml): Category selector tabs for Windows vs Displays with discovery empty state.
  - [SettingsPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SettingsPage.xaml): Theme selection, window dimension options, and runtime environment metadata diagnostics.
- **Automated Unit Tests**:
  - Created [SwitchCast.Tests.csproj](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/SwitchCast.Tests/SwitchCast.Tests.csproj) containing 19 unit tests across 5 test classes verifying services, models, viewmodels, and persistence (100% pass rate).

---

## [Phase 0] - 2026-10-08

### Added (chore / docs)
- **Root Agent Rules**: Created [AGENTS.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/AGENTS.md) defining the 12 mandatory rules and 10-step agent workflow.
- **Agent Operational Harness**:
  - Created [.agents/README.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/README.md)
  - Created [.agents/PROJECT_STATE.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/PROJECT_STATE.md)
  - Created [.agents/HANDOFF.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/HANDOFF.md)
  - Created [.agents/CHANGELOG.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/CHANGELOG.md)
  - Created [.agents/TASK_TEMPLATE.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/TASK_TEMPLATE.md)
- **Agent Skills**:
  - Created [switchcast-architect/SKILL.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/skills/switchcast-architect/SKILL.md)
  - Created [switchcast-winui/SKILL.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/skills/switchcast-winui/SKILL.md)
  - Created [switchcast-capture/SKILL.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/skills/switchcast-capture/SKILL.md)
  - Created [switchcast-security/SKILL.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/skills/switchcast-security/SKILL.md)
  - Created [switchcast-qa/SKILL.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/skills/switchcast-qa/SKILL.md)
  - Created [switchcast-release/SKILL.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/skills/switchcast-release/SKILL.md)
- **Technical & Architecture Documentation**:
  - Created [docs/PRODUCT_REQUIREMENTS.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/PRODUCT_REQUIREMENTS.md)
  - Created [docs/SYSTEM_ARCHITECTURE.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/SYSTEM_ARCHITECTURE.md)
  - Created [docs/DEVELOPMENT_ROADMAP.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/DEVELOPMENT_ROADMAP.md)
  - Created [docs/CODING_STANDARDS.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/CODING_STANDARDS.md)
  - Created [docs/TESTING_STRATEGY.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/TESTING_STRATEGY.md)
  - Created [docs/SECURITY_MODEL.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/SECURITY_MODEL.md)
  - Created [docs/decisions/ADR-0001-architecture.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/decisions/ADR-0001-architecture.md)
- **Static Analysis & Formatting**:
  - Created [.editorconfig](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.editorconfig) configured for .NET 8 / WinUI 3 conventions.
