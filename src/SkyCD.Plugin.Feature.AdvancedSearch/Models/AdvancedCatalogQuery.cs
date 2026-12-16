using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

public sealed record AdvancedCatalogQuery(
    CatalogRecordKind? Kind,
    CatalogQueryCombination Combination,
    IReadOnlyList<AdvancedCatalogPredicate> Predicates,
    DuplicateFilterMode DuplicateFilter,
    ComparisonAlgorithm HashAlgorithm);
