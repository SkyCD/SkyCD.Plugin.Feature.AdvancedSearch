using System.Collections.Generic;
using System.Threading;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.SDK.Capabilities;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Models;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Capabilities;

/// <summary>Advanced Search service available to declared dependent plugins.</summary>
public interface ISavedCatalogSearchCapability : IPluginCapability
{
    IReadOnlyList<AdvancedSearchMatch> Evaluate(IReadOnlyList<CatalogItem> items,
        AdvancedCatalogQuery query, IReadOnlyList<IDetailsColumn> columns, CancellationToken cancellationToken);
}
