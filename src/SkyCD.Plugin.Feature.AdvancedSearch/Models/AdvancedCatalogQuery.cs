namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

/// <summary>
/// Versioned typed advanced-search query contract. Version 1 covers name/full path,
/// type/extension, size, status, custom properties and extracted metadata with
/// AND/OR groups. Stored values are compared; localized display strings never are.
/// </summary>
public sealed record AdvancedCatalogQuery
{
    /// <summary>Version 2 uses SDK virtual paths; version 1 uses the legacy space-delimited catalog paths.</summary>
    public const int CurrentVersion = 2;

    /// <summary>Gets the version.</summary>
    public int Version { get; init; } = CurrentVersion;

    /// <summary>Gets the sort key.</summary>
    public AdvancedFindSortKey SortKey { get; init; }

    /// <summary>Gets the sort descending.</summary>
    public bool SortDescending { get; init; }

    /// <summary>Gets the scope.</summary>
    public CatalogQueryScope Scope { get; init; } = new();

    /// <summary>Gets the root.</summary>
    public CatalogQueryGroup Root { get; init; } = new();

    /// <summary>Zero-based offset into the deterministically ordered matches.</summary>
    public int Skip { get; init; }

    /// <summary>Maximum matches to return. Clamped to 1..1000; defaults to 200.</summary>
    public int Take { get; init; } = 200;

    /// <summary>
    /// Optional pre-filter that classifies file entries as duplicates or uniques
    /// before ordinary predicates, sorting, and pagination are applied.
    /// When <see cref="DuplicateFilterMode.None"/> (default), search behavior is unchanged.
    /// </summary>
    public DuplicateFilterMode DuplicateFilter { get; init; } = DuplicateFilterMode.None;

    /// <summary>
    /// Hash algorithm used for duplicate/unique classification. Required when
    /// <see cref="DuplicateFilter"/> is not <see cref="DuplicateFilterMode.None"/>.
    /// </summary>
    public ComparisonAlgorithm HashAlgorithm { get; init; } = ComparisonAlgorithm.None;
}
