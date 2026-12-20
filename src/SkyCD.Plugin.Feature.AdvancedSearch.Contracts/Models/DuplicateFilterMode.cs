namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

/// <summary>
/// Controls the duplicate/unique pre-filter applied before ordinary search predicates.
/// </summary>
public enum DuplicateFilterMode
{
    /// <summary>No duplicate/unique filtering; existing behavior is unchanged.</summary>
    None,

    /// <summary>Return only file entries that belong to a size/hash group of two or more.</summary>
    Duplicates,

    /// <summary>Return only file entries that are singletons among classifiable files in scope.</summary>
    Uniques
}
