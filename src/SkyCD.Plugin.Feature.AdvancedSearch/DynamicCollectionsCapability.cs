using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using SkyCD.Plugin.Feature.AdvancedSearch.Collections.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.Collections.Capabilities;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.Menu;
using SkyCD.SDK.Capabilities.Modal;
using SkyCD.SDK.Capabilities.Provisioning;
using SkyCD.SDK.Capabilities.Toolbars;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Feature.AdvancedSearch;

public sealed class DynamicCollectionsCapability : IMenuPluginCapability, IModalPluginCapability, ICatalogPropertyModelProvider, IProvidesToolbar
{
    private const string Manage = "skycd.dynamic-collections.manage";
    private const string SaveSearch = "skycd.dynamic-collections.save-search";
    private readonly ICatalogCollection catalogs;
    private readonly IUserInterfaceService userInterface;
    private readonly ITranslationService text;
    private readonly IPluginServiceContainer services;

    public DynamicCollectionsCapability(ICatalogCollection catalogs, IUserInterfaceService userInterface, ITranslationService text, IPluginServiceContainer services)
    {
        this.catalogs = catalogs;
        this.userInterface = userInterface;
        this.text = text;
        this.services = services;
        text.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(DynamicCollectionsCapability).Assembly, "SkyCD.Plugin.Feature.AdvancedSearch.Translations."));
    }

    public ModalDescriptor Modal => new(Manage, text.Get("dynamic_collections.manage"), 800, 590);
    public IDictionary<string, Type> ItemPropertyModels => new Dictionary<string, Type>();
    public IDictionary<string, Type> CatalogPropertyModels => new Dictionary<string, Type> { [DynamicCollectionStore.PropertyKey] = typeof(DynamicCollectionCatalogData) };
    public IReadOnlyCollection<MenuContribution> MenuContributions =>
    [
        new(Manage, text.Get("dynamic_collections.manage"), "Tools"),
        new(SaveSearch, text.Get("dynamic_collections.save_search"), "Tools", RequiresWritableFormat: true) { CanExecute = context => context.HasCatalogEntries }
    ];
    public IReadOnlyCollection<MenuContribution> ContextMenuContributions =>
    [
        new(Manage, text.Get("dynamic_collections.manage"), text.Get("dynamic_collections.collections")),
        new(SaveSearch, text.Get("dynamic_collections.save_search"), text.Get("dynamic_collections.collections"), RequiresWritableFormat: true)
    ];
    public IReadOnlyList<ToolbarContribution> Toolbars =>
        [new("skycd.dynamic-collections", text.Get("dynamic_collections.manage"), 66, [new(SaveSearch, "ToolbarIcon.SaveSearchAsCollection")])];

    public Task<ModalOpenResult> OpenModalAsync(ModalOpenRequest request, CancellationToken cancellationToken = default) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            using var catalog = catalogs.Active;
            var store = CreateStore(catalog, catalogs, userInterface);
            await GetManager(services).OpenManagerAsync(store, text.Get("dynamic_collections.manage"), [], null, cancellationToken);
            return new ModalOpenResult { Success = true };
        });

    public async Task ExecuteMenuCommandAsync(string commandId, MenuCommandContext context, CancellationToken cancellationToken = default)
    {
        if (commandId == Manage)
        {
            await OpenModalAsync(new ModalOpenRequest { ModalId = Manage }, cancellationToken);
            return;
        }
        var query = QuickFindContext.Read(context.Properties);
        if (query is null)
        {
            if (context.HostApi is { } hostApi) await hostApi.NotifyAsync(text.Get("dynamic_collections.no_search"), cancellationToken);
            return;
        }
        await SaveAndOpenAsync(catalogs, userInterface, text, services, query,
            text.Format("dynamic_collections.search_name", context.Properties!["QuickFindQuery"]), cancellationToken);
    }

    internal static async Task SaveAndOpenAsync(ICatalogCollection catalogs, IUserInterfaceService userInterface,
        ITranslationService text, IPluginServiceContainer services, AdvancedCatalogQuery query, string name, CancellationToken token)
    {
        using var catalog = catalogs.Active;
        var store = CreateStore(catalog, catalogs, userInterface);
        var created = await store.FindOrCreateSearchAsync(name, query, token);
        await GetManager(services).OpenManagerAsync(store, text.Get("dynamic_collections.manage"), [], created.Id, token);
    }

    private static DynamicCollectionStore CreateStore(SkyCD.SDK.Models.ICatalog catalog, ICatalogCollection catalogs, IUserInterfaceService userInterface) =>
        new(catalog, new SavedCatalogSearchCapability(catalogs, userInterface), () => userInterface.AvailableDetailsColumns);

    private static ICollectionManagementCapability GetManager(IPluginServiceContainer services) => services.GetService<ICollectionManagementCapability>()
        ?? throw new InvalidOperationException("The Collections plugin is unavailable.");
}
