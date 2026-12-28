using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.SDK.Localization;
using SkyCD.SDK.UI;

namespace SkyCD.Plugin.Feature.AdvancedSearch.MenuItems;

internal sealed class AdvancedFindCommand(ITranslationService translations, Func<CancellationToken, Task> openSearch)
    : IUserInterfaceCommand
{
    private static readonly byte[] Artwork = Encoding.UTF8.GetBytes(
        """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24">
          <path fill="none" stroke="#262626" stroke-linecap="round" stroke-linejoin="round" stroke-width="2"
                d="M4 13l13-8 3 5-13 8zM15 14l-3 7m3-7 4 7m-2-16 2-1 4 6-3 1"/>
        </svg>
        """);

    public string CommandId => "skycd.advanced-find";
    public string Title => translations.Get(SearchKeys.AdvancedFind);
    public byte[] Icon => Artwork;
    public string Location => "Edit.Search";
    public int Order => 0;

    public Task ExecuteAsync(ICatalog catalog, IReadOnlyCollection<CatalogItem> selection,
        CancellationToken cancellationToken) => openSearch(cancellationToken);
}
