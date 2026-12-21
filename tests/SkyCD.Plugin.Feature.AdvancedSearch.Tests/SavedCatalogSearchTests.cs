using System.Linq;
using System.Text.Json;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.SDK.Database.Catalog.Items;
using Xunit;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

public sealed class SavedCatalogSearchTests
{
    [Fact]
    public void ReadsLegacyQueryAndEvaluatesNestedScopeAndContributedFilters()
    {
        const string json = """
            {"version":1,"sortKey":"Name","sortDescending":false,"scope":{"rootId":"folder","includeDescendants":false,"immediateChildrenOnly":true,"types":["File"]},"root":{"combination":"All","predicates":[],"groups":[{"combination":"Any","predicates":[{"field":"Contributed","operator":"Equals","key":"plugin.name","value":"Report","values":null},{"field":"QuickFind","operator":"Contains","key":null,"value":"Folder / Photo","values":null}],"groups":[]}]},"skip":0,"take":200,"duplicateFilter":"None","hashAlgorithm":"None"}
            """;
        var query = CatalogSearchQueryJson.Deserialize(json);
        Assert.Equal(json, CatalogSearchQueryJson.Serialize(query));
        CatalogItem[] items =
        [
            new("folder", "Folder", CatalogItemKind.Folder) { Path = "/Folder" },
            new("report", "Report", CatalogItemKind.File) { ParentId = "folder", Path = "/Folder/Report" },
            new("photo", "Photo", CatalogItemKind.File) { ParentId = "folder", Path = "/Folder/Photo" },
            new("other", "Report", CatalogItemKind.File) { Path = "/Report" }
        ];
        var column = new ContributedSearchTests.TestColumn();
        Assert.Equal(["photo", "report"], SavedCatalogSearch.Evaluate(items, query, [column], TestContext.Current.CancellationToken).Select(match => match.Id));
        Assert.Equal("photo", Assert.Single(SavedCatalogSearch.Evaluate(items, query, cancellationToken: TestContext.Current.CancellationToken)).Id);

        items[2] = items[2] with { Name = "Renamed", Path = "/Folder/Renamed" };
        Assert.Equal("report", Assert.Single(SavedCatalogSearch.Evaluate(items, query, [column], TestContext.Current.CancellationToken)).Id);
    }

    [Fact]
    public void CurrentQueryUsesSdkPathsAndResolvesAllMatches()
    {
        var query = new AdvancedCatalogQuery
        {
            Take = 1,
            Root = new CatalogQueryGroup
            {
                Predicates = [new AdvancedCatalogPredicate { Field = AdvancedCatalogField.FullPath,
                    Operator = AdvancedCatalogOperator.StartsWith, Value = "/Folder/" }]
            }
        };
        CatalogItem[] items =
        [
            new("file1", "A", CatalogItemKind.File) { Path = "/Folder/A" },
            new("file2", "B", CatalogItemKind.File) { Path = "/Folder/B" }
        ];
        var restored = CatalogSearchQueryJson.Deserialize(CatalogSearchQueryJson.Serialize(query));
        Assert.Equal(AdvancedCatalogQuery.CurrentVersion, restored.Version);
        Assert.Equal(["file1", "file2"], SavedCatalogSearch.Evaluate(items, restored, cancellationToken: TestContext.Current.CancellationToken).Select(match => match.Id));
    }

    [Fact]
    public void SavedQueryToleratesChangedColumnComparisons()
    {
        var query = new AdvancedCatalogQuery
        {
            Root = new CatalogQueryGroup
            {
                Predicates = [new AdvancedCatalogPredicate { Field = AdvancedCatalogField.Contributed,
                    Key = "plugin.name", Operator = AdvancedCatalogOperator.Contains, Value = "Report" }]
            }
        };
        CatalogItem[] items = [new("report", "Report", CatalogItemKind.File)];
        Assert.Empty(SavedCatalogSearch.Evaluate(items, query, [new ContributedSearchTests.TestColumn()],
            TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"version\":3,\"scope\":{},\"root\":{}}")]
    [InlineData("{\"version\":1,\"scope\":null,\"root\":{}}")]
    public void RejectsUnsupportedOrMalformedQueries(string json) =>
        Assert.Throws<JsonException>(() => CatalogSearchQueryJson.Deserialize(json));
}
