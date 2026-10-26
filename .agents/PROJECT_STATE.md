# SWITCHCAST — PROJECT STATE DIGEST

- **Verified-after-commit**: `e7d613c`
- **Branch**: `feature/modular-presenter-workspace`
- **Date**: 2026-10-26

## 1. Freshness Rule
This digest is fresh if `git diff --stat e7d613c..HEAD -- . ':!.agents' ':!docs' ':!AGENTS.md'` returns empty.
If code changes exist beyond `e7d613c`, inspect only the commit titles via `git log e7d613c..HEAD --oneline`.

## 2. Version & Test Status
- **Version**: `SwitchCast.csproj` states `1.5.1` (owner-controlled); internal working version `1.5.9-unreleased`.
- **Test Status**: **628 passed, 0 failed, 0 skipped (100%)** verified (`dotnet test SwitchCast.Tests/SwitchCast.Tests.csproj -c Release`).

## 3. Hard Guardrails
- **GPU Pipeline**: Do NOT touch the experimental GPU renderer, D3D11 device provider, or swapchain composition logic unless explicitly assigned.
- **Annotation Overlay**: Do NOT touch the desktop annotation overlay surface unless explicitly assigned.
- **Background Music**: `IBackgroundMusicService` playback, queue, shuffle, volume, and repeat must NOT be interrupted or recreated.
- **Clean Architecture**: Never place native Win32/Direct3D capture logic in XAML Views or ViewModels.
- **Git Safety**: Local commits only on current branch; no push, no merge, no PR, no destructive Git commands.
- **Working Tree**: Preserve unrelated working-tree changes; touch only requested files.
- **Verification Accuracy**: Never claim GUI behavior (clicks, animations, dialogs) works without manual interactive desktop verification.

## 4. Sequential Validation Order
Run commands sequentially; wait for actual exit results before proceeding:
1. `dotnet build SwitchCast.csproj -c Debug -p:Platform=x64`
2. `dotnet test SwitchCast.Tests/SwitchCast.Tests.csproj -c Release`
3. `dotnet build SwitchCast.csproj -c Release -p:Platform=x64`

## 5. Key Verified Constants
- **MainWindow Minimum**: 1000 x 620 DIPs (`MinMainWindowWidthDip = 1000.0`, `MinMainWindowHeightDip = 620.0` in [WindowPositioningHelper.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Services/WindowPositioningHelper.cs) and [MainWindow.xaml.cs](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/MainWindow.xaml.cs)).
- **MainWindow Default**: 1380 x 760 DIPs (`DefaultMainWindowWidthDip = 1380.0`, `DefaultMainWindowHeightDip = 760.0`).
- **Compact Nav Threshold**: 1200 DIPs (`CompactNavThresholdWidthDip = 1200.0`).
- **SwitchDeck Width**: 1080 DIPs (`StandardDockWidthDip = 1080.0` in [PresenterDockWindow.xaml.cs:L26](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/PresenterDockWindow.xaml.cs#L26)).
- **Music Player Fixed Size**: 360 x 420 DIPs (`FixedMusicWindowWidthDip = 360.0`, `FixedMusicWindowHeightDip = 420.0` in [MusicPlayerWindow.xaml.cs:L25-L26](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/Views/MusicPlayerWindow.xaml.cs#L25-L26)).

## 6. Code Map (Verified Paths)
- `SwitchCast.csproj` — Single unpackaged WinUI 3 desktop application (`win-x64`, .NET 8.0).
- `Models/` — Data contracts, hotkeys, settings, diagnostics (`Models/Diagnostics/SessionDiagnosticsModels.cs`).
- `Services/` — Platform, capture, diagnostics (`Services/PresentationWindowService.cs`, `Services/Presenter/PresenterWindowCoordinator.cs`, `Services/Capture/Direct3D11GpuPresentationRenderer.cs`).
- `ViewModels/` — MVVM ViewModels (`MainViewModel.cs`, `PresenterDockViewModel.cs`, `SettingsViewModel.cs`).
- `Views/` — WinUI 3 XAML windows and pages (`MainWindow.xaml`, `PresenterDockWindow.xaml`, `SettingsPage.xaml`, `PresenterDockTriggerWindow.cs`).
- `SwitchCast.Tests/` — 628 automated unit and regression tests (`SwitchCast.Tests.csproj`).

## 7. Feature Status
- [x] Window & Monitor Capture (`Windows.Graphics.Capture`, Direct3D 11 swapchain).
- [x] Dedicated Presentation Output Window (borderless, multi-display targeting, fullscreen support).
- [x] GPU-Resident Presentation Pipeline (synchronized mode switching, fallback diagnostics, lock-step session framing, thread-safe teardown).
- [x] SwitchDeck Presenter Dock (collapsible Presentation/Tools/Navigation groups, dedicated Stop Presentation button, 1080 DIP width, auto-open on presentation start in both GPU ON & OFF modes).
- [x] Desktop Annotation Overlay (dual-mode Pointer/Draw, capture-excluded `WDA_EXCLUDEFROMCAPTURE`).
- [x] Music Player Floating Window (fixed 360x420 DIP viewport, playlist view, background persistence).
- [x] Music Library & Playlists Page (in-dashboard playlist management, audio playback controls).
- [x] Settings & Diagnostics (incident logs, hardware capabilities, live performance monitor, session crash reconstruction).
- [ ] Phase 7: Advanced Presenter Features (planned).
- [ ] Phase 8: Store Packaging & Distribution (planned).

## 8. Known Issues & Operational Notes
1. **Conferencing Audio Transmission**: Presenters in Google Meet/Teams must check "Also share system audio" when selecting the SwitchCast output window.
2. **Minimized Window OS Policy**: Windows Graphics Capture does not produce new frames for minimized windows until restored.

## 9. Next Recommended Task
Perform manual interactive desktop verification:
1. GPU OFF Auto-Open: Launch (GPU OFF) -> Start Presentation -> verify SwitchDeck auto-opens.
2. GPU ON Auto-Open: Launch with GPU ON -> Start Presentation -> verify SwitchDeck auto-opens.
3. Mid-Runtime Toggle: Launch (OFF) -> Toggle ON in Settings -> Start Presentation -> verify SwitchDeck auto-opens & GPU renders cleanly.
4. Regression Check: SwitchDeck Stop button stops presentation cleanly, no crashes.

## 10. Harness Pointers
- **Last Task Handoff**: [.agents/HANDOFF.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/HANDOFF.md)
- **Recent Changelog**: [.agents/CHANGELOG.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/CHANGELOG.md)
- **Historical Archives**: [docs/archive/PROJECT_STATE_HISTORY_2026-10.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/archive/PROJECT_STATE_HISTORY_2026-10.md) & [docs/archive/CHANGELOG_ARCHIVE_2026-10.md](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/docs/archive/CHANGELOG_ARCHIVE_2026-10.md)
- **Domain Skills**: [.agents/skills/](file:///c:/Users/JC%20Zamora/source/repos/SwitchCast/SwitchCast/.agents/skills/)
