using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SwitchCast.Models.Diagnostics;

namespace SwitchCast.Services.Diagnostics;

/// <summary>
/// Authoritative service managing active session tracking, ring-buffered state breadcrumbs,
/// and offline incident reconstruction from Windows Event Log and minidumps after unclean shutdowns.
/// </summary>
public sealed class SessionDiagnosticsService : ISessionDiagnosticsService
{
    private const int DefaultMaxBreadcrumbs = 100;
    private const int DefaultMaxRetainedSessions = 10;
    private const string CurrentSessionFileName = "current.json";
    private const string EmbeddedGitCommit = "39fe4c5";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly IErrorReportingService _errorReportingService;
    private readonly IDiagnosticRedactionService _redactionService;
    private readonly string _sessionsDirectory;
    private readonly string _crashDumpsDirectory;
    private readonly int _maxBreadcrumbs;
    private readonly int _maxRetainedSessions;

    private readonly object _lock = new();
    private SessionMarker? _currentSession;
    private readonly List<BreadcrumbEntry> _ringBuffer = [];

    private readonly string _appVersion;
    private string? _exeBuildTimestamp;
    private readonly string _osVersion;
    private readonly string _architecture;

    public string CurrentSessionId => _currentSession?.SessionId ?? string.Empty;

    public string SessionsDirectory => _sessionsDirectory;

    public SessionDiagnosticsService(
        IErrorReportingService errorReportingService,
        IDiagnosticRedactionService? redactionService = null,
        string? customSessionsDirectory = null,
        string? customCrashDumpsDirectory = null,
        int maxBreadcrumbs = DefaultMaxBreadcrumbs,
        int maxRetainedSessions = DefaultMaxRetainedSessions)
    {
        _errorReportingService = errorReportingService ?? throw new ArgumentNullException(nameof(errorReportingService));
        _redactionService = redactionService ?? new DiagnosticRedactionService();
        _maxBreadcrumbs = maxBreadcrumbs > 0 ? maxBreadcrumbs : DefaultMaxBreadcrumbs;
        _maxRetainedSessions = maxRetainedSessions > 0 ? maxRetainedSessions : DefaultMaxRetainedSessions;

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _sessionsDirectory = !string.IsNullOrWhiteSpace(customSessionsDirectory)
            ? customSessionsDirectory
            : Path.Combine(localAppData, "SwitchCast", "Sessions");

        _crashDumpsDirectory = !string.IsNullOrWhiteSpace(customCrashDumpsDirectory)
            ? customCrashDumpsDirectory
            : Path.Combine(localAppData, "CrashDumps");

        var entryAssembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        _appVersion = entryAssembly.GetName().Version?.ToString(3) ?? "1.5.5";
        _osVersion = RuntimeInformation.OSDescription;
        _architecture = RuntimeInformation.ProcessArchitecture.ToString();
    }

    private string GetExeBuildTimestamp()
    {
        if (!string.IsNullOrEmpty(_exeBuildTimestamp))
        {
            return _exeBuildTimestamp;
        }

        try
        {
            var entryAssembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
            var location = entryAssembly.Location;
            if (!string.IsNullOrWhiteSpace(location) && File.Exists(location))
            {
                _exeBuildTimestamp = File.GetLastWriteTimeUtc(location).ToString("yyyy-MM-ddTHH:mm:ssZ");
                return _exeBuildTimestamp;
            }
        }
        catch
        {
            // Non-critical metadata
        }

        _exeBuildTimestamp = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
        return _exeBuildTimestamp;
    }

