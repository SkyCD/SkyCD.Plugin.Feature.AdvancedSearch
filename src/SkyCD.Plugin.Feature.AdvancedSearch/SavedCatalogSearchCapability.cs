using System.Collections.Generic;
using System.Threading;
using SkyCD.Plugin.Feature.AdvancedSearch.Capabilities;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Models;

namespace SkyCD.Plugin.Feature.AdvancedSearch;

public sealed class SavedCatalogSearchCapability : ISavedCatalogSearchCapability
{
    public IReadOnlyList<AdvancedSearchMatch> Evaluate(IReadOnlyList<CatalogItem> items,
        AdvancedCatalogQuery query, IReadOnlyList<IDetailsColumn> columns, CancellationToken cancellationToken) =>
        SavedCatalogSearch.Evaluate(items, query, columns, cancellationToken);
}
