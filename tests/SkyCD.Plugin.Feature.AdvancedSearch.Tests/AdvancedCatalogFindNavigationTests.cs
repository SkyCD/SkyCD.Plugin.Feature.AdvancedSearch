using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.Catalog.Search;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

public sealed class AdvancedCatalogFindNavigationTests
{
    [AvaloniaFact]
    public void DoubleTapOpensTheClickedRowAndIgnoresBlankSpace()
    {
        var selected = MakeResult("Selected.txt");
        var clicked = MakeResult("Clicked.txt");
        string? opened = null;
        using var viewModel = new AdvancedCatalogFindDialogViewModel(new TestSearchSession { OnNavigate = id => opened = id })
        {
            Results = [selected, clicked],
            SelectedResult = selected
        };
        var window = new AdvancedCatalogFindWindow { DataContext = viewModel };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var list = Assert.IsType<ListBox>(window.FindControl<ListBox>("ResultsList"));
            var blankSpace = list.GetVisualDescendants().OfType<ScrollContentPresenter>().First();
            RaiseDoubleTap(blankSpace);
            Assert.True(window.IsVisible);
            Assert.Null(opened);

            var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(1));
            RaiseDoubleTap(row);
            Assert.Equal(clicked.Id, opened);
            Assert.False(window.IsVisible);
        }
        finally
        {
            if (window.IsVisible)
            {
                window.Close();
            }
        }
    }

    private static AdvancedSearchMatch MakeResult(string name) =>
        new(name, name, name, 0, CatalogRecordKind.File, "File", null);

    private static void RaiseDoubleTap(Control source)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        var pointerArgs = new PointerReleasedEventArgs(source, pointer, source, new Point(), 0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
            KeyModifiers.None, MouseButton.Left);
        source.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, pointerArgs));
    }
}
