using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using SwitchCast.Models;
using SwitchCast.ViewModels;

namespace SwitchCast.Views;

/// <summary>
/// vMix-inspired visual Source Rack workspace for managing queued presentation inputs.
/// </summary>
public sealed partial class SourcesPage : Page
{
    public SourcesPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<SourcesViewModel>();
        InitializeComponent();
        ViewModel.SetDispatcherQueue(DispatcherQueue);
    }

    public SourcesViewModel ViewModel { get; }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.SetDispatcherQueue(DispatcherQueue);
        ViewModel.SetPageVisibility(true);
        ViewModel.SyncQueuedRackItems();

        if (!ViewModel.HasDiscoveredSources && !ViewModel.IsRefreshing)
        {
            await ViewModel.RefreshSourcesCommand.ExecuteAsync(null);
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        ViewModel.SetPageVisibility(false);
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.SetPageVisibility(true);
        ViewModel.SyncQueuedRackItems();

        if (!ViewModel.HasDiscoveredSources && !ViewModel.IsRefreshing)
        {
            await ViewModel.RefreshSourcesCommand.ExecuteAsync(null);
        }
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.SetPageVisibility(false);
    }

    private void OnRackScrollViewerSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width > 0)
        {
            ViewModel.UpdateRackLayoutForWidth(e.NewSize.Width);
        }
    }

    private void OnImportNoticeClosed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        ViewModel.DismissImportNotice();
    }

    private async void OnAddSourceClicked(object sender, RoutedEventArgs e)
    {
        if (XamlRoot is null)
        {
            return;
        }

        if (!ViewModel.HasDiscoveredSources && !ViewModel.IsRefreshing)
        {
            await ViewModel.RefreshSourcesCommand.ExecuteAsync(null);
        }

        var dialog = new AddSourceDialog(ViewModel)
        {
            XamlRoot = XamlRoot
        };

        await dialog.ShowAsync();
    }

    private void OnRackCardSelected(object? sender, SourceRackItem item)
    {
        ViewModel.SelectRackItem(item);
    }

    private async void OnRackCardActivateRequested(object? sender, SourceRackItem item)
    {
        await ViewModel.ActivateRackItemAsync(item);
    }

    private async void OnRackCardRenameRequested(object? sender, SourceRackItem item)
    {
        await ShowRenameDialogAsync(item);
    }

    private async void OnRackCardPropertiesRequested(object? sender, SourceRackItem item)
    {
        await ShowPropertiesDialogAsync(item);
    }

    private void OnRackCardRefreshRequested(object? sender, SourceRackItem item)
    {
        ViewModel.SelectRackItem(item);
        if (ViewModel.RefreshSelectedRackItemCommand.CanExecute(null))
        {
            ViewModel.RefreshSelectedRackItemCommand.Execute(null);
        }
    }

    private async void OnRackCardRemoveRequested(object? sender, SourceRackItem item)
    {
        await ViewModel.RemoveRackItemAsync(item);
    }

    private async void OnRenameSelectedClicked(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRackItem is not null)
        {
            await ShowRenameDialogAsync(ViewModel.SelectedRackItem);
        }
    }

    private async void OnDetailsSelectedClicked(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRackItem is not null)
        {
            await ShowPropertiesDialogAsync(ViewModel.SelectedRackItem);
        }
    }

    private async Task ShowRenameDialogAsync(SourceRackItem item)
    {
        if (XamlRoot is null)
        {
            return;
        }

        var textBox = new TextBox
        {
            Text = item.Title,
            PlaceholderText = "Display label (leave blank to reset)",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        var dialog = new ContentDialog
        {
            Title = "Rename Source Label",
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            Content = textBox,
            XamlRoot = XamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            ViewModel.RenameRackItem(item, textBox.Text);
        }
    }

    private async Task ShowPropertiesDialogAsync(SourceRackItem item)
    {
        if (XamlRoot is null)
        {
            return;
        }

        var details = new StackPanel { Spacing = 6 };
        details.Children.Add(new TextBlock { Text = $"Display Label: {item.Title}", TextWrapping = TextWrapping.Wrap });
        details.Children.Add(new TextBlock { Text = $"Type: {item.TypeLabel}" });
        details.Children.Add(new TextBlock { Text = $"Status: {item.StatusText}" });
        details.Children.Add(new TextBlock { Text = $"Source ID: {item.Id}", TextWrapping = TextWrapping.Wrap });

        if (!string.IsNullOrWhiteSpace(item.Subtitle))
        {
            details.Children.Add(new TextBlock { Text = $"Details: {item.Subtitle}", TextWrapping = TextWrapping.Wrap });
        }

        if (item.Source is MediaFileSource media)
        {
            details.Children.Add(new TextBlock { Text = $"File: {media.FilePath}", TextWrapping = TextWrapping.Wrap });
        }
        else if (item.Source is PowerPointSource ppt)
        {
            details.Children.Add(new TextBlock { Text = $"File: {ppt.FilePath}", TextWrapping = TextWrapping.Wrap });
        }

        var dialog = new ContentDialog
        {
            Title = "Source Properties",
            CloseButtonText = "Close",
            Content = details,
            XamlRoot = XamlRoot
        };

        await dialog.ShowAsync();
    }
}
