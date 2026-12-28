using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Localization.AutomaticTranslation;
using SkyCD.SDK.UI;
using SkyCD.SDK.UI.Toolbars;
using Xunit;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Tests;

public sealed class AdvancedFindToolbarTests
{
    [Fact]
    public void PluginUsesTheSameAdvancedFindCommandForMenuAndToolbar()
    {
        var plugin = new AdvancedSearchPlugin(new Text(), null!, null!, null!);
        var menuItem = Assert.IsAssignableFrom<IUserInterfaceCommand>(Assert.Single(plugin.MenuContributions));
        var toolbar = Assert.Single(((IToolbarCapability)plugin).Toolbars);
        var button = Assert.Single(toolbar.Buttons);

        Assert.Same(menuItem, button);
        Assert.Equal("Edit.Search", menuItem.Location);
        Assert.Equal(button.Title, toolbar.Title);
        Assert.NotEmpty(button.Icon);
        Assert.False(menuItem.ShowIconInMenu);
    }

    private sealed class Text : ITranslationService
    {
        public IReadOnlyList<ConfiguredAutomaticTranslator> ConfiguredAutomaticTranslators => [];

        public Task<string> DoAutomaticTranslatationAsync(string serviceId, string text, string? langFrom, string langTo,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public void RegisterCatalog(EmbeddedTranslationCatalog catalog)
        {
        }
    }
}
