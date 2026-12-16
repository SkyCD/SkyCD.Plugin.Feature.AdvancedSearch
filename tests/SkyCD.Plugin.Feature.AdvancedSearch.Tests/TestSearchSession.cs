using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Catalog.Search;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

internal sealed class TestSearchSession : IAdvancedSearchSession
{
    private readonly Dictionary<string, (string Name, AdvancedCatalogQuery Query)> searches = [];

    public Func<AdvancedCatalogQuery, CancellationToken, Task<IReadOnlyList<AdvancedSearchMatch>>>? OnSearch { get; init; }

    public Action<string>? OnNavigate { get; init; }

    public string SubtreeId => string.Empty;

    public string GetSubtreeLabel(string id) => id;

    public IReadOnlyList<AdvancedSearchField> Fields => [];

    public bool CanSave => true;

    public bool IsValidSize(string value) => decimal.TryParse(value, out _);

    public Task<IReadOnlyList<AdvancedSearchMatch>> SearchAsync(
        AdvancedCatalogQuery query, CancellationToken cancellationToken) =>
        OnSearch?.Invoke(query, cancellationToken) ?? Task.FromResult<IReadOnlyList<AdvancedSearchMatch>>([]);

    public IReadOnlyList<SavedCatalogSearch> GetSavedSearches() =>
        searches.Select(search => new SavedCatalogSearch(search.Key, search.Value.Name)).ToArray();

    public AdvancedCatalogQuery Load(string id) => searches[id].Query;

    public void Save(string name, AdvancedCatalogQuery query) => searches.Add(name, (name, query));

    public void Update(string id, AdvancedCatalogQuery query) => searches[id] = (searches[id].Name, query);

    public void Navigate(string id) => OnNavigate?.Invoke(id);
}
