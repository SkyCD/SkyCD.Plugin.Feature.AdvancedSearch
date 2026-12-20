using System;
using System.Globalization;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Exceptions;

public sealed class InvalidCatalogSearchQueryException(string template, params object?[] args)
    : InvalidOperationException(string.Format(CultureInfo.InvariantCulture, "Invalid catalog search query: " + template, args));
