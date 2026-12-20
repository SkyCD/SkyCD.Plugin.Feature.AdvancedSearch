using System;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Models;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Extensions;
using SkyCD.SDK.Services;
using SkyCD.SDK.Capabilities.Catalog.Exceptions;
using SkyCD.SDK.Properties;
using SkyCD.Plugin.Feature.AdvancedSearch.Exceptions;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Search;

internal sealed class CatalogSearch(ICatalogCollection catalog, IUserInterfaceService userInterface) : ICatalogSearch
{
    public IReadOnlyList<IDetailsColumn> AvailableDetailsColumns => userInterface.AvailableDetailsColumns;

    public Task<bool> SelectItemAsync(string id) => catalog.SelectItemAsync(id);

    public async Task<IReadOnlyList<AdvancedSearchMatch>> SearchAsync(
        AdvancedCatalogQuery query, CancellationToken cancellationToken)
    {
        var columns = AvailableDetailsColumns;
        using var repository = catalog.Active;
        var records = await repository.Items.ToListAsync(cancellationToken).ConfigureAwait(false);
        return await Task.Run(() => Evaluate(records, query, cancellationToken, columns), cancellationToken).ConfigureAwait(false);
    }

    internal static IReadOnlyList<AdvancedSearchMatch> Evaluate(
        IReadOnlyList<CatalogItem> records, AdvancedCatalogQuery query, CancellationToken cancellationToken,
        IReadOnlyList<IDetailsColumn>? detailsColumns = null) =>
        SavedCatalogSearch.EvaluateCore(records, query, cancellationToken, detailsColumns);
}
