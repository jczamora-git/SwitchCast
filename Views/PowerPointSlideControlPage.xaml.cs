using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using SwitchCast.ViewModels;
using Windows.UI;

namespace SwitchCast.Views;

/// <summary>
/// Dedicated PowerPoint Slide Control workspace page.
/// </summary>
public sealed partial class PowerPointSlideControlPage : Page
{
    public PowerPointSlideControlPage()
    {
        InitializeComponent();
        ViewModel = App.Current.Services.GetRequiredService<PowerPointSlideControlViewModel>();
        ViewModel.SetDispatcherQueue(DispatcherQueue);
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    public PowerPointSlideControlPage(PowerPointSlideControlViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        ViewModel.SetDispatcherQueue(DispatcherQueue);
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    public PowerPointSlideControlViewModel ViewModel { get; }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.SetDispatcherQueue(DispatcherQueue);
        await ViewModel.InitializeAsync();
        ScrollSelectedThumbnailIntoView();
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PreviewSlideSelected -= OnPreviewSlideSelected;
        ViewModel.PreviewSlideSelected += OnPreviewSlideSelected;
        await ViewModel.InitializeAsync();
        ScrollSelectedThumbnailIntoView();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PreviewSlideSelected -= OnPreviewSlideSelected;
    }

    private void OnPreviewSlideSelected(object? sender, int slideNumber)
    {
        ScrollSelectedThumbnailIntoView();
    }

    private void ScrollSelectedThumbnailIntoView()
    {
        var item = ViewModel.SelectedSlideItem;
        if (item is not null && FilmstripListView.Items.Contains(item))
        {
            FilmstripListView.ScrollIntoView(item, ScrollIntoViewAlignment.Default);
        }
    }
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is Visibility.Visible;
}

public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is Visibility.Collapsed;
}

public sealed class SlideImagePathConverter : IValueConverter
{
    private static readonly Dictionary<(string Path, int DecodeWidth), BitmapImage> Cache = new();
    private const int MaxCacheEntries = 256;

    public int DecodeWidth { get; set; } = 240;

    public object? Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not string path || string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var key = (path, DecodeWidth);
        if (Cache.TryGetValue(key, out var cached))
        {
            if (File.Exists(path))
            {
                return cached;
            }
            Cache.Remove(key);
            return null;
        }

        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var bitmap = new BitmapImage
            {
                DecodePixelWidth = DecodeWidth,
                UriSource = new Uri(path)
            };

            if (Cache.Count >= MaxCacheEntries)
            {
                Cache.Clear();
            }

            Cache[key] = bitmap;
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}

public sealed class PreviewBorderBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush SelectedBrush = new(Color.FromArgb(255, 255, 122, 89));
    private static readonly SolidColorBrush UnselectedBrush = new(Color.FromArgb(255, 44, 44, 44));

    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? SelectedBrush : UnselectedBrush;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}

public sealed class PreviewBorderThicknessConverter : IValueConverter
{
    private static readonly Thickness SelectedThickness = new(2.5);
    private static readonly Thickness UnselectedThickness = new(1);

    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? SelectedThickness : UnselectedThickness;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
