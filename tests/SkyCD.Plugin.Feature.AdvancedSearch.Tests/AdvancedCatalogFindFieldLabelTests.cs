using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkyCD.UI.Localization;
using SkyCD.UI.Controls.Inputs;
using Xunit;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

public sealed class AdvancedCatalogFindFieldLabelTests
{
    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("lt")]
    public void ContributedFieldSelectorFitsAtMinimumWindowSize(string language)
    {
        var localization = LocalizationService.Current;
        var originalCulture = localization.CurrentCulture;
        localization.SetCulture(CultureInfo.GetCultureInfo(language));
        var column = new ContributedSearchTests.TestColumn(language == "lt" ? "Vėluojančios paskolos" : "Overdue catalog loans");
        using var viewModel = new AdvancedCatalogFindDialogViewModel(new TestSearchSession { AvailableDetailsColumns = [column] });
        viewModel.AddFilterCommand.Execute(null);
        var row = Assert.Single(viewModel.Filters);
        row.SelectedField = AdvancedCatalogField.Contributed;
        var window = new AdvancedCatalogFindWindow { DataContext = viewModel, Width = 640, Height = 440 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var selector = Assert.Single(window.GetVisualDescendants().OfType<LabeledSelect>(),
                control => ReferenceEquals(control.SelectedValue, column));
            Assert.True(selector.IsVisible);
            Assert.True(selector.Bounds.Width > 0);
            Assert.Contains(selector.GetVisualDescendants().OfType<TextBlock>(), label => label.Text == column.Title);
        }
        finally
        {
            window.Close();
            localization.SetCulture(originalCulture);
        }
    }

    [AvaloniaTheory]
    [InlineData("en", "Save search as collection")]
    [InlineData("lt", "Išsaugoti paiešką kaip rinkinį")]
    public void SaveSearchActionFitsAtMinimumWindowSize(string language, string label)
    {
        var originalCulture = LocalizationService.Current.CurrentCulture;
        LocalizationService.Current.SetCulture(CultureInfo.GetCultureInfo(language));
        using var viewModel = new AdvancedCatalogFindDialogViewModel(new TestSearchSession());
        var window = new AdvancedCatalogFindWindow { DataContext = viewModel, Width = 640, Height = 440 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var button = Assert.Single(window.GetVisualDescendants().OfType<Button>(), candidate => Equals(candidate.Content, label));
            Assert.True(button.IsEffectivelyVisible);
            Assert.True(button.Bounds.Width >= 90);
            Assert.True(button.TranslatePoint(new Avalonia.Point(button.Bounds.Width, button.Bounds.Height), window) is { } end &&
                end.X <= window.Bounds.Width && end.Y <= window.Bounds.Height);
        }
        finally
        {
            window.Close();
            LocalizationService.Current.SetCulture(originalCulture);
        }
    }

    [AvaloniaTheory]
    [InlineData("en", "Size (bytes)", "Full path")]
    [InlineData("lt", "Dydis (baitais)", "Visas kelias")]
    public void FilterAndSortDisplayLocalizedLabelsWhileKeepingTheirIdentifiers(
        string language, string fieldLabel, string sortLabel)
    {
        var localization = LocalizationService.Current;
        var originalServiceCulture = localization.CurrentCulture;
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        var originalDefaultCulture = CultureInfo.DefaultThreadCurrentCulture;
        var originalDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
        try
        {
            localization.SetCulture(CultureInfo.GetCultureInfo(language));
            using var viewModel = new AdvancedCatalogFindDialogViewModel(new TestSearchSession()) { SelectedSortKey = AdvancedFindSortKey.FullPath };
            viewModel.AddFilterCommand.Execute(null);
            var row = Assert.Single(viewModel.Filters);
            row.SelectedField = AdvancedCatalogField.SizeBytes;

            var window = new AdvancedCatalogFindWindow { DataContext = viewModel };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();

                var selectors = window.GetVisualDescendants().OfType<LabeledSelect>().ToArray();
                var field = Assert.Single(selectors, selector => selector.SelectedValue is AdvancedCatalogField);
                var sort = Assert.Single(selectors, selector => selector.SelectedValue is AdvancedFindSortKey);
                Assert.Equal(AdvancedCatalogField.SizeBytes, field.SelectedValue);
                Assert.Equal(AdvancedFindSortKey.FullPath, sort.SelectedValue);
                Assert.Contains(field.GetVisualDescendants().OfType<TextBlock>(), label => label.Text == fieldLabel);
                Assert.Contains(sort.GetVisualDescendants().OfType<TextBlock>(), label => label.Text == sortLabel);
            }
            finally
            {
                window.Close();
            }
        }
        finally
        {
            localization.SetCulture(originalServiceCulture);
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
            CultureInfo.DefaultThreadCurrentCulture = originalDefaultCulture;
            CultureInfo.DefaultThreadCurrentUICulture = originalDefaultUiCulture;
        }
    }
}
