using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.UI;
using SkyCD.Plugin.Feature.AdvancedSearch.Capabilities;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.SDK.UI.Catalog.Columns;
using SkyCD.SDK.Database.Catalog.Items;

namespace SkyCD.Plugin.Feature.AdvancedSearch;

public sealed class SavedCatalogSearchCapability(ICatalogCollection catalogs, IUserInterfaceService userInterface) : ISavedCatalogSearchCapability
{
    public Task<AdvancedCatalogQuery?> EditQueryAsync(AdvancedCatalogQuery? initialQuery, CancellationToken cancellationToken) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop ||
                (desktop.Windows.FirstOrDefault(window => window.IsActive) ?? desktop.MainWindow) is not { } owner)
            {
                return null;
            }
            using var model = new AdvancedCatalogFindDialogViewModel(new CatalogSearch(catalogs, userInterface));
            model.InitializeQueryEditor(initialQuery);
            var window = new AdvancedCatalogFindWindow { DataContext = model };
            using var cancellation = cancellationToken.Register(() => Dispatcher.UIThread.Post(window.Close));
            return await window.ShowDialog<AdvancedCatalogQuery?>(owner);
        });

    public IReadOnlyList<AdvancedSearchMatch> Evaluate(IReadOnlyList<CatalogItem> items,
        AdvancedCatalogQuery query, IReadOnlyList<IDetailsColumn> columns, CancellationToken cancellationToken) =>
        SavedCatalogSearch.Evaluate(items, query, columns, cancellationToken);
}
