using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Capabilities;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.Collections.Capabilities;
using SkyCD.Plugin.Feature.Collections.Models;
using SkyCD.SDK.UI.Catalog.Columns;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Collections.Models;

internal sealed class DynamicCollectionStore(ICatalog catalog, ISavedCatalogSearchCapability search,
    Func<IReadOnlyList<IDetailsColumn>> columns) : ICollectionStore
{
    public const string PropertyKey = "skycd.dynamic_collections";
    public bool SupportsManualMembership => false;
    public bool CanEditDefinition => true;

    private IReadOnlyList<DynamicCollectionDefinition> StoredDefinitions
    {
        get
        {
            if (!catalog.Properties.TryGetValue(PropertyKey, out var value)) return [];
            var data = value as DynamicCollectionCatalogData ?? JsonSerializer.SerializeToElement(value, JsonSerializerOptions.Web)
                .Deserialize<DynamicCollectionCatalogData>(JsonSerializerOptions.Web);
            return (data?.Collections ?? []).OrderBy(collection => collection.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }

    public IReadOnlyList<CollectionDefinition> Definitions => StoredDefinitions.Select(Project).ToArray();

    public async Task<CollectionDefinition?> CreateAsync(string name, CancellationToken token)
    {
        var validated = ValidateName(name, StoredDefinitions);
        var query = await search.EditQueryAsync(null, token);
        return query is null ? null : await CreateQueryAsync(validated, query, token);
    }

    public async Task<CollectionDefinition> FindOrCreateSearchAsync(string baseName, AdvancedCatalogQuery query, CancellationToken token)
    {
        var json = CatalogSearchQueryJson.Serialize(query);
        var name = baseName;
        var count = 2;
        var definitions = StoredDefinitions;
        while (definitions.FirstOrDefault(collection => string.Equals(collection.Name, name, StringComparison.OrdinalIgnoreCase)) is { } existing)
        {
            if (existing.SavedQueryJson == json) return Project(existing);
            name = $"{baseName} {count++}";
        }
        return await CreateQueryAsync(name, query, token);
    }

    private async Task<CollectionDefinition> CreateQueryAsync(string name, AdvancedCatalogQuery query, CancellationToken token)
    {
        var definitions = StoredDefinitions;
        var collection = new DynamicCollectionDefinition(Guid.NewGuid().ToString("N"), ValidateName(name, definitions),
            CatalogSearchQueryJson.Serialize(query));
        await SaveAsync(definitions.Append(collection), token);
        return Project(collection);
    }

    public Task RenameAsync(string id, string name, CancellationToken token) =>
        UpdateAsync(id, collection => collection with { Name = ValidateName(name, StoredDefinitions.Where(other => other.Id != id)) }, token);

    public Task DeleteAsync(string id, CancellationToken token) => SaveAsync(StoredDefinitions.Where(collection => collection.Id != id), token);

    public async Task EditAsync(string id, CancellationToken token)
    {
        var definition = GetDefinition(id);
        var query = await search.EditQueryAsync(CatalogSearchQueryJson.Deserialize(definition.SavedQueryJson), token);
        if (query is not null)
        {
            await UpdateAsync(id, collection => collection with { SavedQueryJson = CatalogSearchQueryJson.Serialize(query) }, token);
        }
    }

    public async Task<IReadOnlyList<CatalogItem>> ResolveAsync(CollectionDefinition definition, CancellationToken token)
    {
        var query = CatalogSearchQueryJson.Deserialize(GetDefinition(definition.Id).SavedQueryJson);
        var snapshot = new List<CatalogItem>();
        await foreach (var item in catalog.Items.GetAll(token)) snapshot.Add(item);
        var filters = columns();
        var results = await Task.Run(() => search.Evaluate(snapshot, query, filters, token), token);
        var byId = snapshot.DistinctBy(item => item.Id, StringComparer.Ordinal).ToDictionary(item => item.Id, StringComparer.Ordinal);
        return results.Where(match => byId.ContainsKey(match.Id)).Select(match => byId[match.Id]).ToArray();
    }

    private DynamicCollectionDefinition GetDefinition(string id) => StoredDefinitions.FirstOrDefault(collection => collection.Id == id)
        ?? throw new InvalidOperationException("The dynamic collection was not found.");

    private Task UpdateAsync(string id, Func<DynamicCollectionDefinition, DynamicCollectionDefinition> update, CancellationToken token)
    {
        var definitions = StoredDefinitions;
        if (!definitions.Any(collection => collection.Id == id)) throw new InvalidOperationException("The dynamic collection was not found.");
        return SaveAsync(definitions.Select(collection => collection.Id == id ? update(collection) : collection), token);
    }

    private async Task SaveAsync(IEnumerable<DynamicCollectionDefinition> definitions, CancellationToken token)
    {
        var hadPrevious = catalog.Properties.TryGetValue(PropertyKey, out var previous);
        catalog.Properties[PropertyKey] = new DynamicCollectionCatalogData { Collections = definitions.ToList() };
        try { await catalog.SaveAsync(token); }
        catch
        {
            if (hadPrevious) catalog.Properties[PropertyKey] = previous;
            else catalog.Properties.Remove(PropertyKey);
            throw;
        }
    }

    private static CollectionDefinition Project(DynamicCollectionDefinition collection) => new(collection.Id, collection.Name, []);

    private static string ValidateName(string name, IEnumerable<DynamicCollectionDefinition> existing)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0) throw new ArgumentException("A collection name is required.");
        if (existing.Any(other => string.Equals(other.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("A collection with that name already exists.");
        return trimmed;
    }
}
