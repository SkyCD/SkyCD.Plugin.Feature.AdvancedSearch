using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Capabilities.Catalog.Search;
using SkyCD.SDK.Capabilities.Modal;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Feature.AdvancedSearch;

public sealed class AdvancedSearchPlugin : IModalPluginCapability
{
    private static readonly EmbeddedTranslationCatalog Catalog = new(
        typeof(AdvancedSearchPlugin).Assembly, "SkyCD.Plugin.Feature.AdvancedSearch.Translations.");

    public AdvancedSearchPlugin(ITranslationService translations)
    {
        translations.RegisterCatalog(Catalog);
        Modal = new ModalDescriptor(IAdvancedSearchSession.ModalId, translations.Get(SearchKeys.AdvancedFind),
            760, 580, InputContract: new ModalPayloadContract(IAdvancedSearchSession.ModalId, true));
    }

    public ModalDescriptor Modal { get; }

    public Task<ModalOpenResult> OpenModalAsync(ModalOpenRequest request, CancellationToken cancellationToken = default) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (request.Input?.Value is not IAdvancedSearchSession session ||
                Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } owner })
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
