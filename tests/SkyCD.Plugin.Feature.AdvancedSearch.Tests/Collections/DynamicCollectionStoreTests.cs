using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Capabilities;
using SkyCD.Plugin.Feature.AdvancedSearch.Collections.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.SDK.Attributes;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Models;
using SkyCD.Testing;
using Xunit;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests.Collections;

public sealed class DynamicCollectionStoreTests
{
    [Fact]
    public void RequiresCollections()
    {
        var dependency = Assert.Single(typeof(DynamicCollectionsCapability).Assembly.GetCustomAttributes<RequiredPluginAttribute>());
        Assert.Equal("skycd.collections", dependency.PluginId);
    }

    [Fact]
    public async Task DynamicSearchPersistsAndReevaluatesChangedCatalog()
    {
        var token = TestContext.Current.CancellationToken;
        using var catalog = new InMemoryCatalogRepository([new("one", "Photo", CatalogItemKind.File), new("two", "Document", CatalogItemKind.File)]);
        var search = new TestSearchService { EditedQuery = Query("Photo") };
        var store = new DynamicCollectionStore(catalog, search, () => []);
        var collection = Assert.IsType<SkyCD.Plugin.Feature.Collections.Models.CollectionDefinition>(await store.CreateAsync("Photos", token));
        Assert.False(store.SupportsManualMembership);
        Assert.True(store.CanEditDefinition);
        Assert.Equal(collection.Id, (await store.FindOrCreateSearchAsync("Photos", Query("Photo"), token)).Id);
        Assert.Equal("one", Assert.Single(await store.ResolveAsync(collection, token)).Id);
        await catalog.Items.UpsertAsync(new("three", "Another Photo", CatalogItemKind.File), token);
        Assert.Equal(2, (await store.ResolveAsync(collection, token)).Count);
        Assert.True(catalog.Properties.ContainsKey(DynamicCollectionStore.PropertyKey));
        var reloaded = new DynamicCollectionStore(catalog, search, () => []);
        Assert.Equal(collection.Id, Assert.Single(reloaded.Definitions).Id);
        search.EditedQuery = Query("Document");
        await reloaded.EditAsync(collection.Id, token);
        Assert.Equal("two", Assert.Single(await reloaded.ResolveAsync(collection, token)).Id);
        await reloaded.RenameAsync(collection.Id, "Documents", token);
        Assert.Equal("Documents", Assert.Single(store.Definitions).Name);
        await reloaded.DeleteAsync(collection.Id, token);
        Assert.Empty(store.Definitions);
    }

    [Fact]
    public void QuickFindUsesWholeCatalogOrCurrentFolderScope()
    {
        var whole = QuickFindContext.Read(new Dictionary<string, string> { ["QuickFindQuery"] = "photo", ["QuickFindWholeCatalog"] = "true" });
        Assert.NotNull(whole);
        Assert.Null(whole.Scope.RootId);
        Assert.Equal(AdvancedCatalogField.QuickFind, Assert.Single(whole.Root.Predicates).Field);
        var folder = QuickFindContext.Read(new Dictionary<string, string> { ["QuickFindQuery"] = "photo", ["QuickFindRootId"] = "folder" });
        Assert.NotNull(folder);
        Assert.True(folder.Scope.ImmediateChildrenOnly);
        Assert.Equal("folder", folder.Scope.RootId);
        Assert.Equal(AdvancedCatalogField.Name, Assert.Single(folder.Root.Predicates).Field);
    }

    private static AdvancedCatalogQuery Query(string value) => new()
    {
        Root = new CatalogQueryGroup { Predicates = [new AdvancedCatalogPredicate { Field = AdvancedCatalogField.Name, Operator = AdvancedCatalogOperator.Contains, Value = value }] }
    };

    private sealed class TestSearchService : ISavedCatalogSearchCapability
    {
        public AdvancedCatalogQuery? EditedQuery { get; set; }
        public Task<AdvancedCatalogQuery?> EditQueryAsync(AdvancedCatalogQuery? initialQuery, CancellationToken cancellationToken) => Task.FromResult(EditedQuery);
        public IReadOnlyList<AdvancedSearchMatch> Evaluate(IReadOnlyList<CatalogItem> items, AdvancedCatalogQuery query,
            IReadOnlyList<IDetailsColumn> columns, CancellationToken cancellationToken) =>
            SavedCatalogSearch.Evaluate(items, query, columns, cancellationToken);
    }
}
