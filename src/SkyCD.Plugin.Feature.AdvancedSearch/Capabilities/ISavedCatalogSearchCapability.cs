using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.SDK.Plugins;
using SkyCD.SDK.UI.Catalog.Columns;
using SkyCD.SDK.Database.Catalog.Items;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Capabilities;

/// <summary>Advanced Search service available to declared dependent plugins.</summary>
public interface ISavedCatalogSearchCapability : IPluginCapability
{
    Task<AdvancedCatalogQuery?> EditQueryAsync(AdvancedCatalogQuery? initialQuery, CancellationToken cancellationToken);

    IReadOnlyList<AdvancedSearchMatch> Evaluate(IReadOnlyList<CatalogItem> items,
        AdvancedCatalogQuery query, IReadOnlyList<IDetailsColumn> columns, CancellationToken cancellationToken);
}
