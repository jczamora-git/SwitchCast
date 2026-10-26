# SWITCHCAST — AGENT TASK HANDOFF

- **Task**: Surgical Fixes for SwitchDeck Regression & Native Crash
- **Date**: 2026-10-26
- **Branch**: `feature/modular-presenter-workspace`
- **Working Version**: `1.5.10-unreleased` (`SwitchCast.csproj` remains `1.5.1`)
- **Status**: Implemented & Automated Verification Passed (Gates 1, 2, 3)

---

## 1. Problem Statements & Root Cause Analysis

### Issue A — UI/Logic Regression (SwitchDeck Early Return, Duplicate Show, Active Mode Race, Idle Self-Close)
1. **Early Return in `StartPresentationAsync`**:
   - **Root Cause**: In `DashboardViewModel.OnSelectedPresentationSourceChanged`, when presentation starts, `HasActivePresentation` evaluated to true while `_presentationCoordinator.CurrentPresentationSource` was still `null`. WinUI ComboBox binding triggered `OnSelectedPresentationSourceChanged`, which invoked `SwitchPresentationSourceAsync`, incrementing `_presentationSequenceNumber`. When `StartPresentationAsync` awaited source startup, it evaluated `Volatile.Read(ref _presentationSequenceNumber) != sequence` and exited early before reaching `_presentationStateService.SetStatus(PresentationStatus.Active)`, `_sessionDiagnostics?.UpdateState("Presenting")`, or `ShowWindow(SwitchDeck)`.
   - **Fix**: Guarded `OnSelectedPresentationSourceChanged` with `Status != PresentationStatus.Starting`. Additionally, in `PresentationCoordinator.StartPresentationAsync`, if the sequence increment targets the identical source ID, allow the start to complete normally.
2. **Duplicate Show**:
   - **Root Cause**: Both `DashboardViewModel.StartPresentationAsync` and `PresentationCoordinator.StartPresentationAsync` called `_presenterWindowCoordinator.ShowWindow(PresenterWindowKind.SwitchDeck)`, firing `[PresenterWindow] SwitchDeck state: Visible` twice at identical timestamps.
   - **Fix**: Removed the redundant call from `DashboardViewModel.StartPresentationAsync`.
3. **Active/Live Mode Race**:
   - **Root Cause**: In Active and Active+Live modes, `Win32WindowActivationService.ActivateSource` calls `SetForegroundWindow` on the external app HWND. WinUI's `_window.Activate()` fought for focus with the target app, and once the target app settled, it obscured SwitchDeck.
   - **Fix**: SwitchDeck is shown with `SW_SHOWNOACTIVATE`. A 150ms settling delay allows target app activation to settle, after which `ReassertTopmost()` re-asserts `HWND_TOPMOST` without stealing focus.
4. **Idle Self-Close**:
   - **Root Cause**: `PresentationWindow.Cleanup()` contained a rogue block reaching directly into `IPresenterWindowCoordinator.CloseAll()`. Whenever the presentation output window was cleaned up or closed during an idle/unstarted state, it destroyed SwitchDeck.
   - **Fix**: Removed `coordinator.CloseAll()` from `PresentationWindow.Cleanup()`. Presenter window lifecycle is authoritatively managed solely by `PresentationCoordinator.StopPresentationAsync()`.

### Issue B — Native Crash with GPU Presentation ON & Deadlock
1. **`RunOnUIThread` Deadlock**:
   - **Root Cause**: Blocking `ManualResetEventSlim.Wait(5s)` in `PresentationWindowService.RunOnUIThread` on background threads holding `_transitionSemaphore` deadlocked if the UI thread was awaiting coordinator state.
   - **Fix**: Replaced blocking wait with non-blocking UI thread dispatch via `_dispatcherQueue.TryEnqueue()` and asynchronous methods.
