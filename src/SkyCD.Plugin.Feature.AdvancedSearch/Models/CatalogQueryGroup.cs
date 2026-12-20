using System.Collections.Generic;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

/// <summary>AND (<see cref="CatalogQueryCombination.All"/>) or OR (<see cref="CatalogQueryCombination.Any"/>) combination of predicates and nested groups.</summary>
public sealed record CatalogQueryGroup
{
    /// <summary>Gets the combination.</summary>
    public CatalogQueryCombination Combination { get; init; } = CatalogQueryCombination.All;

    /// <summary>Gets the predicates.</summary>
    public IReadOnlyList<AdvancedCatalogPredicate> Predicates { get; init; } = [];

    /// <summary>Gets the groups.</summary>
    public IReadOnlyList<CatalogQueryGroup> Groups { get; init; } = [];
}
