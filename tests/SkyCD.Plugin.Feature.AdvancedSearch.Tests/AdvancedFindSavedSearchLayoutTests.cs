using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.Catalog.Search;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkyCD.UI.Components.Localization;
using SkyCD.UI.Localization;
using SkyCD.UI.Controls.Inputs;
using Xunit;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

public sealed class AdvancedFindSavedSearchLayoutTests
{
    [AvaloniaFact]
    public void SavedSearchSelectionSurvivesConsecutiveUpdates()
    {
        var savedSearches = new TestSearchSession();
        savedSearches.Save("Sunsets", new AdvancedCatalogQuery
        {
            Scope = new CatalogQueryScope { RootId = "folder" },
            Root = new CatalogQueryGroup
            {
                Predicates =
                [
                    new AdvancedCatalogPredicate
                    {
                        Field = AdvancedCatalogField.Name,
                        Operator = AdvancedCatalogOperator.Contains,
                        Value = "sunset old"
                    }
                ]
            }
        });

        var saved = Assert.Single(savedSearches.GetSavedSearches());
        using var vm = new AdvancedCatalogFindDialogViewModel(savedSearches);
        var window = new AdvancedCatalogFindWindow { DataContext = vm };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var picker = Assert.Single(window.GetVisualDescendants().OfType<LabeledSelect>(),
                control => ReferenceEquals(control.ItemsSource, vm.SavedSearches));
            var update = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                control => ReferenceEquals(control.Command, vm.UpdateSavedSearchCommand));
            Assert.False(update.IsEffectivelyEnabled);

            picker.SelectedValue = vm.SavedSearches.Single();
            vm.LoadSavedSearchCommand.Execute(null);
            var filter = Assert.Single(vm.Filters);

            foreach (var criterion in new[] { "sunset new", "sunset old" })
            {
                filter.ValueText = criterion;
                Assert.True(update.IsEffectivelyEnabled);
                vm.UpdateSavedSearchCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                Assert.Same(vm.SavedSearches.Single(), picker.SelectedValue);
                Assert.Equal(saved.Id, vm.SelectedSavedSearch?.Id);
                var persisted = savedSearches.Load(saved.Id);
                Assert.Equal("folder", persisted.Scope.RootId);
                Assert.Equal(criterion, Assert.Single(persisted.Root.Predicates).Value?.ToString());
            }

            picker.SelectedValue = null;
            Assert.False(update.IsEffectivelyEnabled);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("en", 760, 580, 1.0)]
    [InlineData("lt", 760, 580, 1.0)]
    [InlineData("en", 640, 440, 1.5)]
    [InlineData("lt", 640, 440, 1.5)]
    [InlineData("en", 640, 440, 2.0)]
    [InlineData("lt", 640, 440, 2.0)]
    public void SavedSearchAndDialogActionsFitTheWindow(string language, int width, int height, double scaling)
    {
        var localization = LocalizationService.Current;
        var originalServiceCulture = localization.CurrentCulture;
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        var originalDefaultCulture = CultureInfo.DefaultThreadCurrentCulture;
        var originalDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
        var savedSearches = new TestSearchSession();
        try
        {
            localization.SetCulture(CultureInfo.GetCultureInfo(language));
            using var vm = new AdvancedCatalogFindDialogViewModel(savedSearches);
            var window = new AdvancedCatalogFindWindow { DataContext = vm, Width = width, Height = height };
            window.Show();
            try
            {
                window.SetRenderScaling(scaling);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(scaling, window.RenderScaling);
                var name = window.FindControl<TextBox>("SavedSearchNameBox")!;
                Assert.True(name.IsEffectivelyVisible);
                var viewport = Assert.Single(name.GetVisualDescendants().OfType<TextPresenter>());
                using var layout = new TextLayout(name.PlaceholderText!,
                    new Typeface(name.FontFamily, name.FontStyle, name.FontWeight, name.FontStretch),
                    name.FontSize, name.Foreground);

                Assert.True(viewport.Bounds.Width >= layout.Width,
                    $"The placeholder needs {layout.Width}px but the field has {viewport.Bounds.Width}px.");

                var actionLabels = new[] { SearchKeys.SaveSearch, SearchKeys.LoadSearch, SearchKeys.UpdateSearch, SearchKeys.OpenResult, UiKeys.Close };
                var buttons = window.GetVisualDescendants().OfType<Button>().ToArray();
                foreach (var label in actionLabels)
                {
                    var button = Assert.Single(buttons, candidate => Equals(candidate.Content, label == UiKeys.Close ? localization.Get(label) : SearchKeys.Text.Get(label)));
                    Assert.True(button.IsEffectivelyVisible);
                    var topLeft = button.TranslatePoint(default, window)!.Value;
                    var bottomRight = button.TranslatePoint(new Point(button.Bounds.Width, button.Bounds.Height), window)!.Value;
                    Assert.InRange(topLeft.X, 0, window.ClientSize.Width);
                    Assert.InRange(topLeft.Y, 0, window.ClientSize.Height);
                    Assert.InRange(bottomRight.X, topLeft.X, window.ClientSize.Width);
                    Assert.InRange(bottomRight.Y, topLeft.Y, window.ClientSize.Height);
                }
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
