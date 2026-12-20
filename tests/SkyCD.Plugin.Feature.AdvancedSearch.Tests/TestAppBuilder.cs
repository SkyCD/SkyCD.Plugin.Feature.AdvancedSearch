using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Themes.Simple;
using SkyCD.Plugin.Feature.AdvancedSearch;
using SkyCD.SDK.Localization;
using SkyCD.UI.Localization;
using SkyCD.UI.Styles;

[assembly: AvaloniaTestApplication(typeof(SkyCD.Plugin.Feature.AdvancedSearch.Tests.TestAppBuilder))]

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
    {
        var catalog = new EmbeddedTranslationCatalog(typeof(AdvancedSearchPlugin).Assembly,
            "SkyCD.Plugin.Feature.AdvancedSearch.Translations.");
        LocalizationService.Current.Register(SearchKeys.Namespace, catalog.GetCatalog);
        return AppBuilder.Configure<TestApplication>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }

    private sealed class TestApplication : Application
    {
        public override void Initialize()
        {
            Styles.Add(new SimpleTheme());
            Styles.Add(new SkyCdComponentStyles());
        }
    }
}
