namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

/// <summary>A comparison applied to a catalog value.</summary>
public enum AdvancedCatalogOperator
{
    /// <summary>Contains,</summary>
    Contains,
    /// <summary>Equals,</summary>
    Equals,
    /// <summary>NotEquals,</summary>
    NotEquals,
    /// <summary>StartsWith,</summary>
    StartsWith,
    /// <summary>EndsWith,</summary>
    EndsWith,
    /// <summary>GreaterThan,</summary>
    GreaterThan,
    /// <summary>GreaterThanOrEqual,</summary>
    GreaterThanOrEqual,
    /// <summary>LessThan,</summary>
    LessThan,
    /// <summary>LessThanOrEqual,</summary>
    LessThanOrEqual,
    /// <summary>OneOf,</summary>
    OneOf,
    /// <summary>IsMissing,</summary>
    IsMissing,
    /// <summary>IsPresent</summary>
    IsPresent
}
