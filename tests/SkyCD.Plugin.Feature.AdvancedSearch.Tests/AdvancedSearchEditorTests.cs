using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.Catalog.Search;
using Xunit;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

public sealed class AdvancedSearchEditorTests
{
    [Fact]
    public async Task BuildsTypedCriteriaAndPaginatesResults()
    {
        AdvancedCatalogQuery? submitted = null;
        var session = new TestSearchSession
        {
            OnSearch = (query, _) =>
            {
                submitted = query;
                return Task.FromResult<IReadOnlyList<AdvancedSearchMatch>>(
                    Enumerable.Range(1, 1001).Select(index =>
                        new AdvancedSearchMatch(index.ToString(), $"Entry {index}", $"/{index}",
                            index, CatalogRecordKind.File, "File", null)).ToArray());
            }
        };
        using var model = new AdvancedCatalogFindDialogViewModel(session);
        model.AddFilterCommand.Execute(null);
        var row = Assert.Single(model.Filters);
        row.SelectedField = AdvancedCatalogField.SizeBytes;
        row.SelectedOperator = AdvancedCatalogOperator.OneOf;
        row.ValueText = "12; 24; ";
        model.SelectedScopeType = CatalogRecordKind.File;

        await model.SearchAsync();

        Assert.NotNull(submitted);
        var predicate = Assert.Single(submitted.Root.Predicates);
        Assert.Equal(new object?[] { "12", "24" }, predicate.Values);
        Assert.Equal(CatalogRecordKind.File, Assert.Single(submitted.Scope.Types!));
        Assert.Equal(1001, model.TotalMatches);
        Assert.True(model.ResultsTruncated);
        Assert.Equal(10, model.PageCount);
        model.NextPageCommand.Execute(null);
        Assert.Equal("101", model.Results[0].Id);
    }

    [Fact]
    public async Task InvalidSizeKeepsTheQueryFromReachingTheHost()
    {
        var session = new TestSearchSession
        {
            OnSearch = (_, _) => throw new System.InvalidOperationException("The query should be rejected by the editor.")
        };
        using var model = new AdvancedCatalogFindDialogViewModel(session);
        model.AddFilterCommand.Execute(null);
        var row = Assert.Single(model.Filters);
        row.SelectedField = AdvancedCatalogField.SizeBytes;
        row.ValueText = "invalid";

        Assert.False(row.TryBuildPredicate(out _, out _));
        await model.SearchAsync();
        Assert.Empty(model.Results);
        Assert.False(model.HasSelectedResult);
    }
}
