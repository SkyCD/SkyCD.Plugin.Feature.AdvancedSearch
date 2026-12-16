using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using System;
using System.Globalization;
using Avalonia.Data.Converters;
using SkyCD.UI.Localization;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Views;

public sealed class AdvancedCatalogComparisonConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        DuplicateFilterMode.None => SearchKeys.Text.Get(SearchKeys.AdvancedFindAllFiles),
        DuplicateFilterMode.Duplicates => SearchKeys.Text.Get(SearchKeys.AdvancedFindDuplicates),
        DuplicateFilterMode.Uniques => SearchKeys.Text.Get(SearchKeys.AdvancedFindUniques),
        ComparisonAlgorithm.Sha256 => "SHA-256",
        ComparisonAlgorithm.Crc32 => "CRC32",
        _ => null
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
