using SwitchCast.Models.Diagnostics;

namespace SwitchCast.Services.Diagnostics;

/// <summary>
/// Service governing session tracking, state transition breadcrumbs, and reconstruction of incidents after unclean shutdowns.
/// </summary>
public interface ISessionDiagnosticsService
{
    /// <summary>
    /// Gets the unique identifier for the current active session.
    /// </summary>
    string CurrentSessionId { get; }

    /// <summary>
    /// Gets the path to the sessions directory on disk.
    /// </summary>
    string SessionsDirectory { get; }

    /// <summary>
    /// Checks if the previous session file exists with an unclean exit and creates a reconstructed incident report.
    /// Must be called during application startup before InitializeSession.
    /// </summary>
    DiagnosticIncident? CheckAndRecoverPreviousUncleanSession();

    /// <summary>
    /// Initializes a new session marker on disk for the current application run.
    /// </summary>
    void InitializeSession(bool enableGpuPresentation);

    /// <summary>
    /// Initializes a new session marker with optional explicit app version.
    /// </summary>
    void InitializeSession(string? appVersion, bool enableGpuPresentation);

    /// <summary>
    /// Appends a sanitized state transition to the in-memory ring buffer and flushes to current session marker.
    /// </summary>
    void RecordBreadcrumb(string message);

    /// <summary>
    /// Appends a categorized state transition to the in-memory ring buffer.
    /// </summary>
    void RecordBreadcrumb(string category, string message);

    /// <summary>
    /// Gets a snapshot of recorded state transition breadcrumbs in the current session.
    /// </summary>
    IReadOnlyList<BreadcrumbEntry> GetBreadcrumbs();

    /// <summary>
    /// Updates the last known high-level state of the application (e.g. Idle, Presenting, ShuttingDown).
    /// </summary>
    void UpdateState(string state);

    /// <summary>
    /// Marks the current session as having cleanly and orderly exited.
    /// </summary>
    void MarkCleanExit();

    /// <summary>
    /// Marks the current session as having already recorded a managed crash incident.
    /// </summary>
    void MarkIncidentRecorded();
}
