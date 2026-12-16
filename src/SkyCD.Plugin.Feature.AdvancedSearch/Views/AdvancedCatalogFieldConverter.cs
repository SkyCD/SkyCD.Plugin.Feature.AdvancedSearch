using SkyCD.SDK.Capabilities.Catalog.Search;
using System;
using System.Globalization;
using Avalonia.Data.Converters;
using SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;
using SkyCD.UI.Localization;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Views;

public sealed class AdvancedCatalogFieldConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        AdvancedCatalogField.Name or AdvancedFindSortKey.Name => SearchKeys.Text.Get(SearchKeys.Name2),
        AdvancedCatalogField.FullPath or AdvancedFindSortKey.FullPath => SearchKeys.Text.Get(SearchKeys.AdvancedFieldFullPath),
        AdvancedCatalogField.Extension => SearchKeys.Text.Get(SearchKeys.AdvancedFieldExtension),
        AdvancedCatalogField.DocumentType => SearchKeys.Text.Get(SearchKeys.AdvancedFieldDocumentType),
        AdvancedCatalogField.SizeBytes => SearchKeys.Text.Get(SearchKeys.AdvancedFieldSizeBytes),
        AdvancedFindSortKey.Size => SearchKeys.Text.Get(SearchKeys.Size),
        AdvancedFindSortKey.Type => SearchKeys.Text.Get(SearchKeys.Type),
        AdvancedCatalogField.Status or AdvancedFindSortKey.Status => SearchKeys.Text.Get(SearchKeys.Status),
        AdvancedCatalogField.CustomProperty => SearchKeys.Text.Get(SearchKeys.AdvancedFieldCustomProperty),
        AdvancedCatalogField.Metadata => SearchKeys.Text.Get(SearchKeys.AdvancedFieldMetadata),
        AdvancedCatalogField.Location => SearchKeys.Text.Get(SearchKeys.Location),
        AdvancedCatalogField.QuickFind => SearchKeys.Text.Get(SearchKeys.QuickFind),
        AdvancedCatalogField.Contributed => SearchKeys.Text.Get(SearchKeys.AdvancedFilterPluginField),
        _ => value?.ToString()
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
