using System.Linq;
using SkyCD.SDK.Models;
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
using SkyCD.SDK.Collections;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Feature.AdvancedSearch;

public sealed class DynamicCollectionsCapability : IMenuPluginCapability, IModalPluginCapability, ICatalogPropertyModelProvider
{
    private const string Manage = "skycd.dynamic-collections.manage";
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
    public IReadOnlyCollection<IPositionedMenuItem> MenuContributions =>
        [new PluginMenuItem(Manage, text.Get("dynamic_collections.manage"), "Tools") { Run = (_, _, token) => OpenModalAsync(new ModalOpenRequest { ModalId = Manage }, token) }];
    public IReadOnlyCollection<IPositionedMenuItem> ContextMenuContributions =>
        [new PluginMenuItem("skycd.dynamic-collections.menu", text.Get("dynamic_collections.collections"))
        {
            Submenus = [new PluginMenuItem(Manage, text.Get("dynamic_collections.manage")) { Run = (_, _, token) => OpenModalAsync(new ModalOpenRequest { ModalId = Manage }, token) }]
        }];

    public Task<ModalOpenResult> OpenModalAsync(ModalOpenRequest request, CancellationToken cancellationToken = default) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            using var catalog = catalogs.Active;
            var store = CreateStore(catalog, catalogs, userInterface);
            await GetManager(services).OpenManagerAsync(store, text.Get("dynamic_collections.manage"), [], null, cancellationToken);
            return new ModalOpenResult { Success = true };
        });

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
