# SwitchCast

> **Seamless Windows Screen Sharing & Interactive Presenter Workspace**  
> Manage application windows, displays, PowerPoint decks, cameras, images, and videos from a responsive Source Rack, control slides independently, draw and zoom live regions, and switch seamlessly in one stable Presentation Output window.

[![Release](https://img.shields.io/badge/Release-v1.6.0-FF7A59?style=flat-square)](https://github.com/jczamora-git/SwitchCast/releases/tag/v1.6.0)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64-blue?style=flat-square)](https://github.com/jczamora-git/SwitchCast)
[![Framework](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square)](https://dotnet.microsoft.com/)
[![UI](https://img.shields.io/badge/UI-WinUI%203%20%2F%20Windows%20App%20SDK-0078D7?style=flat-square)](https://learn.microsoft.com/en-us/windows/apps/winui/winui3/)
[![Privacy](https://img.shields.io/badge/Privacy-100%25%20Offline%20%26%20Local-2ea44f?style=flat-square)](https://github.com/jczamora-git/SwitchCast)

---

## Overview

During virtual presentations and live screen-sharing sessions (Zoom, Microsoft Teams, Google Meet, Discord, OBS), presenters frequently need to transition between PowerPoint slides, code editors, browser tabs, cameras, media files, and live demos. Standard conferencing tools require stopping and restarting screen sharing for each switch—disrupting flow and risking accidental exposure of private desktop content.

**SwitchCast solves this problem.**

Share one dedicated, stable **Presentation Output** window in your meeting software. Inside SwitchCast, organize sources in a visual **Source Rack**, preview and cue PowerPoint slides independently in **Slide Control**, annotate directly on screen, and magnify live areas with **Region Zoom**—all controlled from the **Dashboard**, the floating **Presenter Dock (SwitchDeck)**, or **Global Keyboard Shortcuts**.

---

## Key Features

- **Persistent Presentation Output**: Clean 16:9 audience-facing window titled `"SwitchCast Presentation Output"`, supporting windowed and native borderless fullscreen modes (`AppWindowPresenterKind.FullScreen`).
- **Application Window & Monitor Capture**: Hardware-accelerated desktop capture via `Windows.Graphics.Capture` and Direct3D 11.
- **Responsive Visual Source Rack**:
  - Multi-row tile grid inspired by broadcast input racks with adjustable column density (`2–6` columns per row, persisted in user settings).
  - Single-click selection without changing the live audience feed, explicit **Activate** action, context menu actions (Activate, Rename label, Details, Refresh, Remove), and live indicators.
  - Non-intrusive window thumbnails captured via GDI `PrintWindow`/`BitBlt` without starting extra WGC sessions on inactive queued windows.
- **Add Source Dialog**: Categorized import and discovery dialog supporting **Application Windows**, **Displays**, **PowerPoint**, **Camera**, **Video**, and **Image** sources with filtering and duplicate prevention.
- **PowerPoint Slide Control**:
  - Dedicated workspace for managing imported PowerPoint decks (static rendered slides and live PowerPoint slideshow capture).
  - Independent **Selected Slide (Preview)** and **Live Output** states with a horizontal thumbnail filmstrip.
  - Orange outline for the selected preview slide, green **LIVE** indicator for the on-air slide, and a primary **Take Slide** button to transfer the previewed slide to the audience.
- **Active / Live / Active + Live Source Switching**:
  - **Live Only (`L`)** *(Default)*: Switches the shared output stream without changing your active desktop focus.
  - **Active + Live (`A+L`)**: Switches the shared output stream and brings the selected application window to the foreground.
  - **Active Only (`A`)**: Brings the application to your desktop foreground without altering the live audience feed.
- **Presenter Dock (SwitchDeck)**: Always-on-top, non-focus-stealing floating toolbar with collapsible groups, source switching controls, media transport/scrubbing, fullscreen toggle, and access to floating **Drawing Tools**, **Region Zoom**, and **Music Player** windows.
- **Region Zoom**:
  - Right-side floating vertical toolbar with **Select Region**, **Edit Region**, **Lock / Unlock**, **Zoom In (+) / Zoom Out (-)**, **Apply Zoom**, **Reset Zoom**, and **Close**.
  - Interactive transparent desktop overlay with drag-to-select, move, and 8 resize handles, plus a passive click-through applied overlay scoped to the active window so the presenter can keep interacting normally with the original application.
  - Drawing annotations remain synchronized with the zoomed source content inside Presentation Output.
- **Drawing & Annotation Tools**: Capture-excluded presenter-side desktop overlay (`Surface A`) supporting Pointer (pass-through) and Draw modes with Pencil, Ballpen, Highlighter, Eraser, Undo/Redo, and Clear Drawing.
- **Background Music & Playlists**: In-app music library and playlist management paired with a compact floating Music Player (`360 × 420` DIPs) with persistent background playback.
- **Media Playback**: Import PNG, JPG, BMP, GIF images and MP4, MKV, MOV, WMV, AVI video files with local audio playback, seek/scrub synchronization, volume control, and mute toggles.
- **Pause / Freeze & Blackout**: Instant live frame freeze and opaque privacy curtain controls.
- **Global Keyboard Shortcuts**: System-wide hotkeys that work even when SwitchCast is minimized or in the background.
- **100% Offline & Local**: Runs completely on your local device under standard user privileges with zero telemetry or cloud dependencies.

---

## Technology Stack

- **Language & Runtime**: C# / .NET 8.0 (`net8.0-windows10.0.19041.0`)
- **UI Framework**: WinUI 3 (Windows App SDK `1.5.240802000`)
- **Capture Engine**: `Windows.Graphics.Capture` (WinRT Interop) & Direct3D 11 swapchain pipelines
- **Media Pipeline**: `Windows.Media.Playback.MediaPlayer` & `MediaPlayerElement`
- **Thumbnail & Diagnostic Capture**: Win32 GDI `PrintWindow` (`PW_RENDERFULLCONTENT`) and `BitBlt`
- **Architecture**: Clean Architecture MVVM (`CommunityToolkit.Mvvm`, `Microsoft.Extensions.DependencyInjection`)
- **Target OS**: Windows 10 (version 1809 / build 17763 or later) & Windows 11 (x64)

---

## Getting Started

### System Requirements
- **Operating System**: Windows 10 64-bit (version 1809 or higher) or Windows 11 64-bit
- **Architecture**: x64
- **Graphics**: Direct3D 11 compatible graphics hardware or WARP software rasterizer

### Installation

**Option A: Windows Setup Wizard (Recommended)**
1. Download `SwitchCast-Setup-v1.6.0-x64.exe` from the [v1.6.0 Release](https://github.com/jczamora-git/SwitchCast/releases/tag/v1.6.0).
2. Run the installer to set up SwitchCast with Start Menu integration and automatic upgrade support.

**Option B: Portable Standalone Package**
1. Download `SwitchCast-v1.6.0-win-x64.zip` from the [v1.6.0 Release](https://github.com/jczamora-git/SwitchCast/releases/tag/v1.6.0).
2. Extract the archive to any folder on your computer.
3. Launch `SwitchCast.exe`.

*SwitchCast is packaged as a standalone, self-contained unpackaged desktop application. No separate .NET runtime or Visual Studio installation is required.*

---

## Basic Usage

1. **Add Sources to the Source Rack**:
   - Navigate to **Sources** and click **Add Source**.
   - Choose a category (**Application Windows**, **Displays**, **PowerPoint**, **Camera**, **Video**, or **Image**), select your item (or browse to import a file), and add it to the rack.
   - Use the **− / +** density controls in the Source Rack header to adjust how many source tiles appear per row.
   - Single-click a card to select it and inspect details; use **Activate** or the context menu to put it on air.
2. **Manage PowerPoint Slides (Optional)**:
   - Open **Slide Control** from the sidebar to select an imported PowerPoint deck.
   - Click thumbnails in the bottom filmstrip to preview slides privately (**orange outline**). The audience continues seeing the current **LIVE** slide (**green indicator**).
   - Click **Take Slide** to transition the audience to your selected slide, or use **Previous Slide / Next Slide** under **LIVE CONTROLS** to step the live output directly.
3. **Open Presentation Output & Share in Meeting**:
   - Click **Open Output Window** from the Dashboard or Presenter Dock.
   - In Zoom, Microsoft Teams, or Google Meet, choose **Share Window** and select **"SwitchCast Presentation Output"**.
4. **Present & Switch Sources**:
   - Click **Start Presenting** and switch sources using the **Dashboard**, **Presenter Dock**, **Source Rack**, or **Global Hotkeys**.
   - Toggle fullscreen with the Dock fullscreen button or `Escape` inside the output window.

---

## Region Zoom Usage Guide

Region Zoom magnifies a rectangular area of the currently live source in **Presentation Output** without moving, resizing, or zooming the original desktop application:

1. Start presenting a source (such as a browser window, app, display, PowerPoint deck, camera, or video).
2. Click the **Region Zoom** icon in the **Presenter Dock** to open the right-side floating Region Zoom toolbar.
3. Click **Select Region** and drag a rectangle over the source area you want to magnify. Use the rectangle interior to move it and the 8 handles to resize it.
4. Click **Apply Zoom** (or press `Enter`) to commit the region to the audience output (`Esc` cancels pending changes).
5. The **Presentation Output** displays the magnified live region while you continue clicking, scrolling, and typing normally in the original application. A passive, click-through outline remains visible over the source window.
6. Use **Edit Region** to adjust the selection, **Lock / Unlock** to protect the region from accidental edits, **Zoom In (+) / Zoom Out (−)** to adjust magnification, or **Reset Zoom** to restore the full source view.
7. Any **Drawing** annotations associated with the live source scale and clip together with the zoomed region in Presentation Output.

---

## Default Keyboard Shortcuts

| Action | Default Shortcut | Description |
| :--- | :--- | :--- |
| **Next Presentation Source** | `Ctrl + Shift + →` | Switches to the next source in the presentation queue |
| **Previous Presentation Source** | `Ctrl + Shift + ←` | Switches to the previous source in the presentation queue |
| **Direct Source 1–5** | `Ctrl + Shift + 1..5` | Instantly switches to the corresponding queued source |
| **Toggle Pause / Resume** | `Ctrl + Shift + P` | Freezes or resumes the live presentation feed |
| **Toggle Blackout** | `Ctrl + Shift + B` | Blanks the output canvas for instant presenter privacy |
| **Stop Presenting** | `Ctrl + Shift + S` | Safely stops live presentation and returns output to standby |
| **Toggle Presenter Dock** | `Ctrl + Shift + D` | Shows or hides the floating companion toolbar |
| **Focus Dashboard** | `Ctrl + Shift + M` | Restores and brings the main SwitchCast window forward |

*Shortcuts can be viewed and configured in the **Settings > Shortcuts** panel.*

---

## Known Platform Behaviors & Limitations

- **Minimized Application Windows**: Windows Graphics Capture suspends frame generation for minimized windows. SwitchCast retains the last frame until the window is restored.
- **OS Protected Windows**: Windows with `WDA_MONITOR` or `WDA_EXCLUDEFROMCAPTURE` display affinity cannot be captured by third-party software. The Region Zoom toolbar and overlay intentionally use `WDA_EXCLUDEFROMCAPTURE` to prevent leaking presenter controls during monitor capture, so they do not appear in standard Windows screenshots.
- **Conferencing Audio Sharing**: Local video and music audio play through your default Windows audio output device. Select "Share system audio" in your conferencing app to share it with attendees.

---

## Contributing

We welcome community contributions! Please read our [Contributing Guidelines](CONTRIBUTING.md) for architecture details, build and test commands, regression testing expectations, and the Pull Request workflow.

All external contributions must be submitted via Pull Requests. Official merge and release authority remains with authorized project maintainers. Maintainers can refer to the [Maintainer Setup Guide](docs/MAINTAINER_GUIDE.md).

---

## Security & Privacy

SwitchCast operates 100% offline and locally. Captured frames, slide thumbnails, and window titles remain in local memory and are never transmitted over networks.

To report a vulnerability or review our privacy boundaries, please consult our [Security Policy](SECURITY.md) and [Security Architecture Model](docs/SECURITY_MODEL.md).

---

## Creator & Attribution

Created by **John Christopher King Zamora**  
- **GitHub**: [@jczamora-git](https://github.com/jczamora-git)  
- **Repository**: [https://github.com/jczamora-git/SwitchCast](https://github.com/jczamora-git/SwitchCast)

---

## Releases

Official builds, installation wizards, checksums, and standalone release packages are published on the [GitHub Releases](https://github.com/jczamora-git/SwitchCast/releases) page.
