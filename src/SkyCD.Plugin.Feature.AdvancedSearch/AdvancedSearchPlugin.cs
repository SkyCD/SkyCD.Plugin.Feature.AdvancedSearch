using System;
using SkyCD.SDK.Collections;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.SDK.Capabilities.Modal;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Services;
using SkyCD.SDK.Capabilities.Provisioning;

namespace SkyCD.Plugin.Feature.AdvancedSearch;

public sealed class AdvancedSearchPlugin : IModalPluginCapability
{
    private static readonly EmbeddedTranslationCatalog Catalog = new(
        typeof(AdvancedSearchPlugin).Assembly, "SkyCD.Plugin.Feature.AdvancedSearch.Translations.");

    private const string ModalId = "skycd.advanced-search";
    private readonly ICatalogCollection catalog;
    private readonly IUserInterfaceService userInterface;
    private readonly ITranslationService translations;
    private readonly IPluginServiceContainer services;

    public AdvancedSearchPlugin(ITranslationService translations, ICatalogCollection catalog, IUserInterfaceService userInterface, IPluginServiceContainer services)
    {
        this.catalog = catalog;
        this.userInterface = userInterface;
        this.translations = translations;
        this.services = services;
        translations.RegisterCatalog(Catalog);
        Modal = new ModalDescriptor(ModalId, translations.Get(SearchKeys.AdvancedFind), 760, 580, IsBlocking: false);
    }

    public ModalDescriptor Modal { get; }

    public Task<ModalOpenResult> OpenModalAsync(ModalOpenRequest request, CancellationToken cancellationToken = default) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } owner })
            {
                return new ModalOpenResult { Success = false, Error = "Advanced Search requires an open desktop catalog." };
            }

            using var model = new AdvancedCatalogFindDialogViewModel(new CatalogSearch(catalog, userInterface));
            var window = new AdvancedCatalogFindWindow
            {
                DataContext = model,
                SaveQueryAsync = query => DynamicCollectionsCapability.SaveAndOpenAsync(catalog, userInterface,
                    translations, services, query, translations.Get("dynamic_collections.default_search_name"), cancellationToken)
            };
            using var cancellation = cancellationToken.Register(() =>
                Dispatcher.UIThread.Post(() =>
                {
                    if (window.IsVisible)
                    {
                        window.Close();
                    }
                }));
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            refresh.Tick += async (_, _) => await model.RefreshResultsAsync();
            window.Closed += (_, _) =>
            {
                refresh.Stop();
                closed.TrySetResult();
            };
            window.Show(owner);
            refresh.Start();
            await closed.Task;
            return new ModalOpenResult { Success = true };
        });
}
