namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

/// <summary>
/// Hash algorithm used for duplicate/unique comparison.
/// Never mixes different algorithms; each value is only compared against itself.
/// </summary>
public enum ComparisonAlgorithm
{
    /// <summary>None,</summary>
    None,
    /// <summary>Sha256,</summary>
    Sha256,
    /// <summary>Crc32</summary>
    Crc32
}
