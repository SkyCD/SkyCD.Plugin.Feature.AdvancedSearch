using System.Collections.Generic;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Collections.Models;

public sealed class DynamicCollectionCatalogData
{
    public List<DynamicCollectionDefinition> Collections { get; set; } = [];
}
