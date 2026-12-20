# Security Policy — SwitchCast

## 1. Supported Versions

Security fixes and maintenance patches are provided for the following versions of SwitchCast:

| Version | Supported | Notes |
| :--- | :--- | :--- |
| **v1.6.x** | **Yes** | Current stable production release line |
| **v1.5.x** | No | Previous release; users should upgrade to v1.6.x |
| **v1.4.x** | No | Legacy release; users should upgrade to v1.6.x |
| **< v1.4.0** | No | End of Life; unsupported |

---

## 2. Architecture & Privacy Boundaries

SwitchCast is designed as a **privacy-first, local-only presentation switcher** for Windows 10 and Windows 11. Understanding its privacy boundaries helps evaluate potential security concerns:

- **100% Local Processing**: SwitchCast runs exclusively on the presenter's local machine. It initiates no analytics, background telemetry, or cloud frame transmission.
- **Local-Only Frame & Media Pipeline**: Captured application frames, PowerPoint slide thumbnails, source rack thumbnails, annotations, and display textures remain in local system/GPU memory (Direct3D 11 swapchains). Source window thumbnails use non-intrusive GDI `PrintWindow`/`BitBlt` captures without opening persistent WGC sessions on inactive queued windows.
- **Windows Graphics Capture (WGC) Boundaries**: Live capture relies on standard Windows Graphics Capture interop. SwitchCast respects OS-enforced window protection flags (`WDA_MONITOR` and `WDA_EXCLUDEFROMCAPTURE`) and cannot bypass DRM or protected content restrictions.
- **Presenter-Only Controls & Overlays**:
  - The **Presentation Output** window is architecturally separate from the Control Dashboard, Source Rack, Slide Control workspace, Presenter Dock, and floating tool windows.
  - The **Desktop Annotation Overlay** (`Surface A`) uses `WDA_EXCLUDEFROMCAPTURE` so private presenter annotations drawn on the desktop are not accidentally mirrored by raw display capture; strokes associated with the live source are rendered directly into Presentation Output.
  - The **Region Zoom Toolbar** (`RegionZoomToolbarWindow`) and **Desktop Region Zoom Overlay** (`DesktopRegionZoomOverlayWindow`) intentionally apply `WDA_EXCLUDEFROMCAPTURE` (`0x11`) to protect presenter-only zoom outlines, dimming, and controls during display capture.
  - `RegionZoomSelectorWindow` logs a warning if `SetWindowDisplayAffinity` fails so capture-exclusion issues are not silently ignored.
- **Display Capture Limitations**:
  - Not all floating presenter windows currently enforce identical display affinity: while the Region Zoom toolbar and overlay and the Desktop Annotation Overlay use `WDA_EXCLUDEFROMCAPTURE`, the Drawing Tools toolbar (`AnnotationToolbarWindow`) and floating Music Player (`MusicPlayerWindow`) do not currently enforce `WDA_EXCLUDEFROMCAPTURE`.
  - When sharing a full physical monitor (`MonitorSource`) rather than the dedicated `"SwitchCast Presentation Output"` window or a specific application window, any non-excluded window placed on that monitor can be visible to the audience.
- **Application Permissions**: SwitchCast runs under standard, unprivileged user credentials. It does not require or request Windows administrator (UAC) elevation during normal operation.

For an extensive threat model and mitigation mapping, refer to [docs/SECURITY_MODEL.md](docs/SECURITY_MODEL.md).

---

## 3. Reporting a Vulnerability

If you discover a potential security vulnerability in SwitchCast, we encourage you to report it responsibly.

### How to Report
Please report security vulnerabilities using one of the following private channels:
1. **GitHub Private Vulnerability Reporting (Preferred)**: Navigate to the [Security Advisories](https://github.com/jczamora-git/SwitchCast/security/advisories) tab of the repository and click **"Report a vulnerability"**. This allows secure, private communication directly with the maintainers without exposing vulnerability details publicly.
2. **Direct Maintainer Contact**: If GitHub Private Vulnerability Reporting is unavailable, contact the project maintainer ([@jczamora-git](https://github.com/jczamora-git)) privately.

### What to Include in Your Report
To help us understand and resolve the issue quickly, please provide:
- A descriptive title and summary of the vulnerability.
- Detailed step-by-step instructions to reproduce the issue.
- The affected component, file, or API surface (e.g., Direct3D swapchain, window enumeration, Region Zoom overlay, installer).
- A minimal Proof of Concept (PoC), sample code, or crash log if applicable.
- The version of SwitchCast and Windows build where the issue was observed.
- Your assessment of the potential impact and severity.

### Public Disclosure Policy
- Please allow the maintainers a reasonable opportunity to investigate, reproduce, and release a fix before disclosing any details publicly or to third parties.
- Do not open public GitHub issues for undisclosed security vulnerabilities.

---

## 4. Policy Clarifications & Boundaries

To set clear and realistic expectations:
- **No Bug Bounty**: SwitchCast is an open-source project maintained on an independent basis. There is **no commercial bug bounty program**, and monetary compensation is not offered for vulnerability submissions.
- **No Response Guarantees or SLAs**: While maintainers endeavor to review reports in good faith, the project does not offer legally binding response times, Service Level Agreements (SLAs), or guaranteed remediation deadlines.
- **Out of Scope Scenarios**:
  - Vulnerabilities requiring physical access to an unlocked, compromised presenter workstation.
  - Vulnerabilities or security limitations inherent to third-party conferencing platforms (Zoom, Microsoft Teams, Google Meet, Discord, OBS).
  - General Windows OS compositor, DirectX driver, or GPU hardware flaws outside the application's control.
  - Social engineering or phishing targeting presenters.
  - Denial of Service caused by exhausting physical hardware resources (e.g., out-of-memory from hundreds of simultaneously opened 4K video files).
