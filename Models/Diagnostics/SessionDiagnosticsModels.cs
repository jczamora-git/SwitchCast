using System.Text.Json.Serialization;

namespace SwitchCast.Models.Diagnostics;

/// <summary>
/// Represents a single state transition breadcrumb entry recorded in the crash ring buffer.
/// </summary>
public sealed record BreadcrumbEntry
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;

    public string Message { get; init; } = string.Empty;

    [JsonIgnore]
    public string FormattedTimestamp => Timestamp.ToLocalTime().ToString("HH:mm:ss.fff");

    public override string ToString() => $"[{FormattedTimestamp}] {Message}";
}

/// <summary>
/// Authoritative persisted state marker for tracking session lifecycle, unclean terminations, and diagnostic breadcrumbs.
/// </summary>
public sealed class SessionMarker
{
    public string SessionId { get; set; } = string.Empty;

    public DateTimeOffset StartTime { get; set; } = DateTimeOffset.UtcNow;

    public string AppVersion { get; set; } = "1.0.0";

    public string ExeBuildTimestamp { get; set; } = string.Empty;

    public string GitCommit { get; set; } = string.Empty;

    public string OsVersion { get; set; } = string.Empty;

    public string Architecture { get; set; } = string.Empty;

    public bool EnableGpuPresentation { get; set; }

    public bool CleanExit { get; set; }

    public bool HasRecordedIncident { get; set; }

    public string LastState { get; set; } = "Initialized";

    public DateTimeOffset LastUpdateTime { get; set; } = DateTimeOffset.UtcNow;

    public List<BreadcrumbEntry> Breadcrumbs { get; set; } = [];
}
