using System.Text.Json;
using Moq;
using SwitchCast.Models.Diagnostics;
using SwitchCast.Services.Diagnostics;
using Xunit;

namespace SwitchCast.Tests.Services;

public class SessionDiagnosticsServiceTests : IDisposable
{
    private readonly string _tempDirectory;
    private readonly Mock<IErrorReportingService> _mockErrorReporting;

    public SessionDiagnosticsServiceTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "SwitchCast_Test_Sessions_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        _mockErrorReporting = new Mock<IErrorReportingService>();
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, true);
            }
        }
        catch
        {
            // Ignore test cleanup exceptions
        }
    }

    [Fact]
    public void InitializeSession_WritesCurrentJson_WithCleanExitFalse()
    {
        var service = new SessionDiagnosticsService(_mockErrorReporting.Object, customSessionsDirectory: _tempDirectory);
        service.InitializeSession("1.5.1", enableGpuPresentation: true);

        var currentFile = Path.Combine(_tempDirectory, "current.json");
        Assert.True(File.Exists(currentFile));

        var json = File.ReadAllText(currentFile);
        var marker = JsonSerializer.Deserialize<SessionMarker>(json);

        Assert.NotNull(marker);
        Assert.False(marker.CleanExit);
        Assert.False(marker.HasRecordedIncident);
        Assert.Equal("1.5.1", marker.AppVersion);
        Assert.True(marker.EnableGpuPresentation);
        Assert.False(string.IsNullOrWhiteSpace(marker.SessionId));
    }

    [Fact]
    public void MarkCleanExit_UpdatesCurrentJson_WithCleanExitTrue()
    {
        var service = new SessionDiagnosticsService(_mockErrorReporting.Object, customSessionsDirectory: _tempDirectory);
        service.InitializeSession("1.5.1", enableGpuPresentation: false);

        service.MarkCleanExit();

        var currentFile = Path.Combine(_tempDirectory, "current.json");
        var json = File.ReadAllText(currentFile);
        var marker = JsonSerializer.Deserialize<SessionMarker>(json);

        Assert.NotNull(marker);
        Assert.True(marker.CleanExit);
    }

    [Fact]
    public void MarkIncidentRecorded_UpdatesCurrentJson_WithHasRecordedIncidentTrue()
    {
        var service = new SessionDiagnosticsService(_mockErrorReporting.Object, customSessionsDirectory: _tempDirectory);
        service.InitializeSession("1.5.1", enableGpuPresentation: true);

        service.MarkIncidentRecorded();

        var currentFile = Path.Combine(_tempDirectory, "current.json");
        var json = File.ReadAllText(currentFile);
        var marker = JsonSerializer.Deserialize<SessionMarker>(json);

        Assert.NotNull(marker);
        Assert.True(marker.HasRecordedIncident);
    }

    [Fact]
    public void Breadcrumbs_RingBuffer_CapsAtMaxCapacity()
    {
        var service = new SessionDiagnosticsService(
            _mockErrorReporting.Object,
            customSessionsDirectory: _tempDirectory,
            maxBreadcrumbs: 5);

        service.InitializeSession("1.5.1", enableGpuPresentation: true);

        for (int i = 0; i < 10; i++)
        {
            service.RecordBreadcrumb("TestCategory", $"Step {i}");
        }

        var breadcrumbs = service.GetBreadcrumbs();
        Assert.Equal(5, breadcrumbs.Count);
        // Oldest (0-4) should be truncated; 5-9 should remain
        Assert.Contains("Step 5", breadcrumbs[0].Message);
        Assert.Contains("Step 9", breadcrumbs[4].Message);
    }

    [Fact]
    public void Breadcrumbs_RedactsSensitiveUserPaths()
    {
        var service = new SessionDiagnosticsService(_mockErrorReporting.Object, customSessionsDirectory: _tempDirectory);
        service.InitializeSession("1.5.1", enableGpuPresentation: true);

        service.RecordBreadcrumb("Test", @"Loaded file C:\Users\SecretUser\Documents\PrivateReport.pdf");

        var breadcrumbs = service.GetBreadcrumbs();
        Assert.True(breadcrumbs.Count >= 2);
        var lastEntry = breadcrumbs.Last();
        Assert.DoesNotContain("SecretUser", lastEntry.Message);
        Assert.Contains(@"C:\Users\[USER]", lastEntry.Message);
    }

    [Fact]
    public void CheckAndRecoverPreviousUncleanSession_CreatesIncident_WhenCleanExitFalse()
    {
        // 1. Simulate an unclean session by writing a marker with CleanExit = false
        var previousMarker = new SessionMarker
        {
            SessionId = "SES-20261026-ABCD1234",
            StartTime = DateTimeOffset.UtcNow.AddMinutes(-5),
            AppVersion = "1.5.1",
            EnableGpuPresentation = true,
            CleanExit = false,
            HasRecordedIncident = false,
            LastState = "Presenting",
            Breadcrumbs = new List<BreadcrumbEntry>
            {
                new() { Timestamp = DateTimeOffset.UtcNow.AddMinutes(-4), Message = "[Presentation] Presentation started" },
                new() { Timestamp = DateTimeOffset.UtcNow.AddMinutes(-3), Message = "[Source] Source switched" }
            }
        };

        var currentPath = Path.Combine(_tempDirectory, "current.json");
        File.WriteAllText(currentPath, JsonSerializer.Serialize(previousMarker));

        DiagnosticIncident? recordedIncident = null;
        _mockErrorReporting
            .Setup(r => r.RecordRecoveredIncident(It.IsAny<DiagnosticIncident>()))
            .Callback<DiagnosticIncident>(inc => recordedIncident = inc);

        var service = new SessionDiagnosticsService(_mockErrorReporting.Object, customSessionsDirectory: _tempDirectory);
        service.CheckAndRecoverPreviousUncleanSession();

        // Verify incident was recorded
        Assert.NotNull(recordedIncident);
        Assert.Equal(DiagnosticSeverity.Critical, recordedIncident.Severity);
        Assert.Equal("App", recordedIncident.Category);
        Assert.Equal("Previous session ended unexpectedly", recordedIncident.Operation);
        Assert.Contains("reconstructed after restart", recordedIncident.Recoverability, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Presentation started", recordedIncident.StackTrace);

        // Verify current.json was archived
        Assert.False(File.Exists(currentPath));
        var archived = Directory.GetFiles(_tempDirectory, "session-*.json");
        Assert.Single(archived);
    }

    [Fact]
    public void CheckAndRecoverPreviousUncleanSession_Skips_WhenCleanExitTrue()
    {
        var cleanMarker = new SessionMarker
        {
            SessionId = "SES-20261026-CLEAN001",
            StartTime = DateTimeOffset.UtcNow.AddMinutes(-10),
            AppVersion = "1.5.1",
            CleanExit = true,
            HasRecordedIncident = false
        };

        var currentPath = Path.Combine(_tempDirectory, "current.json");
        File.WriteAllText(currentPath, JsonSerializer.Serialize(cleanMarker));

        var service = new SessionDiagnosticsService(_mockErrorReporting.Object, customSessionsDirectory: _tempDirectory);
        service.CheckAndRecoverPreviousUncleanSession();

        _mockErrorReporting.Verify(r => r.RecordRecoveredIncident(It.IsAny<DiagnosticIncident>()), Times.Never);
    }

    [Fact]
    public void CheckAndRecoverPreviousUncleanSession_Skips_WhenIncidentAlreadyRecorded()
    {
        var alreadyRecordedMarker = new SessionMarker
        {
            SessionId = "SES-20261026-CRASH001",
            StartTime = DateTimeOffset.UtcNow.AddMinutes(-10),
            AppVersion = "1.5.1",
            CleanExit = false,
            HasRecordedIncident = true // Handled by managed handler
        };

        var currentPath = Path.Combine(_tempDirectory, "current.json");
        File.WriteAllText(currentPath, JsonSerializer.Serialize(alreadyRecordedMarker));

        var service = new SessionDiagnosticsService(_mockErrorReporting.Object, customSessionsDirectory: _tempDirectory);
        service.CheckAndRecoverPreviousUncleanSession();

        _mockErrorReporting.Verify(r => r.RecordRecoveredIncident(It.IsAny<DiagnosticIncident>()), Times.Never);
    }

    [Fact]
    public void CheckAndRecoverPreviousUncleanSession_HandlesMissingOrCorruptFileGracefully()
    {
        // 1. Missing file: should not throw
        var service1 = new SessionDiagnosticsService(_mockErrorReporting.Object, customSessionsDirectory: _tempDirectory);
        service1.CheckAndRecoverPreviousUncleanSession();
        _mockErrorReporting.Verify(r => r.RecordRecoveredIncident(It.IsAny<DiagnosticIncident>()), Times.Never);

        // 2. Corrupted file: should not throw, should delete corrupt file
        var currentPath = Path.Combine(_tempDirectory, "current.json");
        File.WriteAllText(currentPath, "{ invalid json content !!!");

        var service2 = new SessionDiagnosticsService(_mockErrorReporting.Object, customSessionsDirectory: _tempDirectory);
        service2.CheckAndRecoverPreviousUncleanSession();
        _mockErrorReporting.Verify(r => r.RecordRecoveredIncident(It.IsAny<DiagnosticIncident>()), Times.Never);
        Assert.False(File.Exists(currentPath));
    }

    [Fact]
    public void SessionRetention_KeepsMaxFiles()
    {
        // Create 15 archived session files
        for (int i = 0; i < 15; i++)
        {
            var fileName = $"session-20261026-{i:D4}.json";
            var filePath = Path.Combine(_tempDirectory, fileName);
            File.WriteAllText(filePath, "{}");
            File.SetLastWriteTimeUtc(filePath, DateTime.UtcNow.AddMinutes(-20 + i));
        }

        Assert.Equal(15, Directory.GetFiles(_tempDirectory, "session-*.json").Length);

        // Initializing with maxRetention = 10 should prune oldest 5
        var service = new SessionDiagnosticsService(
            _mockErrorReporting.Object,
            customSessionsDirectory: _tempDirectory,
            maxRetainedSessions: 10);

        service.InitializeSession("1.5.1", enableGpuPresentation: false);

        // Now trigger an unclean recovery or retention prune
        // Notice EnforceRetention runs after archive or we can verify max retained
        var cleanMarker = new SessionMarker
        {
            SessionId = "SES-20261026-RETENTION",
            StartTime = DateTimeOffset.UtcNow.AddMinutes(-1),
            CleanExit = true
        };
        var currentPath = Path.Combine(_tempDirectory, "current.json");
        File.WriteAllText(currentPath, JsonSerializer.Serialize(cleanMarker));

        service.CheckAndRecoverPreviousUncleanSession();

        var remaining = Directory.GetFiles(_tempDirectory, "session-*.json");
        Assert.True(remaining.Length <= 11);
    }

    [Fact]
    public void SessionDiagnosticsService_Constructor_PerformsNoFileIO()
    {
        string isolatedDir = Path.Combine(_tempDirectory, "NonExistentSubDir_" + Guid.NewGuid().ToString("N"));

        // Instantiate service pointing to non-existent directory
        var service = new SessionDiagnosticsService(_mockErrorReporting.Object, customSessionsDirectory: isolatedDir);

        // Assert no directory or session file was created during construction
        Assert.False(Directory.Exists(isolatedDir));
    }
}
