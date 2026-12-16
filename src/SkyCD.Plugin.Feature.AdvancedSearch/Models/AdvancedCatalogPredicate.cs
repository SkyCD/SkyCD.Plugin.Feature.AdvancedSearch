using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

/// <summary>
/// One typed predicate. <see cref="Key"/> is required for <see cref="AdvancedCatalogField.CustomProperty"/>
/// and <see cref="AdvancedCatalogField.Metadata"/> and must be null otherwise.
/// <see cref="Value"/> is unused for <see cref="AdvancedCatalogOperator.IsMissing"/> and
/// <see cref="AdvancedCatalogOperator.IsPresent"/>; <see cref="Values"/> is only used for
/// <see cref="AdvancedCatalogOperator.OneOf"/>.
/// </summary>
public sealed record AdvancedCatalogPredicate
{
    /// <summary>Gets the field.</summary>
    public AdvancedCatalogField Field { get; init; }

    /// <summary>Gets the operator.</summary>
    public AdvancedCatalogOperator Operator { get; init; }

    /// <summary>Gets the key.</summary>
    public string? Key { get; init; }

    /// <summary>Gets the value.</summary>
    public object? Value { get; init; }

    /// <summary>Gets the values.</summary>
    public IReadOnlyList<object?>? Values { get; init; }
}
