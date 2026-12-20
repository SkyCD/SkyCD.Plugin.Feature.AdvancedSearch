using SkyCD.Plugin.Feature.AdvancedSearch.Models;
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
        SkyCD.SDK.Capabilities.Catalog.IDetailsColumn column => column.Title,
        AdvancedCatalogField.QuickFind => SearchKeys.Text.Get(SearchKeys.QuickFindField),
        AdvancedCatalogField.Metadata => SearchKeys.Text.Get(SearchKeys.AdvancedFieldMetadata),
        _ => value?.ToString()
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
