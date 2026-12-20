using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Models;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

/// <summary>A catalog search result and its display values.</summary>
/// <param name="Id">Stable entry identifier.</param>
/// <param name="Name">Entry name.</param>
/// <param name="FullPath">Full catalog path.</param>
/// <param name="Size">Stored entry size.</param>
/// <param name="Kind">Stored entry kind.</param>
/// <param name="DisplayType">Display label for the type.</param>
/// <param name="Status">Stored entry status.</param>
public sealed record AdvancedSearchMatch(
    string Id, string Name, string FullPath, long Size, CatalogItemKind Kind, string DisplayType, string? Status);
