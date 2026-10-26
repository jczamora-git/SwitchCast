# SwitchCast Development Handoff

## 1. Current State & Task Summary
- **Task**:
  - (A) Fix misleading/mixed telemetry on `Settings > Performance` page (idle vs active styling, separate preview vs output frame drops, honest idle D3D text, visible fallback diagnostics, zero disk telemetry).
  - (B) Native crash incident reconstruction (session marker `current.json`, 100-entry state transition ring buffer, offline Windows Event Log / minidump lookup, Critical incident generation on next launch, unhandled exception correlation, retention cap).
- **Code Commit**: `ff2cb96` — `feat(diagnostics): add session crash breadcrumbs and separate presentation telemetry counters`
- **Verified-after-commit**: `ff2cb96`
- **Validation**: 100% build & automated test pass across Debug/Release x64 (623 unit/regression tests passing).

## 2. Root Cause & Context
- **Misleading Idle Telemetry**:
  - Presentation Pipeline was previously displayed with an active accent color even when the app was idle, and dropped frame counts were combined between preview and presentation output.
  - At idle startup before presentation, Direct3D Level, Graphics Adapter, and Active Backend reported default or live-looking values before hardware initialization.
- **Native Crash Silence**:
  - When native fail-fast crashes occur (e.g. `0xc000027b` in `Microsoft.ui.xaml.dll` / `combase.dll`), the process terminates abruptly before managed exception handlers or error logging can persist an incident.
  - Diagnostics showed no record on next launch, making root-cause diagnosis difficult without manual Event Viewer inspection.

## 3. Implemented Fixes
1. **Part A — Settings Performance Clarity**:
   - **Pure Pipeline Formatting Function**: Added `FormatPresentationPipelineStatus(bool isPresenting, bool isGpuConfigured, bool isGpuActive)` returning `"Selected: ... (idle)"` in neutral style when idle, and `"Active: ..."` in accent style when presenting (including `"Active: SoftwareBitmap (GPU Fallback)"`). Bound in [SettingsPage.xaml](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/SettingsPage.xaml) and [SettingsViewModel.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/ViewModels/SettingsViewModel.cs).
   - **Separated Drop Counters**: Split into "Preview Dropped / Superseded" (frames skipped during preview conversion) and "Output Dropped / Superseded" (swapchain presentation pacing drops). Output counters reset at presentation start and display "—" when idle.
   - **Honest Idle D3D Diagnostics**: Display `"Not initialized yet"` for Active Backend, Graphics Adapter, Direct3D Level, and Pipeline Recovery when Direct3D device is uninitialized. GPU utilization remains `"Unsupported"`.
   - **Hardware Fallback Diagnostic Row**: Added row bound to `IPresentationOutputRenderer.LastFailureReason`, visible only when non-empty.
   - **Zero Disk Writes**: Kept performance telemetry in-memory; no file I/O added.

2. **Part B — Native Crash Incident Reconstruction**:
   - **Session Marker (`current.json`)**: Written to `%LOCALAPPDATA%\SwitchCast\Sessions\current.json` on startup in [SessionDiagnosticsService.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/Diagnostics/SessionDiagnosticsService.cs) with `cleanExit = false`. `ApplicationLifecycleService` marks `cleanExit = true` only upon orderly shutdown completion.
   - **State Transition Breadcrumbs**: 100-entry ring buffer recording sanitized state transitions (presentation start/stop, source switches, GPU toggle, renderer activation, floating presenter window state changes, shutdown begin). Flushed atomically to `current.json`.
   - **Incident Reconstruction**: On launch, if `cleanExit == false` and `hasRecordedIncident == false`, creates a Critical incident (`SC-YYYYMMDD-XXXXXXXX`, category `App`, title `Previous session ended unexpectedly`, marked `reconstructed after restart`).
   - **Offline Local Lookups**:
     - Windows Event Log: Queries `wevtutil.exe` for Event ID 1000/1026 for `SwitchCast.exe` within the session timeframe to extract exception code, faulting module, and offset without third-party dependencies.
     - Minidump search: Locates newest matching dump file path in `%LOCALAPPDATA%\CrashDumps`.
     - All paths and messages are sanitized via `IDiagnosticRedactionService`.
   - **Managed Exception Correlation**: `App.xaml.cs` unhandled exception handlers record breadcrumbs, flush state, and call `MarkIncidentRecorded()` to prevent duplicate incidents on restart.
   - **Retention**: Keeps last 10 session archive files (`session-*.json`).

## 4. Verification Evidence
- `dotnet build SwitchCast.csproj -c Debug -p:Platform=x64`: Exit code 0 (0 Errors, 0 Warnings).
- `dotnet test SwitchCast.Tests/SwitchCast.Tests.csproj -c Release`: Exit code 0 (623 passed, 0 failed, 0 skipped, 100%).
- `dotnet build SwitchCast.csproj -c Release -p:Platform=x64`: Exit code 0 (0 Errors, 0 Warnings).
- Unit tests added:
  - `SwitchCast.Tests/Services/SessionDiagnosticsServiceTests.cs` (10 tests covering session marker lifecycle, breadcrumb ring buffer, redaction, corrupt files, retention, and reconstruction).
  - `SwitchCast.Tests/ViewModels/SettingsViewModelTests.cs` (pipeline status pure formatting, separate drop counters, fallback reason visibility).
  - `SwitchCast.Tests/Services/PerformanceMetricsServiceTests.cs` (drop counter separation and output counter reset).

## 5. Scope Boundaries Maintained
- `<Version>` in `SwitchCast.csproj` remains `1.5.1` (untouched).
- Preview renderer behavior, GPU toggle default (ON), annotation overlay, background music, SwitchDeck, and general window positioning rules were preserved without alteration.
