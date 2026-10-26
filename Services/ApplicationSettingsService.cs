using System.Text.Json;
using SwitchCast.Models;

namespace SwitchCast.Services;

/// <summary>
/// File-backed persistent application settings manager storing JSON configuration under LocalAppData.
/// </summary>
public class ApplicationSettingsService : IApplicationSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _settingsFilePath;
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    public ApplicationSettingsService(string? customSettingsPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customSettingsPath))
        {
            _settingsFilePath = customSettingsPath;
        }
        else
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var appDir = Path.Combine(localAppData, "SwitchCast");
            _settingsFilePath = Path.Combine(appDir, "settings.json");
        }
    }

    public UserSettings CurrentSettings { get; private set; } = new();

    public event EventHandler<ApplicationThemeOption>? ThemeChanged;

    public async Task LoadSettingsAsync()
    {
        await _fileLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                CurrentSettings = new UserSettings();
                return;
            }

            var json = await File.ReadAllTextAsync(_settingsFilePath).ConfigureAwait(false);
            var settings = JsonSerializer.Deserialize<UserSettings>(json, JsonOptions);
            CurrentSettings = settings ?? new UserSettings();
        }
        catch
        {
            // Fall back cleanly to safe defaults on read/corruption failures
            CurrentSettings = new UserSettings();
        }
        finally
        {
            _fileLock.Release();
        }
    }

    public async Task SaveSettingsAsync()
    {
        await _fileLock.WaitAsync().ConfigureAwait(false);
        try
        {
            var directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(CurrentSettings, JsonOptions);
            await File.WriteAllTextAsync(_settingsFilePath, json).ConfigureAwait(false);
        }
        catch
        {
            // Silently suppress non-fatal local IO errors
        }
        finally
        {
            _fileLock.Release();
        }
    }

    public async Task SetThemeAsync(ApplicationThemeOption theme)
    {
        if (CurrentSettings.Theme == theme)
        {
            return;
        }

        CurrentSettings.Theme = theme;
        ThemeChanged?.Invoke(this, theme);
        await SaveSettingsAsync().ConfigureAwait(false);
    }

    public async Task SetWindowDimensionsAsync(double width, double height)
    {
        if (!CurrentSettings.RememberWindowDimensions)
        {
            return;
        }

        CurrentSettings.WindowWidth = width;
        CurrentSettings.WindowHeight = height;
        await SaveSettingsAsync().ConfigureAwait(false);
    }

    public async Task SetWindowPositionAsync(int x, int y)
    {
        if (!CurrentSettings.RememberWindowPosition)
        {
            return;
        }

        CurrentSettings.WindowPositionX = x;
        CurrentSettings.WindowPositionY = y;
        await SaveSettingsAsync().ConfigureAwait(false);
    }

    public async Task SetWindowPlacementAsync(double width, double height, int? x, int? y)
    {
        if (CurrentSettings.RememberWindowDimensions)
        {
            CurrentSettings.WindowWidth = width;
            CurrentSettings.WindowHeight = height;
        }

        if (CurrentSettings.RememberWindowPosition)
        {
            CurrentSettings.WindowPositionX = x;
            CurrentSettings.WindowPositionY = y;
        }

        await SaveSettingsAsync().ConfigureAwait(false);
    }

    public async Task SetShowPresentationCursorAsync(bool show)
    {
        CurrentSettings.ShowPresentationCursor = show;
        await SaveSettingsAsync().ConfigureAwait(false);
    }

    public async Task SetMediaVolumeAsync(double volume)
    {
        CurrentSettings.MediaVolume = Math.Clamp(volume, 0.0, 1.0);
        await SaveSettingsAsync().ConfigureAwait(false);
    }

    public async Task SetMediaMutedAsync(bool isMuted)
    {
        CurrentSettings.IsMediaMuted = isMuted;
        await SaveSettingsAsync().ConfigureAwait(false);
    }

    public async Task SetBackgroundMusicVolumeAsync(double volume)
    {
        CurrentSettings.BackgroundMusicVolume = Math.Clamp(volume, 0.0, 1.0);
        await SaveSettingsAsync().ConfigureAwait(false);
    }

    public async Task SetBackgroundMusicMutedAsync(bool isMuted)
    {
        CurrentSettings.IsBackgroundMusicMuted = isMuted;
        await SaveSettingsAsync().ConfigureAwait(false);
    }

    public event EventHandler<bool>? EnableGpuPresentationChanged;

    public async Task SetEnableGpuPresentationAsync(bool enabled)
    {
        bool changed = CurrentSettings.EnableGpuPresentation != enabled;
        CurrentSettings.EnableGpuPresentation = enabled;
        await SaveSettingsAsync().ConfigureAwait(false);

        if (changed)
        {
            EnableGpuPresentationChanged?.Invoke(this, enabled);
        }
    }
}
