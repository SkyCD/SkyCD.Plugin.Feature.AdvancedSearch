using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.SDK.UI.Catalog.Columns;
using SkyCD.SDK.UI.Catalog.Columns.Exceptions;
using SkyCD.SDK.Database.Catalog.Items;
using Xunit;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

public sealed class ContributedSearchTests
{
    [AvaloniaFact]
    public async Task PluginFilterCombinesWithBuiltInFields()
    {
        var column = new TestColumn();
        CatalogItem[] items =
        [
            new("1", "Report", CatalogItemKind.File),
            new("2", "Report", CatalogItemKind.Folder),
            new("3", "Photo", CatalogItemKind.File)
        ];
        var session = new TestSearchSession
        {
            AvailableDetailsColumns = [column],
            OnSearch = (query, token) => Task.FromResult(CatalogSearch.Evaluate(items, query, token, [column]))
        };
        using var model = new AdvancedCatalogFindDialogViewModel(session);
        model.AddFilterCommand.Execute(null);
        var row = Assert.Single(model.Filters);
        row.SelectedFieldOption = column;
        Assert.Equal(AdvancedCatalogField.Contributed, row.SelectedField);
        Assert.Equal([AdvancedCatalogOperator.Equals, AdvancedCatalogOperator.OneOf], row.Operators);
        Assert.Equal(AdvancedCatalogOperator.Equals, row.SelectedOperator);
        row.ValueText = "Report";
        model.SelectedScopeType = CatalogItemKind.File;
        await model.SearchAsync();
        Assert.Equal("1", Assert.Single(model.Results).Id);
        Assert.Equal(1, column.BuildCount);

        row.SelectedOperator = AdvancedCatalogOperator.Contains;
        await model.SearchAsync();
        Assert.False(model.IsSearching);
        Assert.Empty(model.Results);
        Assert.Contains("Contains", model.StatusText, StringComparison.Ordinal);
    }

    internal sealed class TestColumn(string title = "Plugin name") : IDetailsColumn
    {
        public string Key => "plugin.name";
        public string Title => title;
        public int Order => 0;
        public IReadOnlyCollection<CatalogComparisonMethod> SupportedExpressions => [CatalogComparisonMethod.Equals];
        public int BuildCount { get; private set; }
        public string? GetValue(CatalogItem item) => item.Name;

        public Expression<Func<CatalogItem, bool>> BuildFilter(CatalogComparisonMethod comparisonMethod, string searchTerm)
        {
            BuildCount++;
            return comparisonMethod == CatalogComparisonMethod.Equals
                ? item => item.Name == searchTerm
                : throw new UnsupportedCatalogComparisonException(comparisonMethod);
        }
    }
}
