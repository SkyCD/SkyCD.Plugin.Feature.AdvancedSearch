using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.SDK.Localization;
using SkyCD.SDK.UI.Menu;

namespace SkyCD.Plugin.Feature.AdvancedSearch.MenuItems;

internal sealed class AdvancedFindMenuAction(ITranslationService translations, Func<CancellationToken, Task> openSearch)
    : IPositionedMenuItem
{
    public string CommandId => "skycd.advanced-find";
    public string Title => translations.Get(SearchKeys.AdvancedFind);
    public string Location => "Edit.Search";
    public int Order => 0;

    public Task ExecuteAsync(ICatalog catalog, IReadOnlyCollection<CatalogItem> selection,
        CancellationToken cancellationToken) => openSearch(cancellationToken);
}
