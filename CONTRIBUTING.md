# Contributing to SwitchCast

Thank you for your interest in contributing to **SwitchCast**! We welcome community contributions that improve stability, performance, usability, and presenter privacy.

Please review these guidelines before submitting code or proposing changes.

---

## 1. Governance & Contribution Policy

To ensure high reliability, stability during live presentations, and security:

1. **Pull Requests Only**: All external community contributions must be submitted via **Pull Requests (PRs)** from your personal fork. Direct pushes to the `main` branch are restricted.
2. **Maintainer Authority**: Official merge authority and release publishing rights remain exclusively with authorized project maintainers ([@jczamora-git](https://github.com/jczamora-git)). Pull requests are reviewed, approved, and merged at maintainer discretion.
3. **Issue First for Non-Trivial Changes**: For significant enhancements, architectural alterations, or new features, please open an Issue to discuss your proposal before investing time into an implementation.
4. **Smallest Justified Change**: We value targeted, minimal, backward-compatible modifications. Avoid opportunistic refactoring, unsolicited stylistic reformatting, or bundling unrelated fixes into a single PR.

---

## 2. Architecture & Design Principles

SwitchCast is a Windows desktop application built with **.NET 8** and **WinUI 3 (Windows App SDK `1.5.240802000`)** using MVVM and dependency injection (`Microsoft.Extensions.DependencyInjection`).

```text
[ WinUI 3 Views (XAML / Code-Behind) ]
                 │
                 ▼
[ ViewModels (MVVM / CommunityToolkit.Mvvm) ]
                 │
                 ▼
[ Services & Coordinators (IPresentationCoordinator, IPresenterWindowCoordinator) ]
                 │
                 ▼
[ Native Platform Interop (WGC, Direct3D 11, Win32 GDI / Layered Overlays) ]
```

### Project Folder Structure
- `Models/` — Domain contracts, source models (`CaptureSource`, `PowerPointSource`, `ZoomRegion`), annotation models, presenter window kinds, settings, and diagnostics models.
- `Services/` — Application services and abstractions:
  - `Services/Capture/` — Windows Graphics Capture, Direct3D 11 GPU presentation renderer, and Win32 GDI thumbnail/diagnostic capture.
  - `Services/PowerPoint/` — Static slide rendering and live slideshow capture integration.
  - `Services/Annotations/` — Annotation state and capture-excluded desktop annotation overlay.
  - `Services/Presenter/` — `PresenterWindowCoordinator`, floating toolbar services (`AnnotationToolbarService`, `RegionZoomToolbarService`, `MusicPlayerWindowService`), and `DesktopRegionZoomOverlayWindow`.
  - `Services/Diagnostics/` — Session diagnostics and crash breadcrumb tracking.
- `ViewModels/` — MVVM ViewModels (`MainViewModel`, `DashboardViewModel`, `SourcesViewModel`, `PowerPointSlideControlViewModel`, `PresenterDockViewModel`, `SettingsViewModel`, etc.).
- `Views/` — WinUI 3 windows, pages, controls, and dialogs (`MainWindow`, `PresentationWindow`, `PresenterDockWindow`, `SourcesPage`, `SourceRackCard`, `AddSourceDialog`, `PowerPointSlideControlPage`, `AnnotationToolbarWindow`, `RegionZoomToolbarWindow`, `RegionZoomSelectorWindow`, `MusicPlayerWindow`).
- `SwitchCast.Tests/` — Automated unit and contract test project.
- `installer/` — Inno Setup configuration (`SwitchCast.iss`) and packaging scripts (`build-installer.ps1`, `package-zip.ps1`).
- `docs/` — Release notes (`docs/releases/`), maintainer guide, and security model.

### Mandatory Architectural Rules
- **Layer Isolation**:
  - Keep native capture interop, Direct3D logic, and Win32 window management out of XAML Views and ViewModels; encapsulate them in injectable services.
  - Keep business logic and source-switching orchestration inside services/coordinators rather than View code-behind.
- **Presenter Window Coordinator**:
  - Floating presenter windows (Presenter Dock, Drawing Tools toolbar, Region Zoom toolbar, Music Player) are managed through `IPresenterWindowCoordinator` / `PresenterWindowCoordinator` and their dedicated window services. Avoid duplicate window instances or ad-hoc event chains inside `PresenterDockWindow`.
- **Native Win32 & WinUI Integration**:
  - Marshal all UI state mutations onto the WinUI `DispatcherQueue`.
  - Carefully manage Win32 window styles (`WS_EX_TOPMOST`, `WS_EX_TRANSPARENT`, `WS_EX_NOACTIVATE`, `WS_EX_LAYERED`), mouse capture release, and DPI-aware coordinates.
  - Never leave an interactive overlay intercepting desktop input after a selection is applied, locked, or canceled.
- **GPU & Capture Performance**:
  - Do not open extra continuous full-resolution WGC sessions for inactive queued source thumbnails; use lightweight, non-intrusive thumbnails when safe.
  - Dispose all native COM wrappers, swapchains, and capture sessions explicitly via `IDisposable`.
- **Privacy First & Zero Telemetry**:
  - Keep captured frames and textures strictly local in system/GPU memory. Never introduce cloud endpoints, analytics tracking, or remote network transmission.
  - Respect OS display affinity (`SetWindowDisplayAffinity` / `WDA_EXCLUDEFROMCAPTURE`).
- **Standard User Privileges**:
  - SwitchCast must run under standard user rights without requiring administrator elevation.

---

## 3. Development Environment Setup

### Prerequisites
- **Operating System**: Windows 10 (version 1809+ / build 17763+) or Windows 11 (x64)
- **SDK**: .NET 8.0 SDK (version 8.0.x or higher)
- **IDE**: Visual Studio 2022 (v17.8+ with *".NET Desktop Development"* and *"Windows App SDK C# Templates"*) or Visual Studio Code with the C# Dev Kit extension.
- **Installer Tooling (Optional)**: [Inno Setup 6](https://jrsoftware.org/isinfo.php) if working on installer packaging (`winget install JRSoftware.InnoSetup -e`).

### Building Locally

Clone your fork and build the application:
```powershell
git clone https://github.com/<your-username>/SwitchCast.git
cd SwitchCast
dotnet build SwitchCast.csproj -c Debug -p:Platform=x64
dotnet build SwitchCast.csproj -c Release -p:Platform=x64
```

### Running the Application
```powershell
dotnet run --project SwitchCast.csproj -c Debug
```

---

## 4. Quality Gates & Verification

Before submitting any Pull Request, run verification commands **sequentially** and inspect actual exit results:

### 1. Automated Test Suite (Mandatory)
Run the automated unit and contract test suite from the repository root:
```powershell
dotnet test SwitchCast.Tests/SwitchCast.Tests.csproj -c Release
```
> [!IMPORTANT]
> **100% Pass Rate Required**: All tests must pass (0 failures, 0 skipped/weakened tests). When adding functionality or fixing a bug, include corresponding unit tests in `SwitchCast.Tests/`.

### 2. Compiler Health
Both `Debug` and `Release` x64 builds must compile with:
- **0 Errors**
- **0 New Compiler Warnings**

### 3. Regression Testing Requirements
Changes affecting any of the following areas require careful manual Windows regression testing in addition to unit tests:
- **Capture & GPU Output**: Window/display capture, GPU swapchain teardown, Active / Live / Active + Live switching, Pause/Freeze, Blackout, and fullscreen output.
- **Region Zoom**: Interactive drag-to-select, move/resize handles, Apply/Edit/Lock/Unlock/Reset, passive click-through over the source app, foreground-window scoping, and toolbar clickability.
- **Drawing & Annotations**: Desktop overlay input pass-through vs. Draw mode, stroke scaling and coordinate alignment in Presentation Output both with and without Region Zoom, and source switching isolation.
- **PowerPoint Slide Control**: Independent Preview vs. Live slide states, Take Slide, Live Controls, and external slideshow navigation without unintended Preview refreshes.
- **Source Rack**: Responsive column density (`2–6` per row), Add Source dialog layout, non-intrusive thumbnails, and queue lifecycle.

Do not claim interactive GUI behavior passed unless it was directly verified on Windows.

### 4. Coding Standards
- Follow established C# 12 and .NET 8 idioms.
- Use PascalCase for classes/methods/properties and camelCase with `_` prefix for private fields (`_captureService`).
- Prefer type-safe `{x:Bind}` bindings in XAML where practical.
- Avoid introducing unjustified third-party NuGet dependencies.

---

## 5. Submitting a Pull Request

1. **Create a Topic Branch**:
   ```powershell
   git checkout -b feat/your-feature-name
   # or
   git checkout -b fix/issue-description
   ```
2. **Commit Your Work**:
   Use clear, conventional commit messages:
   - `feat(sources): add filter for active windows`
   - `fix(dock): prevent null reference on rapid close`
   - `docs(readme): clarify Region Zoom workflow`
3. **Sync with Main**:
   Ensure your branch is up to date with the upstream `main` branch.
4. **Open the Pull Request**:
   - Fill out the provided **Pull Request Template** completely.
   - Link any related GitHub issues (e.g., `Fixes #42`).
   - Describe what changed, the architectural justification, and the exact build/test/manual verification performed.
5. **Review & Revisions**:
   - A maintainer will review your submission. Please respond to feedback constructively.
   - Maintainers will handle merging upon approval.
