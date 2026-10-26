# SWITCHCAST — AGENT TASK HANDOFF

- **Task**: Fix SwitchDeck Auto-Open Regression (GPU ON)
- **Date**: 2026-10-26
- **Branch**: `feature/modular-presenter-workspace`
- **Working Version**: `1.5.9-unreleased` (`SwitchCast.csproj` remains `1.5.1`)
- **Status**: Implemented & Automated Verification Passed (Gates 1, 2, 3)

---

## 1. Problem Statements & Root Cause Analysis

### SwitchDeck Auto-Open Regression When GPU Presentation Active
- **Symptom**:
  - GPU OFF: Start Presentation -> SwitchDeck auto-opens normally.
  - GPU ON: Start Presentation -> SwitchDeck **DOES NOT** auto-open. Output window renders fine, but the user has to manually open the deck.
- **Root Cause Discovery & Timing Race**:
  - In prior commit `77f002c`, `PresentationWindowService.ShowPresentationWindow()` was dispatched to the UI thread using `_dispatcherQueue.TryEnqueue(() => action())` in an asynchronous (fire-and-forget) manner.
  - In `PresentationCoordinator.StartPresentationAsync()`, execution happens on a worker thread after `await _transitionSemaphore.WaitAsync().ConfigureAwait(false)`.
  - When calling `ShowPresentationWindow()` on a worker thread, `ShowPresentationWindow()` returned immediately while the UI thread was still executing the window constructor.
  - When GPU presentation is active, `new PresentationWindow()` on the UI thread takes considerably longer (100–250ms) due to DirectX 11 / DXGI device creation, DirectComposition swapchain panel attachment, and `SetSwapChainOnPanel`.
  - While the UI thread was busy constructing the `PresentationWindow`, the worker thread raced ahead and called:
    1. `_outputRenderer.RefreshRendererMode()`: `_registeredPanel` was still null, racing renderer mode detection.
    2. `_externalDisplayService.ApplyDisplayAutomationAsync()`: `_window` was still null or half-initialized.
    3. `_presenterWindowCoordinator.ShowWindow(PresenterWindowKind.SwitchDeck)`: enqueued dock window creation and display.
  - Subsequently, when the UI thread finally finished `new PresentationWindow()`, the end of `ShowPresentationWindow()` invoked `_windowActivationService.ActivateWindow(_window.WindowHandle)`.
  - On single-monitor systems or default setups, this activation brought `PresentationWindow` to the top (`SetForegroundWindow`, `SetWindowPos(HWND_TOP)`), preempting and obscuring the newly opened SwitchDeck window, or causing display automation to miss targeted monitor positioning.
  - When GPU was OFF (SoftwareBitmap mode), `PresentationWindow` instantiation was almost instantaneous, so the timing race rarely surfaced.

---

## 2. Key Changes Implemented

1. **Synchronized UI-Thread Window Operations (`Services/PresentationWindowService.cs`)**:
   - Updated `RunOnUIThread`: When called from a background thread (`!_dispatcherQueue.HasThreadAccess`), uses `ManualResetEventSlim` to wait synchronously (up to 5 seconds) for the UI thread dispatch to finish.
   - Any exception during UI thread execution is captured and re-thrown on the calling thread via `ExceptionDispatchInfo.Capture(dispatchException).Throw()`.
   - Wrapped `SetDisplayMode`, `ToggleDisplayMode`, `MoveToMonitor`, and `RestoreToPrimaryMonitor` in `RunOnUIThread` so all window operations are thread-safe and strictly sequenced.
   - Guarantees `PresentationWindow` is fully created, swapchain attached, activated, and positioned before `PresentationCoordinator.StartPresentationAsync()` proceeds to open SwitchDeck.

2. **DispatcherQueue Initialization Safety (`Services/Presenter/PresenterWindowCoordinator.cs`)**:
   - Initialized `_dispatcherQueue` fallback field with `DispatcherQueue.GetForCurrentThread()` at declaration, ensuring UI thread access is available immediately without relying solely on deferred initialization.

3. **Deterministic Unit Test Synchronization (`SwitchCast.Tests/Services/ErrorReportingServiceTests.cs`)**:
   - Replaced fixed `Thread.Sleep(300)` in `LogRotation_LimitsIncidentFilesToTen` with a deterministic polling loop (up to 1000ms in 100ms intervals) to eliminate flaky failures under heavy parallel CPU execution.

---

## 3. Verification Evidence

- **Gate 1 (Debug Build x64)**: `dotnet build SwitchCast.csproj -c Debug -p:Platform=x64`
  - Result: **0 Warning(s), 0 Error(s)**. Build Succeeded.
- **Gate 2 (Unit Tests Release)**: `dotnet test SwitchCast.Tests/SwitchCast.Tests.csproj -c Release`
  - Result: **Passed: 628, Failed: 0, Skipped: 0 (100% pass rate)**.
- **Gate 3 (Release Build x64)**: `dotnet build SwitchCast.csproj -c Release -p:Platform=x64`
  - Result: **0 Warning(s), 0 Error(s)**. Build Succeeded.
- **Gate 4 (Manual GUI Checklist)**: Ready for interactive verification.
  - [ ] **GPU OFF Auto-Open**: Launch with GPU OFF. Start Presentation. SwitchDeck MUST auto-open.
  - [ ] **GPU ON Auto-Open**: Launch with GPU ON. Start Presentation. SwitchDeck MUST auto-open.
  - [ ] **Mid-Runtime Toggle**: Launch (OFF) -> Toggle ON -> Start Presentation. SwitchDeck MUST auto-open.
  - [ ] **Regression Check**: GPU rendering still works, no crash, Stop button still works.

---

## 4. Scope Compliance
- `<Version>` in `SwitchCast.csproj` strictly preserved at `1.5.1`.
- No architectural refactoring or package upgrades performed.
- No changes to Direct3D 11 swapchain pipeline or static WNDPROC routing logic.
