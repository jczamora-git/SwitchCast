using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SwitchCast.ViewModels;

namespace SwitchCast.Views;

/// <summary>
/// Dialog for discovering, importing, and queuing new presentation sources without activating them.
/// </summary>
public sealed partial class AddSourceDialog : ContentDialog
{
    private readonly SourcesViewModel _viewModel;
    private string _currentCategory = "Window";

    public AddSourceDialog(SourcesViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        CategorySelector.SelectedIndex = 0;
        RefreshList();
    }

    private void OnCategorySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CategorySelector.SelectedItem is ComboBoxItem item && item.Tag is string tag)
        {
            _currentCategory = tag;
            UpdateBrowseButtonState();
            RefreshList();
        }
    }

    private void UpdateBrowseButtonState()
    {
        switch (_currentCategory)
        {
            case "PowerPoint":
                BrowseFileButton.Visibility = Visibility.Visible;
                BrowseButtonText.Text = "Import .pptx...";
                break;
            case "Video":
                BrowseFileButton.Visibility = Visibility.Visible;
                BrowseButtonText.Text = "Browse Video...";
                break;
            case "Image":
                BrowseFileButton.Visibility = Visibility.Visible;
                BrowseButtonText.Text = "Browse Image...";
                break;
            default:
                BrowseFileButton.Visibility = Visibility.Collapsed;
                break;
        }
    }

    private void OnFilterTextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshList();
    }

    private async void OnRefreshClicked(object sender, RoutedEventArgs e)
    {
        RefreshAvailableButton.IsEnabled = false;
        try
        {
            await _viewModel.RefreshSourcesCommand.ExecuteAsync(null);
            RefreshList();
        }
        finally
        {
            RefreshAvailableButton.IsEnabled = true;
        }
    }

    private async void OnBrowseFileClicked(object sender, RoutedEventArgs e)
    {
        BrowseFileButton.IsEnabled = false;
        try
        {
            if (_currentCategory == "PowerPoint")
            {
                await _viewModel.ImportAndQueuePowerPointAsync();
            }
            else if (_currentCategory == "Video")
            {
                await _viewModel.ImportAndQueueMediaAsync(imagesOnly: false);
            }
            else if (_currentCategory == "Image")
            {
                await _viewModel.ImportAndQueueMediaAsync(imagesOnly: true);
            }

            RefreshList();
        }
        finally
        {
            BrowseFileButton.IsEnabled = true;
        }
    }

    private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AvailableListView.SelectedItem is SelectableSourceItem item)
        {
            IsPrimaryButtonEnabled = !item.IsSelected;
        }
        else
        {
            IsPrimaryButtonEnabled = false;
        }
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (AvailableListView.SelectedItem is SelectableSourceItem item && !item.IsSelected)
        {
            _viewModel.AddSourceToQueue(item);
        }
    }

    private void RefreshList()
    {
        var items = _viewModel.GetDiscoverableSourcesForDialog(_currentCategory, FilterBox?.Text);
        AvailableListView.ItemsSource = items;
        EmptyListText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        IsPrimaryButtonEnabled = false;
    }
}
