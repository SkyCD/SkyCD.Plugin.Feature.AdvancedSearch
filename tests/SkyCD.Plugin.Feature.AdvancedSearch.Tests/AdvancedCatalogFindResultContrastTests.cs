using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.SDK.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using System.Linq;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

public sealed class AdvancedAdvancedSearchMatchContrastTests
{
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResultRowsExposeTheirPathAndUseConsistentForeground(bool darkTheme)
    {
        var selected = MakeResult("Selected.txt");
        var unselected = MakeResult("Other.txt");
        using var viewModel = new AdvancedCatalogFindDialogViewModel(new TestSearchSession())
        {
            Results = [selected, unselected],
            SelectedResult = selected
        };
        var theme = darkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
        var window = new AdvancedCatalogFindWindow { DataContext = viewModel, RequestedThemeVariant = theme };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(theme, window.ActualThemeVariant);
            var results = Assert.IsType<ListBox>(window.FindControl<ListBox>("ResultsList"));
            AssertDetailForeground(results, 0, selected, isSelected: true);
            AssertDetailForeground(results, 1, unselected, isSelected: false);
        }
        finally
        {
            window.Close();
        }
    }

    private static AdvancedSearchMatch MakeResult(string name) =>
        new(name, name, $"/sample/{name}", 0, CatalogItemKind.File, "File", "Archived");

    private static void AssertDetailForeground(ListBox results, int index, AdvancedSearchMatch result, bool isSelected)
    {
        var row = Assert.IsType<ListBoxItem>(results.ContainerFromIndex(index));
        Assert.Equal(result.FullPath, ControlAutomationPeer.CreatePeerForElement(row).GetName());
        Assert.Equal(isSelected, row.IsSelected);
        var labels = row.GetVisualDescendants().OfType<TextBlock>().ToArray();
        var name = Assert.Single(labels, label => label.Text == result.Name);
        var expected = Assert.IsAssignableFrom<ISolidColorBrush>(name.Foreground);

        foreach (var text in new[] { result.FullPath, result.DisplayType, result.Status })
        {
            var detail = Assert.Single(labels, label => label.Text == text);
            var brush = Assert.IsAssignableFrom<ISolidColorBrush>(detail.Foreground);
            Assert.Equal(expected.Color, brush.Color);
            Assert.Equal(expected.Opacity, brush.Opacity);
        }
    }
}
