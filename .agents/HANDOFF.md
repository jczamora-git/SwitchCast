# SWITCHCAST — AGENT TASK HANDOFF

- **Task**: Fix GPU Toggle Runtime Crash & Add SwitchDeck Stop Button
- **Date**: 2026-10-26
- **Branch**: `feature/modular-presenter-workspace`
- **Working Version**: `1.5.9-unreleased` (`SwitchCast.csproj` remains `1.5.1`)
- **Status**: Implemented & Automated Verification Passed (Gates 1, 2, 3)

---

## 1. Problem Statements & Root Cause Analysis

### A. GPU Toggle Runtime Crash (Secondary Session FailFast)
- **Symptom**: Launch app with GPU toggle OFF -> Start presenting (SoftwareBitmap) -> Stop presenting -> Toggle GPU ON at runtime in Settings -> Start presenting -> App hangs and crashes.
- **Evidence & Root Cause Discovery**:
  - Windows Event Viewer Application Error logs showed a critical crash at 2:50:08 PM (`0x80131623` FailFast in `coreclr.dll`).
  - The exact message was: `A callback was made on a garbage collected delegate of type 'SwitchCast!SwitchCast.Views.PresenterDockTriggerWindow+WNDPROC::Invoke'`.
  - In `PresenterDockTriggerWindow.cs`, the static window class `SwitchCast_DockTriggerWindow` was registered once with `_atom`, but its `lpfnWndProc` was passed an instance delegate `_wndProc`. When presentation stopped, the first `PresenterDockWindow` was closed and collected by GC. When presentation started a second time (e.g. after toggling GPU in Settings), `AutoOpenPresenterDock` instantiated a new dock, which invoked `CreateWindowEx` using the already-registered atom. The OS dispatched `WM_NCCREATE` into the collected delegate function pointer, causing an immediate CLR FailFast crash.
  - Additionally, `Direct3D11GpuPresentationRenderer.DetachFromPanelInternal()` called `NativeDirect3D11.SetSwapChainOnPanel(_swapChainPanel, IntPtr.Zero)` synchronously from background threads, and `PresentationWindowService` was not enforcing UI thread dispatch for window creation/activation/destruction.

### B. Missing Stop Presentation Button in SwitchDeck
- **Symptom**: SwitchDeck provided Pause and Blackout buttons but lacked a dedicated "Stop Presentation" button to immediately halt presentations without requiring switching back to the Control Dashboard.

---

## 2. Key Changes Implemented

1. **Win32 Static WNDPROC Routing (`Views/PresenterDockTriggerWindow.cs`)**:
   - Replaced instance `WNDPROC` with a static readonly `s_staticWndProc` and `s_instances` concurrent dictionary (`ConcurrentDictionary<IntPtr, PresenterDockTriggerWindow>`).
   - `StaticWndProc` routes incoming messages to the active instance if present, and falls back safely to `DefWindowProc`.
   - Cleanly unregisters from `s_instances` on `WM_DESTROY` and `Dispose()`.
   - Added unit test `PresenterDockTriggerWindow_RecreationLifecycle_DoesNotThrow` in `GpuPresentationPipelineTests.cs` (and linked in `SwitchCast.Tests.csproj`).

2. **Thread-Safe Panel Teardown & Window Dispatch (`Services/Capture/Direct3D11GpuPresentationRenderer.cs`, `Services/PresentationWindowService.cs`)**:
   - Marshaled `NativeDirect3D11.SetSwapChainOnPanel(panel, IntPtr.Zero)` safely to the UI thread via `_dispatcherQueue` if invoked from background threads during teardown.
   - Enforced UI thread dispatching via `DispatcherQueue` in `PresentationWindowService.ShowPresentationWindow()` and `ClosePresentationWindow()`.

3. **SwitchDeck Stop Presentation Button (`Views/PresenterDockWindow.xaml`)**:
   - Added `StopButton` with standard square stop glyph (`&#xE71A;`) in the expanded Presentation controls group.
   - Bound to `x:Bind ViewModel.StopPresentationCommand` with `IsEnabled="{x:Bind ViewModel.IsPresenting, Mode=OneWay}"`.

---

## 3. Verification Evidence

- **Gate 1 (Debug Build x64)**: `dotnet build SwitchCast.csproj -c Debug -p:Platform=x64`
  - Result: **0 Warning(s), 0 Error(s)**. Build Succeeded.
- **Gate 2 (Unit Tests Release)**: `dotnet test SwitchCast.Tests/SwitchCast.Tests.csproj -c Release`
  - Result: **Passed: 628, Failed: 0, Skipped: 0 (100% pass rate)**.
- **Gate 3 (Release Build x64)**: `dotnet build SwitchCast.csproj -c Release -p:Platform=x64`
  - Result: **0 Warning(s), 0 Error(s)**. Build Succeeded.
- **Gate 4 (Manual GUI)**: Ready for manual validation in interactive session.
  - [ ] Launch (GPU OFF) -> Start Presenting -> Stop -> Toggle GPU ON -> Start Presenting (verify clean startup & rendering).
  - [ ] Launch with GPU ON -> Start Presenting (verify direct swapchain rendering).
  - [ ] SwitchDeck Stop: Click Stop button on SwitchDeck (verify presentation stops cleanly, output window closes, MainWindow remains open).

---

## 4. Scope Compliance
- `<Version>` in `SwitchCast.csproj` preserved at `1.5.1`.
- No unrelated refactoring or package upgrades performed.
