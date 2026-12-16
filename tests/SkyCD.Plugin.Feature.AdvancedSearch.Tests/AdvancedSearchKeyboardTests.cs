using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.Catalog.Search;
using System.Threading.Tasks;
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
    public async Task AdvancedFind_KeyboardClosesModalAndRestoresOwnerFocus(PhysicalKey key, bool shouldOpen)
    {
        var ownerField = new TextBox();
        var owner = new Window { Content = ownerField };
        var match = new AdvancedSearchMatch("entry", "Fixture.txt", "Library / Fixture.txt", 0, CatalogRecordKind.File, "File", null);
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
            var result = dialog.ShowDialog<bool>(owner);
            Dispatcher.UIThread.RunJobs();
            var list = dialog.FindControl<ListBox>("ResultsList")!;
            var row = Assert.IsType<ListBoxItem>(list.ContainerFromItem(match));
            Assert.True(row.Focus());
            Assert.Same(row, dialog.FocusManager?.GetFocusedElement());

            dialog.KeyPressQwerty(key, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            Assert.True(result.IsCompleted);
            Assert.Equal(shouldOpen, await result);
            Assert.Equal(shouldOpen ? match.Id : null, opened);
            Assert.Same(ownerField, owner.FocusManager?.GetFocusedElement());
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }
}
