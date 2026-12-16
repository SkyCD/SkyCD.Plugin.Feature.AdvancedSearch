using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Capabilities.Modal;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Feature.AdvancedSearch;

public sealed class AdvancedSearchPlugin : IModalPluginCapability
{
    private static readonly EmbeddedTranslationCatalog Catalog = new(
        typeof(AdvancedSearchPlugin).Assembly, "SkyCD.Plugin.Feature.AdvancedSearch.Translations.");

    private const string ModalId = "skycd.advanced-search";
    private readonly ICatalogService catalog;

    public AdvancedSearchPlugin(ITranslationService translations, ICatalogService catalog)
    {
        this.catalog = catalog;
        translations.RegisterCatalog(Catalog);
        Modal = new ModalDescriptor(ModalId, translations.Get(SearchKeys.AdvancedFind), 760, 580);
    }

    public ModalDescriptor Modal { get; }

    public Task<ModalOpenResult> OpenModalAsync(ModalOpenRequest request, CancellationToken cancellationToken = default) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } owner } ||
                await catalog.OpenSearchSessionAsync(cancellationToken) is not { } session)
            {
                return new ModalOpenResult { Success = false, Error = "Advanced Search requires an open desktop catalog." };
            }

            using var model = new AdvancedCatalogFindDialogViewModel(session);
            var window = new AdvancedCatalogFindWindow { DataContext = model };
            using var cancellation = cancellationToken.Register(() =>
                Dispatcher.UIThread.Post(() =>
                {
                    if (window.IsVisible)
                    {
                        window.Close();
                    }
                }));
            await window.ShowDialog(owner);
            return new ModalOpenResult { Success = true };
        });
}
