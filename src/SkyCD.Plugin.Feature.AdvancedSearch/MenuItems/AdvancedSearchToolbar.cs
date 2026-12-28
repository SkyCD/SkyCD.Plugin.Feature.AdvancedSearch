using System.Collections.Generic;
using SkyCD.SDK.UI.Toolbars;

namespace SkyCD.Plugin.Feature.AdvancedSearch.MenuItems;

internal sealed class AdvancedSearchToolbar(AdvancedFindCommand command) : IToolbar
{
    public string Id => "skycd.advanced-search";
    public int Order => 0;
    public string Title => command.Title;
    public IReadOnlyList<IToolbarButton> Buttons { get; } = [command];
}