    /// <inheritdoc />
    public DiagnosticIncident? CheckAndRecoverPreviousUncleanSession()
    {
        lock (_lock)
        {
            string currentPath = Path.Combine(_sessionsDirectory, CurrentSessionFileName);
            if (!File.Exists(currentPath))
            {
                return null;
            }

            SessionMarker? prevSession = null;
            try
            {
                string json = File.ReadAllText(currentPath);
                prevSession = JsonSerializer.Deserialize<SessionMarker>(json, JsonOptions);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SessionDiagnosticsService] Failed to parse previous session file: {ex.Message}");
                try
                {
                    string corruptName = $"session-corrupt-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}.json";
                    File.Move(currentPath, Path.Combine(_sessionsDirectory, corruptName), overwrite: true);
                }
                catch { }
                return null;
            }

            if (prevSession is null)
            {
                try { File.Delete(currentPath); } catch { }
                return null;
            }

            DiagnosticIncident? recoveredIncident = null;

            // If cleanExit was false AND no managed incident was already logged for that session
            if (!prevSession.CleanExit && !prevSession.HasRecordedIncident)
            {
                recoveredIncident = ReconstructIncidentFromSession(prevSession);
                if (recoveredIncident is not null)
                {
                    _errorReportingService.RecordRecoveredIncident(recoveredIncident);
                    prevSession.HasRecordedIncident = true;
                }
            }

            // Archive the previous session marker
            try
            {
                string archiveId = !string.IsNullOrWhiteSpace(prevSession.SessionId)
                    ? prevSession.SessionId
                    : DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
                string archivePath = Path.Combine(_sessionsDirectory, $"session-{archiveId}.json");
                string updatedJson = JsonSerializer.Serialize(prevSession, JsonOptions);
                File.WriteAllText(archivePath, updatedJson);
                File.Delete(currentPath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SessionDiagnosticsService] Failed to archive previous session file: {ex.Message}");
            }

            EnforceRetention();
            return recoveredIncident;
        }
    }

    /// <inheritdoc />
    public void InitializeSession(bool enableGpuPresentation)
    {
        InitializeSession(null, enableGpuPresentation);
    }

    /// <inheritdoc />
    public void InitializeSession(string? appVersion, bool enableGpuPresentation)
    {
        lock (_lock)
        {
            _ringBuffer.Clear();

            string sessionId = $"SES-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
            _currentSession = new SessionMarker
            {
                SessionId = sessionId,
                StartTime = DateTimeOffset.UtcNow,
                AppVersion = string.IsNullOrWhiteSpace(appVersion) ? _appVersion : appVersion,
                ExeBuildTimestamp = GetExeBuildTimestamp(),
                GitCommit = EmbeddedGitCommit,
                OsVersion = _osVersion,
                Architecture = _architecture,
                EnableGpuPresentation = enableGpuPresentation,
                CleanExit = false,
                HasRecordedIncident = false,
                LastState = "Initialized",
                LastUpdateTime = DateTimeOffset.UtcNow,
                Breadcrumbs = []
            };

            RecordBreadcrumbInternal($"Session initialized [GPU Presentation: {enableGpuPresentation}]");
        }
    }

    /// <inheritdoc />
    public void RecordBreadcrumb(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        lock (_lock)
        {
            if (_currentSession is null)
            {
                return;
            }

            string sanitized = _redactionService.SanitizeText(message);
            RecordBreadcrumbInternal(sanitized);
        }
    }

    /// <inheritdoc />
    public void RecordBreadcrumb(string category, string message)
    {
        RecordBreadcrumb($"[{category}] {message}");
    }

    /// <inheritdoc />
    public IReadOnlyList<BreadcrumbEntry> GetBreadcrumbs()
    {
        lock (_lock)
        {
            return [.. _ringBuffer];
        }
    }

    /// <inheritdoc />
    public void UpdateState(string state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            return;
        }

        lock (_lock)
        {
            if (_currentSession is null)
            {
                return;
            }

            _currentSession.LastState = state;
            RecordBreadcrumbInternal($"State transition -> {state}");
        }
    }

    /// <inheritdoc />
    public void MarkCleanExit()
    {
        lock (_lock)
        {
            if (_currentSession is null)
            {
                return;
            }

            _currentSession.CleanExit = true;
            _currentSession.LastState = "ShutdownCompleted";
            RecordBreadcrumbInternal("Orderly application shutdown completed [cleanExit=true]");
        }
    }

    /// <inheritdoc />
    public void MarkIncidentRecorded()
    {
        lock (_lock)
        {
            if (_currentSession is null)
            {
                return;
            }

            _currentSession.HasRecordedIncident = true;
            RecordBreadcrumbInternal("Managed incident recorded [hasRecordedIncident=true]");
        }
    }

    private void RecordBreadcrumbInternal(string sanitizedMessage)
    {
        if (_currentSession is null) return;

        var entry = new BreadcrumbEntry
        {
            Timestamp = DateTimeOffset.UtcNow,
            Message = sanitizedMessage
        };

        _ringBuffer.Add(entry);
        if (_ringBuffer.Count > _maxBreadcrumbs)
        {
            _ringBuffer.RemoveAt(0);
        }

        _currentSession.Breadcrumbs = [.. _ringBuffer];
        _currentSession.LastUpdateTime = entry.Timestamp;

        FlushSessionToDisk();
    }

    private void FlushSessionToDisk()
    {
        if (_currentSession is null) return;

        try
        {
            Directory.CreateDirectory(_sessionsDirectory);
            string currentPath = Path.Combine(_sessionsDirectory, CurrentSessionFileName);
            string json = JsonSerializer.Serialize(_currentSession, JsonOptions);
            File.WriteAllText(currentPath, json);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SessionDiagnosticsService] Flush to disk failed: {ex.Message}");
        }
    }

    private DiagnosticIncident ReconstructIncidentFromSession(SessionMarker session)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string incidentId = $"SC-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

        // Query Event Log & Minidumps near session last activity
        var (eventCode, faultingModule, faultOffset, eventDesc) = QueryEventLogForCrash(session.StartTime, session.LastUpdateTime);
        string? minidumpPath = QueryMinidumpForCrash(session.StartTime, session.LastUpdateTime);

        var sbSafe = new StringBuilder();
        sbSafe.AppendLine("Previous session ended unexpectedly (reconstructed after restart).");
        sbSafe.AppendLine($"Session ID: {session.SessionId} • Started: {session.StartTime:yyyy-MM-dd HH:mm:ss} UTC • Last Activity: {session.LastUpdateTime:yyyy-MM-dd HH:mm:ss} UTC");
        sbSafe.AppendLine($"Last Known State: {session.LastState} • GPU Presentation Configured: {session.EnableGpuPresentation}");

        if (eventCode.HasValue || !string.IsNullOrWhiteSpace(faultingModule))
        {
            string codeHex = eventCode.HasValue ? $"0x{eventCode.Value:X8}" : "Unknown";
            sbSafe.AppendLine($"Windows Event Log match: Exception {codeHex} in {faultingModule ?? "Unknown Module"} at offset {faultOffset ?? "Unknown Offset"}.");
        }
        else
        {
            sbSafe.AppendLine("Windows Event Log: No matching Application Error entry found near session termination time.");
        }

        if (!string.IsNullOrWhiteSpace(minidumpPath))
        {
            sbSafe.AppendLine($"Matching Local Minidump: {minidumpPath}");
        }

        var sbDetails = new StringBuilder();
        sbDetails.AppendLine("DIAGNOSTIC BREADCRUMB HISTORY (State Transitions Prior to Termination):");
        if (session.Breadcrumbs.Count > 0)
        {
            foreach (var b in session.Breadcrumbs)
            {
                sbDetails.AppendLine($"  [{b.FormattedTimestamp}] {b.Message}");
            }
        }
        else
        {
            sbDetails.AppendLine("  <No breadcrumbs recorded>");
        }

        if (!string.IsNullOrWhiteSpace(eventDesc))
        {
            sbDetails.AppendLine();
            sbDetails.AppendLine("WINDOWS APPLICATION EVENT DETAILS:");
            sbDetails.AppendLine(_redactionService.SanitizeText(eventDesc.Trim()));
        }

        var timelineEvents = session.Breadcrumbs.Select(b => new DiagnosticEvent
        {
            Timestamp = b.Timestamp,
            Severity = DiagnosticSeverity.Info,
            Component = "SessionLifecycle",
            Message = b.Message
        }).ToList();

        var incident = new DiagnosticIncident
        {
            Id = incidentId,
            Timestamp = session.LastUpdateTime,
            ApplicationVersion = session.AppVersion,
            OsVersion = session.OsVersion,
            Architecture = session.Architecture,
            Category = "App",
            Severity = DiagnosticSeverity.Critical,
            Component = "ApplicationLifecycle",
            Operation = "Previous session ended unexpectedly",
            ExceptionType = eventCode.HasValue ? $"NativeFailFast (0x{eventCode.Value:X8})" : "UncleanShutdown",
            HResult = eventCode,
            SafeMessage = sbSafe.ToString().TrimEnd(),
            StackTrace = sbDetails.ToString().TrimEnd(),
            Recoverability = "Reconstructed after restart",
            RecentTimeline = timelineEvents
        };

        return _redactionService.SanitizeIncident(incident);
    }

    private static (int? ExceptionCode, string? FaultingModule, string? FaultOffset, string? RawMessage) QueryEventLogForCrash(DateTimeOffset startTime, DateTimeOffset endTime)
    {
        try
        {
            var systemFolder = Environment.GetFolderPath(Environment.SpecialFolder.System);
            var wevtutilPath = Path.Combine(systemFolder, "wevtutil.exe");
            if (!File.Exists(wevtutilPath))
            {
                return (null, null, null, null);
            }

            var psi = new ProcessStartInfo
            {
                FileName = wevtutilPath,
                Arguments = "qe Application \"/q:*[System[Provider[@Name='Application Error' or @Name='.NET Runtime'] and (EventID=1000 or EventID=1026)]]\" /c:10 /rd:true /f:text",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process is null)
            {
                return (null, null, null, null);
            }

            if (!process.WaitForExit(1500))
            {
                try { process.Kill(); } catch { }
                return (null, null, null, null);
            }

            string output = process.StandardOutput.ReadToEnd();
            if (string.IsNullOrWhiteSpace(output))
            {
                return (null, null, null, null);
            }

            var eventBlocks = output.Split(["Event["], StringSplitOptions.RemoveEmptyEntries);
            foreach (var block in eventBlocks)
            {
                if (!block.Contains("SwitchCast", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var dateMatch = Regex.Match(block, @"Date:\s*([^\r\n]+)", RegexOptions.IgnoreCase);
                if (dateMatch.Success && DateTimeOffset.TryParse(dateMatch.Groups[1].Value.Trim(), out var eventTime))
                {
                    var eventTimeUtc = eventTime.ToUniversalTime();
                    if (eventTimeUtc < startTime.AddMinutes(-5) || eventTimeUtc > endTime.AddMinutes(5))
                    {
                        continue;
                    }
                }

                int? code = null;
                string? module = null;
                string? offset = null;

                var matchCode = Regex.Match(block, @"Exception code:\s*(0x[0-9a-fA-F]+)", RegexOptions.IgnoreCase);
                if (matchCode.Success)
                {
                    try
                    {
                        code = Convert.ToInt32(matchCode.Groups[1].Value, 16);
                    }
                    catch { }
                }

                var matchModule = Regex.Match(block, @"Faulting module name:\s*([^\r\n,]+)", RegexOptions.IgnoreCase);
                if (matchModule.Success)
                {
                    module = matchModule.Groups[1].Value.Trim();
                }

                var matchOffset = Regex.Match(block, @"Fault offset:\s*([0-9a-fA-Fx]+)", RegexOptions.IgnoreCase);
                if (matchOffset.Success)
                {
                    offset = matchOffset.Groups[1].Value.Trim();
                }

                return (code, module, offset, block.Trim());
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SessionDiagnosticsService] Event log query failed: {ex.Message}");
        }

        return (null, null, null, null);
    }

    private string? QueryMinidumpForCrash(DateTimeOffset startTime, DateTimeOffset endTime)
    {
        try
        {
            if (Directory.Exists(_crashDumpsDirectory))
            {
                var dmpFiles = Directory.GetFiles(_crashDumpsDirectory, "SwitchCast*.dmp")
                    .Select(f => new FileInfo(f))
                    .Where(fi => fi.LastWriteTimeUtc >= startTime.AddMinutes(-5) && fi.LastWriteTimeUtc <= endTime.AddMinutes(10))
                    .OrderByDescending(fi => fi.LastWriteTimeUtc)
                    .ToList();

                if (dmpFiles.Count > 0)
                {
                    return _redactionService.SanitizeText(dmpFiles[0].FullName);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SessionDiagnosticsService] Crash dump search failed: {ex.Message}");
        }

        return null;
    }

    private void EnforceRetention()
    {
        try
        {
            if (!Directory.Exists(_sessionsDirectory)) return;

            var oldSessions = Directory.GetFiles(_sessionsDirectory, "session-*.json")
                .Select(f => new FileInfo(f))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Skip(_maxRetainedSessions)
                .ToList();

            foreach (var fi in oldSessions)
            {
                try { fi.Delete(); } catch { }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SessionDiagnosticsService] Retention cleanup failed: {ex.Message}");
        }
    }
}
