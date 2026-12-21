using System.Collections.Generic;
using System.Text.Json.Serialization;
using SkyCD.SDK.Database.Catalog.Items;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

/// <summary>
/// Narrows evaluation to a subtree and/or a set of entry kinds.
/// Null <see cref="RootId"/> searches the whole catalog; otherwise the root entry
/// itself is included and descendants are included when <see cref="IncludeDescendants"/> is set.
/// </summary>
public sealed record CatalogQueryScope
{
    /// <summary>Gets the root id.</summary>
    public string? RootId { get; init; }

    /// <summary>Gets the include descendants.</summary>
    public bool IncludeDescendants { get; init; } = true;

    /// <summary>
    /// Matches only direct children of the root, excluding the root itself.
    /// An empty <see cref="RootId"/> matches entries at the catalog root.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ImmediateChildrenOnly { get; init; }

    /// <summary>Null or empty means all <see cref="CatalogItemKind"/> values.</summary>
    public IReadOnlyList<CatalogItemKind>? Types { get; init; }
}
