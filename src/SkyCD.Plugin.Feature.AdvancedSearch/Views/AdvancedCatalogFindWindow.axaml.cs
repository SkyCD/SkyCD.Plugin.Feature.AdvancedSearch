using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Views;

public partial class AdvancedCatalogFindWindow : Window
{
    public AdvancedCatalogFindWindow()
    {
        InitializeComponent();
        ResultsList.AddHandler(InputElement.KeyDownEvent, OnResultsKeyDown, RoutingStrategies.Tunnel);
        AddHandler(InputElement.KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnResultsTapped(object? sender, TappedEventArgs e)
    {
        var source = e.Source as Visual;
        var row = source as ListBoxItem ?? source?.FindAncestorOfType<ListBoxItem>();
        if (row?.Content is AdvancedSearchMatch result && ResultsList.ContainerFromItem(result) == row)
        {
            e.Handled = OpenResult(result);
        }
    }

    private void OnResultsKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None) return;
        e.Handled = OpenResult();
    }

    private void OnOpenResultClicked(object? sender, RoutedEventArgs e) => OpenResult();

    private bool OpenResult(AdvancedSearchMatch? result = null)
    {
        if (DataContext is AdvancedCatalogFindDialogViewModel vm)
        {
            result ??= vm.SelectedResult;
            if (vm.NavigateToResultCommand.CanExecute(result))
            {
                vm.NavigateToResultCommand.Execute(result);
                return true;
            }
        }

        return false;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            Close();
        }
    }

    private void OnUseQueryClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AdvancedCatalogFindDialogViewModel vm && vm.TryAcceptQuery(out var query)) Close(query);
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
