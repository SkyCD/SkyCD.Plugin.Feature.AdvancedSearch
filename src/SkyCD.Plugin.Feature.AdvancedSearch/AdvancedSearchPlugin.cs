using System;
using System.Collections.Generic;
using SkyCD.SDK.Database.Catalog;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.SDK.UI.Modal;
using SkyCD.SDK.UI.Menu;
using SkyCD.SDK.UI.Toolbars;
using SkyCD.Plugin.Feature.AdvancedSearch.MenuItems;
using SkyCD.SDK.Localization;
using SkyCD.SDK.UI;
using SkyCD.SDK.Plugins;

namespace SkyCD.Plugin.Feature.AdvancedSearch;

public sealed class AdvancedSearchPlugin : IModalPluginCapability, IMenuPluginCapability, IToolbarCapability
{
    private static readonly EmbeddedTranslationCatalog Catalog = new(
        typeof(AdvancedSearchPlugin).Assembly, "SkyCD.Plugin.Feature.AdvancedSearch.Translations.");

    private const string ModalId = "skycd.advanced-search";
    private readonly AdvancedFindCommand command;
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
        command = new AdvancedFindCommand(translations, OpenSearchAsync);
        Toolbars = [new AdvancedSearchToolbar(command)];
        Modal = new ModalDescriptor(ModalId, translations.Get(SearchKeys.AdvancedFind), 760, 580, IsBlocking: false);
    }

    public ModalDescriptor Modal { get; }

    public IReadOnlyCollection<IPositionedMenuItem> MenuContributions =>
        [command];

    public IReadOnlyList<IToolbar> Toolbars { get; }

    private Task OpenSearchAsync(CancellationToken cancellationToken) =>
        Dispatcher.UIThread.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var owner = GetDesktopOwner()
                ?? throw new InvalidOperationException("Advanced Search requires an open desktop catalog.");
            ShowSearchWindow(owner, CancellationToken.None);
        }).GetTask();

    public Task<ModalOpenResult> OpenModalAsync(ModalOpenRequest request, CancellationToken cancellationToken = default) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (GetDesktopOwner() is not { } owner)
            {
                return new ModalOpenResult { Success = false, Error = "Advanced Search requires an open desktop catalog." };
            }

            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = ShowSearchWindow(owner, cancellationToken, () => closed.TrySetResult());
            using var cancellation = cancellationToken.Register(() =>
                Dispatcher.UIThread.Post(() =>
                {
                    if (window.IsVisible)
                    {
                        window.Close();
                    }
                }));
            await closed.Task;
            return new ModalOpenResult { Success = true };
        });

    private static Window? GetDesktopOwner() =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    private AdvancedCatalogFindWindow ShowSearchWindow(Window owner, CancellationToken cancellationToken, Action? onClosed = null)
    {
        var model = new AdvancedCatalogFindDialogViewModel(new CatalogSearch(catalog, userInterface));
        var refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };

        try
        {
            var window = new AdvancedCatalogFindWindow
            {
                DataContext = model,
                SaveQueryAsync = query => DynamicCollectionsCapability.SaveAndOpenAsync(catalog, userInterface,
                    translations, services, query, translations.Get("dynamic_collections.default_search_name"), cancellationToken)
            };
            refresh.Tick += async (_, _) => await model.RefreshResultsAsync();
            window.Closed += (_, _) =>
            {
                refresh.Stop();
                model.Dispose();
                onClosed?.Invoke();
            };
            refresh.Start();
            window.Show(owner);
            return window;
        }
        catch
        {
            refresh.Stop();
            model.Dispose();
            throw;
        }
    }
}
