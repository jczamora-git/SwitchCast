using System.Diagnostics;
using Windows.ApplicationModel.DataTransfer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SwitchCast.Models.Diagnostics;
using SwitchCast.Services.Diagnostics;
using SwitchCast.ViewModels;
using SwitchCast.Views.Dialogs;

namespace SwitchCast.Views;

/// <summary>
/// Settings view for configuring theme, window properties, viewing version diagnostics, and reviewing error reports.
/// </summary>
public sealed partial class SettingsPage : Page
{
    private readonly IErrorReportingService _reportingService;
    private readonly IDiagnosticReportBuilder _reportBuilder;

    public SettingsPage()
    {
        InitializeComponent();
        ViewModel = App.Current.Services.GetRequiredService<SettingsViewModel>();
        ViewModel.SetDispatcherQueue(DispatcherQueue);
        _reportingService = App.Current.Services.GetRequiredService<IErrorReportingService>();
        _reportBuilder = App.Current.Services.GetRequiredService<IDiagnosticReportBuilder>();

        Loaded += (s, e) =>
        {
            ViewModel.OnPageLoaded();
            UpdateAdaptiveLayouts(SettingsContentPanel.ActualWidth);
        };
        Unloaded += (s, e) => ViewModel.OnPageUnloaded();
    }

    public SettingsViewModel ViewModel { get; }

    public Microsoft.UI.Xaml.Media.Brush GetPipelineForeground(bool isPresenting)
    {
        string key = isPresenting ? "AppAccentBrush" : "AppTextSecondaryBrush";
        if (Application.Current?.Resources is { } res &&
            res.TryGetValue(key, out var brushObj) &&
            brushObj is Microsoft.UI.Xaml.Media.Brush brush)
        {
            return brush;
        }

        return new Microsoft.UI.Xaml.Media.SolidColorBrush(
            isPresenting ? Windows.UI.Color.FromArgb(255, 255, 122, 89) : Windows.UI.Color.FromArgb(255, 158, 158, 158));
    }

    private void OnContentPanelSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateAdaptiveLayouts(e.NewSize.Width);
    }

    private void UpdateAdaptiveLayouts(double contentWidth)
    {
        if (contentWidth <= 0) return;

        bool isWide = contentWidth >= 780;

        // Adaptive Diagnostic Summary Cards (3-column on wide, 2-column wrapped on narrow)
        if (DiagSummaryGrid is not null && DiagSummaryCard3 is not null)
        {
            if (isWide)
            {
                DiagSummaryGrid.RowDefinitions[1].Height = new GridLength(0);
                Grid.SetRow(DiagSummaryCard3, 0);
                Grid.SetColumn(DiagSummaryCard3, 2);
                Grid.SetColumnSpan(DiagSummaryCard3, 1);
            }
            else
            {
                DiagSummaryGrid.RowDefinitions[1].Height = GridLength.Auto;
                Grid.SetRow(DiagSummaryCard3, 1);
                Grid.SetColumn(DiagSummaryCard3, 0);
                Grid.SetColumnSpan(DiagSummaryCard3, 2);
            }
        }

        // Adaptive Hardware Summary Cards (3-column on wide, 2-column wrapped on narrow)
        if (HardwareSummaryGrid is not null && HardwareSummaryCard3 is not null)
        {
            if (isWide)
            {
                HardwareSummaryGrid.RowDefinitions[1].Height = new GridLength(0);
                Grid.SetRow(HardwareSummaryCard3, 0);
                Grid.SetColumn(HardwareSummaryCard3, 2);
                Grid.SetColumnSpan(HardwareSummaryCard3, 1);
            }
            else
            {
                HardwareSummaryGrid.RowDefinitions[1].Height = GridLength.Auto;
                Grid.SetRow(HardwareSummaryCard3, 1);
                Grid.SetColumn(HardwareSummaryCard3, 0);
                Grid.SetColumnSpan(HardwareSummaryCard3, 2);
            }
        }

        // Adaptive Performance Monitor Cards (2-column on wide screens >= 840, stacked 1-column on narrow)
        if (PerfMonitorGrid is not null && PerfRightCol is not null && PerfMonitorCol1 is not null)
        {
            if (contentWidth >= 840)
            {
                PerfMonitorCol1.Width = new GridLength(1, GridUnitType.Star);
                Grid.SetRow(PerfRightCol, 0);
                Grid.SetColumn(PerfRightCol, 1);
            }
            else
            {
                PerfMonitorCol1.Width = new GridLength(0);
                Grid.SetRow(PerfRightCol, 1);
                Grid.SetColumn(PerfRightCol, 0);
            }
        }
    }

    private async void OnViewIncidentDetailsClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is DiagnosticIncident incident)
        {
            var targetRoot = App.MainWindowInstance?.Content?.XamlRoot ?? XamlRoot;
            await ErrorReportDialog.ShowAsync(targetRoot, incident, _reportingService, _reportBuilder);
        }
    }

    private async void OnClearIncidentHistoryClick(object sender, RoutedEventArgs e)
    {
        var targetRoot = App.MainWindowInstance?.Content?.XamlRoot ?? XamlRoot;
        if (targetRoot is null) return;

        var confirmDialog = new ContentDialog
        {
            Title = "Clear Incident History?",
            Content = "All local diagnostic reports and incident logs will be permanently deleted. This action cannot be undone.",
            PrimaryButtonText = "Clear History",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = targetRoot
        };

        var result = await confirmDialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            await ViewModel.ClearDiagnosticsHistoryAsync();
        }
    }

    private void OnCopyIncidentClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is DiagnosticIncident incident)
        {
            try
            {
                string report = _reportBuilder.BuildPlainTextReport(incident);
                var dataPackage = new DataPackage();
                dataPackage.SetText(report);
                Clipboard.SetContent(dataPackage);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SettingsPage] Failed to copy incident report: {ex.Message}");
            }
        }
    }
}
