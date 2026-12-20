using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace SwitchCast.Services;

/// <summary>
/// Default implementation of the WinUI 3 Navigation Service.
/// </summary>
public class NavigationService : INavigationService
{
    private Frame? _frame;

    public Type? CurrentPageType => _frame?.CurrentSourcePageType;

    public bool CanGoBack => _frame?.CanGoBack ?? false;

    public event EventHandler<Type>? Navigated;

    public void Initialize(object frame)
    {
        if (frame is Frame winUIFrame)
        {
            Initialize(winUIFrame);
        }
    }

    public void Initialize(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (_frame is not null)
        {
            _frame.Navigated -= OnFrameNavigated;
        }

        _frame = frame;
        _frame.Navigated += OnFrameNavigated;
    }

    public bool NavigateTo(Type pageType, object? parameter = null)
    {
        ArgumentNullException.ThrowIfNull(pageType);

        if (_frame is null)
        {
            return false;
        }

        if (_frame.CurrentSourcePageType == pageType)
        {
            return false;
        }

        if (_frame.DispatcherQueue is not null && !_frame.DispatcherQueue.HasThreadAccess)
        {
            return _frame.DispatcherQueue.TryEnqueue(() => _frame.Navigate(pageType, parameter));
        }

        return _frame.Navigate(pageType, parameter);
    }

    public bool NavigateTo<T>(object? parameter = null) where T : class
    {
        return NavigateTo(typeof(T), parameter);
    }

    public bool NavigateToDashboard(object? parameter = null)
    {
        var dashboardType = Type.GetType("SwitchCast.Views.DashboardPage, SwitchCast") ??
                            AppDomain.CurrentDomain.GetAssemblies()
                                .Select(a => a.GetType("SwitchCast.Views.DashboardPage"))
                                .FirstOrDefault(t => t is not null);

        if (dashboardType is not null)
        {
            return NavigateTo(dashboardType, parameter);
        }

        return false;
    }

    public bool NavigateToSources(object? parameter = null)
    {
        var sourcesType = Type.GetType("SwitchCast.Views.SourcesPage, SwitchCast") ??
                          AppDomain.CurrentDomain.GetAssemblies()
                              .Select(a => a.GetType("SwitchCast.Views.SourcesPage"))
                              .FirstOrDefault(t => t is not null);

        if (sourcesType is not null)
        {
            return NavigateTo(sourcesType, parameter);
        }

        return false;
    }

    public bool NavigateToPowerPointSlideControl(object? parameter = null)
    {
        var slideControlType = Type.GetType("SwitchCast.Views.PowerPointSlideControlPage, SwitchCast") ??
                               AppDomain.CurrentDomain.GetAssemblies()
                                   .Select(a => a.GetType("SwitchCast.Views.PowerPointSlideControlPage"))
                                   .FirstOrDefault(t => t is not null);

        if (slideControlType is not null)
        {
            return NavigateTo(slideControlType, parameter);
        }

        return false;
    }

    public bool NavigateToMusicLibrary(object? parameter = null)
    {
        var musicLibraryType = Type.GetType("SwitchCast.Views.MusicLibraryPage, SwitchCast") ??
                               AppDomain.CurrentDomain.GetAssemblies()
                                   .Select(a => a.GetType("SwitchCast.Views.MusicLibraryPage"))
                                   .FirstOrDefault(t => t is not null);

        if (musicLibraryType is not null)
        {
            return NavigateTo(musicLibraryType, parameter);
        }

        return false;
    }

    public bool GoBack()
    {
        if (_frame is not null && _frame.CanGoBack)
        {
            _frame.GoBack();
            return true;
        }

        return false;
    }

    private void OnFrameNavigated(object sender, NavigationEventArgs e)
    {
        if (e.SourcePageType is not null)
        {
            Navigated?.Invoke(this, e.SourcePageType);
        }
    }
}
