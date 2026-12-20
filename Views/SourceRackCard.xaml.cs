using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using SwitchCast.ViewModels;

namespace SwitchCast.Views;

/// <summary>
/// Compact vMix-inspired 16:9 source card for queued sources in the Source Rack.
/// </summary>
public sealed partial class SourceRackCard : UserControl
{
    public static readonly DependencyProperty ItemProperty =
        DependencyProperty.Register(
            nameof(Item),
            typeof(SourceRackItem),
            typeof(SourceRackCard),
            new PropertyMetadata(null, OnItemChanged));

    public SourceRackCard()
    {
        InitializeComponent();
    }

    public SourceRackItem? Item
    {
        get => (SourceRackItem?)GetValue(ItemProperty);
        set => SetValue(ItemProperty, value);
    }

    public double CardOpacity => Item?.IsAvailable == false ? 0.55 : 1.0;

    public event EventHandler<SourceRackItem>? CardSelected;
    public event EventHandler<SourceRackItem>? ActivateRequested;
    public event EventHandler<SourceRackItem>? RenameRequested;
    public event EventHandler<SourceRackItem>? PropertiesRequested;
    public event EventHandler<SourceRackItem>? RefreshRequested;
    public event EventHandler<SourceRackItem>? RemoveRequested;

    private static void OnItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SourceRackCard card)
        {
            card.Bindings.Update();
        }
    }

    private void OnCardPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (Item is not null)
        {
            CardSelected?.Invoke(this, Item);
        }
    }

    private void OnCardRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (Item is null)
        {
            return;
        }

        CardSelected?.Invoke(this, Item);
        ShowContextMenu(this, e.GetPosition(this));
        e.Handled = true;
    }

    private void OnMenuButtonClick(object sender, RoutedEventArgs e)
    {
        if (Item is null || sender is not FrameworkElement anchor)
        {
            return;
        }

        CardSelected?.Invoke(this, Item);
        ShowContextMenu(anchor, null);
    }

    private void ShowContextMenu(FrameworkElement anchor, Windows.Foundation.Point? point)
    {
        if (Item is null)
        {
            return;
        }

        var item = Item;
        var flyout = new MenuFlyout();

        if (item.CanActivate)
        {
            var activateItem = new MenuFlyoutItem
            {
                Text = "Activate",
                Icon = new FontIcon { Glyph = "\uE768" }
            };
            activateItem.Click += (_, _) => ActivateRequested?.Invoke(this, item);
            flyout.Items.Add(activateItem);
        }

        var renameItem = new MenuFlyoutItem
        {
            Text = "Rename label",
            Icon = new FontIcon { Glyph = "\uE8AC" }
        };
        renameItem.Click += (_, _) => RenameRequested?.Invoke(this, item);
        flyout.Items.Add(renameItem);

        var propsItem = new MenuFlyoutItem
        {
            Text = "Properties",
            Icon = new FontIcon { Glyph = "\uE946" }
        };
        propsItem.Click += (_, _) => PropertiesRequested?.Invoke(this, item);
        flyout.Items.Add(propsItem);

        if (item.CanRefreshThumbnail)
        {
            var refreshItem = new MenuFlyoutItem
            {
                Text = "Refresh thumbnail",
                Icon = new FontIcon { Glyph = "\uE72C" }
            };
            refreshItem.Click += (_, _) => RefreshRequested?.Invoke(this, item);
            flyout.Items.Add(refreshItem);
        }

        flyout.Items.Add(new MenuFlyoutSeparator());

        var removeItem = new MenuFlyoutItem
        {
            Text = "Remove from Queue",
            Icon = new FontIcon { Glyph = "\uE74D" }
        };
        removeItem.Click += (_, _) => RemoveRequested?.Invoke(this, item);
        flyout.Items.Add(removeItem);

        if (point.HasValue)
        {
            flyout.ShowAt(anchor, point.Value);
        }
        else
        {
            flyout.ShowAt(anchor);
        }
    }
}
