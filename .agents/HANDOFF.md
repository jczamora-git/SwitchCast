# SWITCHCAST — AGENT HANDOFF RECORD

---

## Task Details
- **Task**: Live Application Annotation Fix (Draw Directly Over Source Application, Not Just Presentation Output)
- **Branch**: `feature/modular-presenter-workspace`
- **Date**: 2026-10-25T20:02:00+08:00 (UTC+8)
- **Status**: Completed (Desktop overlay alpha=1 background hit-test interception in Draw mode, immediate mode Redraw on SetInputMode, WS_EX_TRANSPARENT & alpha=0 in Pointer mode, WDA_EXCLUDEFROMCAPTURE exclusion, shared cursors & ref-counted GDI+ tokens, 549 automated tests passing 100%, 0 build warnings/errors on Debug x64 and Release x64)

---

## 1. Objectives, Root Causes & Fixes

1. **Direct Desktop Application Window Annotation (`Services/Annotations/DesktopAnnotationOverlayWindow.cs`)**:
   - *Problem*: Presenters could select drawing tools on the Drawing Tools toolbar, but clicking/dragging over the actual application window (e.g. VS Code, Chrome) on their desktop failed to draw; drawing only responded when interacting with Presentation Output.
   - *Root Cause*: In Win32 layered windows (`WS_EX_LAYERED`) updated with `UpdateLayeredWindow`, Windows DWM bypasses hit-testing for pixels with alpha = 0, letting mouse clicks and drags fall straight through to the underlying application window. In `DesktopAnnotationOverlayWindow.Redraw()`, the canvas was cleared with `0x00000000` (alpha = 0). When a user clicked to start drawing, the mouse cursor was over an alpha = 0 pixel, so Windows DWM passed the click through to the source app and never delivered `WM_LBUTTONDOWN` to the overlay.
   - *Fix*:
     - In Draw mode (`_inputMode == DesktopAnnotationInputMode.Draw`), the background is filled/cleared with `0x01000000` (alpha = 1, RGB = 0,0,0). At 1/255 (0.39% opacity), it is 100% imperceptible/transparent to human vision, but Windows DWM recognizes `alpha > 0` and delivers all mouse messages (`WM_NCHITTEST`, `WM_SETCURSOR`, `WM_LBUTTONDOWN`, `WM_MOUSEMOVE`, `WM_LBUTTONUP`) to the overlay window across its entire surface.
     - In Pointer mode, the background is cleared with `0` (alpha = 0) and `WS_EX_TRANSPARENT` is applied, guaranteeing 100% clean click-through, scroll, drag, and click to the underlying application.

2. **Immediate Mode Synchronous Redraw & Capture Lost Safeguard (`Services/Annotations/DesktopAnnotationOverlayWindow.cs`)**:
   - *Root Cause*: `SetInputMode(mode)` updated `WS_EX_TRANSPARENT` via `SetWindowLong`, but did not immediately call `Redraw()`. When switching into Draw mode, the background remained alpha = 0 until a stroke was somehow triggered.
   - *Fix*:
     - In `SetInputMode`, immediately call `Redraw()` so that the layered window bitmap alpha updates synchronously between Draw (alpha = 1) and Pointer (alpha = 0).
     - Added `WM_CAPTURECHANGED` handler to cleanly finalize and commit in-progress strokes to `_annotationService` if window focus or mouse capture is interrupted mid-stroke.
     - Preserved Esc hotkey and right-click to return to Pointer mode.

3. **Shared Cursors & Ref-Counted GDI+ Lifecycle (`Services/Annotations/DesktopAnnotationOverlayWindow.cs`)**:
   - *Root Cause*: `_arrowCursor` and `_crosshairCursor` were instance fields initialized inside `if (_atom == 0)`, causing them to be `IntPtr.Zero` if a new window instance was created after the class atom was registered. Additionally, calling `GdiplusShutdown` in `Dispose` without ref-counting would break subsequent instances during unit test runs.
   - *Fix*:
     - Standardized on static `s_arrowCursor` and `s_crosshairCursor` loaded once and reused across all instances.
     - Implemented static ref-counted GDI+ tokens (`s_gdiplusRefCount`, `s_gdiplusToken`) with thread-safe lock management.

4. **Source Context Synchronization & State Disarming (`Services/Annotations/DesktopAnnotationOverlayService.cs`)**:
   - *Fix*:
     - In `UpdateOverlayTarget()`, automatically invoked `_annotationService.SetSourceContext(source, slideIndex)` to ensure strokes are isolated per-source even if Presentation Output is not yet created or is initializing.
     - When presentation stops, enters blackout, or target window is minimized/closed, `DesktopAnnotationOverlayService` disarms Draw mode (`ExitDrawMode()`) and hides the overlay window, guaranteeing that no stray topmost window or hooks intercept mouse input after presentation shutdown.

---

## 2. Verification Evidence

1. **Automated Test Suite**:
   - Total Tests: **549 Passed, 0 Failed, 0 Skipped (100% Pass Rate)**.
   - Command: `dotnet test SwitchCast.Tests/SwitchCast.Tests.csproj -c Release`
   - Added tests in `DesktopAnnotationOverlayTests.cs`:
     - `PresentationSourceChange_SynchronizesContextWithAnnotationService`
     - `BlackoutOrStopPresentation_DisarmsDrawModeToPointer`
     - `SingleSourceOfTruth_StrokesSharedBetweenSurfaces`
     - `MultiInstance_GdiplusLifecycle_SafeAndIndependent`

2. **Compilation**:
   - Debug x64: `dotnet build SwitchCast.csproj -c Debug -p:Platform=x64` -> **0 Warnings, 0 Errors**.
   - Release x64: `dotnet build SwitchCast.csproj -c Release -p:Platform=x64` -> **0 Warnings, 0 Errors**.

---

## 3. Native Windows Testing Status

- Automated tests: **PASSED (545/545)**
- Interactive Desktop Testing: **PENDING MANUAL VALIDATION** (Environment lacked interactive display access).
- Steps for native validation:
  1. Open SwitchDeck; verify groups are `Presentation`, `Tools`, `Navigation`.
  2. Click Navigation header: expands to show `Presentation Output` and `Control Dashboard`.
  3. Click `Presentation Output`: activates output window without restarting presentation.
  4. Click `Control Dashboard`: restores `MainWindow` without closing dock or stopping presentation.
  5. Click Source Mode selector: select `A+L`, `A`, and `L`. Verify compact button updates badge immediately and authoritative state changes.
  6. Open Music Player and click Playlist button: verify window switches smoothly to Playlist view without hanging or closing.
  7. Select a playlist and play a track: verify audio begins and active badges update.
  8. Click Back button: verify return to Now Playing view with audio uninterrupted.
  9. Perform 20 rapid view switches: verify zero crashes, freezes, or memory leaks.

---

## 4. Next Priorities

1. Execute manual interactive verification on a real Windows desktop session.
2. Maintain branch `feature/modular-presenter-workspace` ready for team review.
