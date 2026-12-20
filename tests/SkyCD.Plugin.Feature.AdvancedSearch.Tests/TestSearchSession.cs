using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

internal sealed class TestSearchSession : ICatalogSearch
{
    public IReadOnlyList<IDetailsColumn> AvailableDetailsColumns { get; init; } = [];

    public Func<AdvancedCatalogQuery, CancellationToken, Task<IReadOnlyList<AdvancedSearchMatch>>>? OnSearch { get; init; }

    public Action<string>? OnNavigate { get; init; }

    public Task<IReadOnlyList<AdvancedSearchMatch>> SearchAsync(
        AdvancedCatalogQuery query, CancellationToken cancellationToken) =>
        OnSearch?.Invoke(query, cancellationToken) ?? Task.FromResult<IReadOnlyList<AdvancedSearchMatch>>([]);

    public Task<bool> SelectItemAsync(string id)
    {
        OnNavigate?.Invoke(id);
        return Task.FromResult(true);
    }
}
