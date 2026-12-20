using System.Collections.Generic;
using SkyCD.SDK.Models;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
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
                            index, CatalogItemKind.File, "File", null)).ToArray());
            }
        };
        using var model = new AdvancedCatalogFindDialogViewModel(session);
        model.AddFilterCommand.Execute(null);
        var row = Assert.Single(model.Filters);
        row.SelectedField = AdvancedCatalogField.SizeBytes;
        row.SelectedOperator = AdvancedCatalogOperator.OneOf;
        row.ValueText = "12; 24; ";
        model.SelectedScopeType = CatalogItemKind.File;
        model.SelectedSortKey = AdvancedFindSortKey.Size;

        await model.SearchAsync();

        Assert.NotNull(submitted);
        var predicate = Assert.Single(submitted.Root.Predicates);
        Assert.Equal(new object?[] { "12", "24" }, predicate.Values);
        Assert.Equal(CatalogItemKind.File, Assert.Single(submitted.Scope.Types!));
        Assert.Equal(1001, model.TotalMatches);
        Assert.True(model.ResultsTruncated);
        Assert.Equal(10, model.PageCount);
        model.NextPageCommand.Execute(null);
        Assert.Equal("101", model.Results[0].Id);
    }

    [Fact]
    public void QueryEditorRetainsSavedScopeAndUsesEditablePredicates()
    {
        using var model = new AdvancedCatalogFindDialogViewModel(new TestSearchSession());
        var query = new AdvancedCatalogQuery
        {
            Version = 1,
            Scope = new CatalogQueryScope { RootId = "folder", ImmediateChildrenOnly = true, IncludeDescendants = false },
            Root = new CatalogQueryGroup
            {
                Predicates = [new AdvancedCatalogPredicate
            {
                Field = AdvancedCatalogField.QuickFind, Operator = AdvancedCatalogOperator.Contains, Value = "old"
            }]
            }
        };
        model.InitializeQueryEditor(query);
        Assert.True(model.IsQueryEditor);
        var row = Assert.Single(model.Filters);
        Assert.Equal(AdvancedCatalogField.QuickFind, row.SelectedField);
        row.ValueText = "new";
        Assert.True(model.TryAcceptQuery(out var updated));
        Assert.Equal(query.Scope, updated.Scope);
        Assert.Equal(1, updated.Version);
        Assert.Equal("new", Assert.Single(updated.Root.Predicates).Value);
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

    [Fact]
    public async Task RefreshUpdatesRenamedRowsAndFindsNewMatches()
    {
        var entries = new List<CatalogItem>
        {
            new("keep", "Old match name", CatalogItemKind.File) { Path = "/Old match name" },
            new("remove", "Removed match", CatalogItemKind.File) { Path = "/Removed match" }
        };
        var session = new TestSearchSession
        {
            OnSearch = (query, token) => Task.FromResult(
                SkyCD.Plugin.Feature.AdvancedSearch.Search.CatalogSearch.Evaluate(entries, query, token))
        };
        using var model = new AdvancedCatalogFindDialogViewModel(session);
        model.AddFilterCommand.Execute(null);
        Assert.Single(model.Filters).ValueText = "match";
        await model.SearchAsync();
        model.SelectedResult = model.Results.Single(result => result.Id == "keep");

        entries[0] = entries[0] with { Name = "Renamed match", Path = "/Renamed match" };
        entries.RemoveAt(1);
        entries.Add(new("new", "New match", CatalogItemKind.File) { Path = "/New match" });
        entries.Add(new("other", "Other file", CatalogItemKind.File) { Path = "/Other file" });
        await model.RefreshResultsAsync();

        Assert.Equal(new[] { "new", "keep" }, model.Results.Select(result => result.Id));
        Assert.Equal("Renamed match", model.SelectedResult?.Name);
    }
}
