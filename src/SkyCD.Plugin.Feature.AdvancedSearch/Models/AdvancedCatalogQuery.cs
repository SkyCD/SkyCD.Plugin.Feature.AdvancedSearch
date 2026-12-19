using System.Collections.Generic;
using SkyCD.SDK.Models;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

public sealed record AdvancedCatalogQuery(
    CatalogItemKind? Kind,
    CatalogQueryCombination Combination,
    IReadOnlyList<AdvancedCatalogPredicate> Predicates,
    DuplicateFilterMode DuplicateFilter,
    ComparisonAlgorithm HashAlgorithm);
