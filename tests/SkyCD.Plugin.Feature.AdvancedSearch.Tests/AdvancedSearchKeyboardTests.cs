using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.SDK.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Xunit;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

public sealed class AdvancedSearchKeyboardTests
{
    [AvaloniaTheory]
    [InlineData(PhysicalKey.Escape, false)]
    [InlineData(PhysicalKey.Enter, true)]
    public void AdvancedFind_EnterRevealsAndEscapeCloses(PhysicalKey key, bool shouldOpen)
    {
        var ownerField = new TextBox();
        var owner = new Window { Content = ownerField };
        var match = new AdvancedSearchMatch("entry", "Fixture.txt", "Library / Fixture.txt", 0, CatalogItemKind.File, "File", null);
        string? opened = null;
        using var viewModel = new AdvancedCatalogFindDialogViewModel(new TestSearchSession { OnNavigate = id => opened = id })
        {
            Results = [match],
            SelectedResult = match
        };
        var dialog = new AdvancedCatalogFindWindow { DataContext = viewModel };
        owner.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Assert.True(ownerField.Focus());
            dialog.Show(owner);
            Dispatcher.UIThread.RunJobs();
            var list = dialog.FindControl<ListBox>("ResultsList")!;
            var row = Assert.IsType<ListBoxItem>(list.ContainerFromItem(match));
            Assert.True(row.Focus());
            Assert.Same(row, dialog.FocusManager?.GetFocusedElement());

            dialog.KeyPressQwerty(key, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(shouldOpen, dialog.IsVisible);
            Assert.Equal(shouldOpen ? match.Id : null, opened);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }
}
