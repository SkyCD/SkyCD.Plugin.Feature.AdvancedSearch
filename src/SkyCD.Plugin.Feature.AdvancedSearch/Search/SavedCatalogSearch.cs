using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.SDK.UI.Catalog.Columns;
using SkyCD.SDK.Database.Catalog.Items;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Search;

/// <summary>Feature-level contract for reevaluating saved searches against a current catalog snapshot.</summary>
public static class SavedCatalogSearch
{
    /// <summary>Resolves all matching entries, irrespective of the editor's page size.</summary>
    public static IReadOnlyList<AdvancedSearchMatch> Evaluate(IReadOnlyList<CatalogItem> items,
        AdvancedCatalogQuery query, IReadOnlyList<IDetailsColumn>? columns = null, CancellationToken cancellationToken = default) =>
        SortMatches(CatalogSearch.Evaluate(items, query, cancellationToken, columns, ignoreUnsupportedFilters: true), query.SortKey, query.SortDescending);

    internal static IReadOnlyList<AdvancedSearchMatch> SortMatches(
        IReadOnlyList<AdvancedSearchMatch> matches,
        AdvancedFindSortKey sortKey,
        bool descending)
    {
        if (matches.Count == 0)
        {
            return matches;
        }

        IOrderedEnumerable<AdvancedSearchMatch> ordered = sortKey switch
        {
            AdvancedFindSortKey.Name => matches
                .OrderBy(static match => match.Name, StringComparer.OrdinalIgnoreCase),
            AdvancedFindSortKey.Size => matches
                .OrderBy(static match => match.Size),
            AdvancedFindSortKey.Type => matches
                .OrderBy(static match => match.Kind.ToString(), StringComparer.Ordinal),
            AdvancedFindSortKey.Status => matches
                .OrderBy(static match => match.Status is null, Comparer<bool>.Default)
                .ThenBy(static match => match.Status, StringComparer.OrdinalIgnoreCase),
            _ => matches
                .OrderBy(static match => match.FullPath, StringComparer.OrdinalIgnoreCase)
        };

        ordered = ordered
            .ThenBy(static match => match.FullPath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static match => match.Id, StringComparer.Ordinal);
        var sorted = ordered.ToArray();
        if (descending)
        {
            Array.Reverse(sorted);
        }

        return sorted;
    }
}