2. **GPU Swapchain Teardown & Serialization Race**:
   - **Root Cause**: Worker thread freed DXGI swapchain COM pointers while `SetSwapChainOnPanel(panel, IntPtr.Zero)` was still asynchronously in flight on the UI thread, causing compositor access violations (`0xc0000005`). Additionally, `ID3D11DeviceContext` was not drained with `ClearState` and `Flush`.
   - **Fix**: Added native `ClearState` (slot 110) and `Flush` (slot 111) to `NativeDirect3D11`. Synchronously wait for `SwapChainPanel` detachment on the UI thread before releasing native COM pointers. Serialized `StartPresentationAsync` against active stop tasks with a 500ms rapid start/stop guard.

---

## 2. Key Changes Implemented

1. **`Services/PresentationCoordinator.cs`**:
   - Handled sequence supersession on identical source targets so `StartPresentationAsync` is not aborted.
   - Set settling delay to 150ms in `StartPresentationAsync` and `ExecuteSourceSwitchAsync`.
   - Added 500ms rapid start/stop guard against teardown collisions.
2. **`ViewModels/DashboardViewModel.cs`**:
   - Added `Status != PresentationStatus.Starting` check in `OnSelectedPresentationSourceChanged`.
   - Removed redundant `AutoOpenPresenterDock` call from `StartPresentationAsync`.
3. **`Views/PresentationWindow.xaml.cs`**:
   - Removed rogue `coordinator?.CloseAll()` from `Cleanup()`.
4. **`Services/Capture/Direct3D11GpuPresentationRenderer.cs` & `Services/Capture/Interop/NativeDirect3D11.cs`**:
   - Added `ClearState` and `Flush` native calls.
   - Synchronously await `SwapChainPanel` detachment before releasing native DXGI swapchain.
5. **`Services/IPresentationWindowService.cs` & `Services/PresentationWindowService.cs`**:
   - Converted blocking `RunOnUIThread` to non-blocking dispatch and async methods.
6. **`Views/PresenterDockWindow.xaml.cs`, `Services/IPresenterDockService.cs`, `Services/PresenterDockService.cs`, `Services/Presenter/PresenterWindowCoordinator.cs`**:
   - Added `ShowNoActivate()` and `ReassertTopmost()`.
   - Defaulted `ShowDock()` to `activate: false`.
7. **`SwitchCast.Tests/`**:
   - Added regression tests in `PresentationCoordinatorTests.cs` and `DashboardViewModelTests.cs`. 632 tests passing.

---

## 3. Verification Evidence

- **Debug x64 Build**: `dotnet build SwitchCast.csproj -c Debug -p:Platform=x64` -> **PASS (0W, 0E)**.
- **Release Test Suite**: `dotnet test SwitchCast.Tests/SwitchCast.Tests.csproj -c Release` -> **PASS (632 passed, 0 failed, 0 skipped)**.
- **Release x64 Build**: `dotnet build SwitchCast.csproj -c Release -p:Platform=x64` -> **PASS (0W, 0E)**.
- **Commits Created**:
  - `7b51075`: `fix(ui): restore presenting state, remove duplicate deck show, fix active mode z-order`
  - `daeb611`: `fix(gpu): serialize swapchain teardown and prevent runonuithread deadlock`
  - Current HEAD commit: `daeb611` (Code base verified).

---

## 4. Manual Verification Gates Checklist (Interactive Desktop)

- [ ] **Auto-Open (GPU OFF)**: Start presentation with GPU OFF. SwitchDeck auto-opens immediately.
- [ ] **Auto-Open (GPU ON)**: Start presentation with GPU ON. SwitchDeck auto-opens immediately.
- [ ] **Active Mode**: Switch to Active and Active+Live modes. SwitchDeck remains topmost and visible above external application. No duplicate "Visible" entries in logs.
- [ ] **Idle Deck**: Open SwitchDeck manually from Dashboard while presentation is Idle. Verify it stays open and does not self-close.
- [ ] **Crash Test**: Toggle GPU ON. Start/Stop presentation 10 times rapidly (2-3s intervals). App does not crash.
- [ ] **No Deadlock**: GPU ON start/stop cycle completes without the app hanging.
