using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Search;

internal interface ICatalogSearch
{
    Task<IReadOnlyList<AdvancedSearchMatch>> SearchAsync(AdvancedCatalogQuery query, CancellationToken cancellationToken);
    Task<bool> SelectItemAsync(string id);
}
