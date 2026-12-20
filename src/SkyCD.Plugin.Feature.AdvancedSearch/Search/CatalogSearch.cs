using System;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Models;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Extensions;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Search;

internal sealed class CatalogSearch(ICatalogCollection catalog, IUserInterfaceService userInterface) : ICatalogSearch
{
    public IReadOnlyList<IDetailsColumn> AvailableDetailsColumns => userInterface.AvailableDetailsColumns;

    public Task<bool> SelectItemAsync(string id) => catalog.SelectItemAsync(id);

    public async Task<IReadOnlyList<AdvancedSearchMatch>> SearchAsync(
        AdvancedCatalogQuery query, CancellationToken cancellationToken)
    {
        var columns = AvailableDetailsColumns;
        using var repository = catalog.Active;
        var records = await repository.Items.ToListAsync(cancellationToken).ConfigureAwait(false);
        return await Task.Run(() => Evaluate(records, query, cancellationToken, columns), cancellationToken).ConfigureAwait(false);
    }

    internal static IReadOnlyList<AdvancedSearchMatch> Evaluate(
        IReadOnlyList<CatalogItem> records, AdvancedCatalogQuery query, CancellationToken cancellationToken,
        IReadOnlyList<IDetailsColumn>? detailsColumns = null)
    {
        var candidates = query.Kind is { } kind
            ? records.Where(record => record.Kind == kind).ToArray()
            : records;
        if (query.DuplicateFilter != DuplicateFilterMode.None)
        {
            candidates = ClassifyByDuplicateStatus(candidates, query, cancellationToken);
        }

        var columnMatches = BuildColumnMatches(candidates, query, detailsColumns ?? [], cancellationToken);
        var matches = new List<AdvancedSearchMatch>();
        foreach (var record in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matchesQuery = query.Combination == CatalogQueryCombination.All
                ? query.Predicates.All(predicate => Matches(record, predicate, columnMatches))
                : query.Predicates.Count == 0 || query.Predicates.Any(predicate => Matches(record, predicate, columnMatches));
            if (matchesQuery)
            {
                matches.Add(new AdvancedSearchMatch(record.Id, record.Name, record.Path ?? record.Name, record.Size,
                    record.Kind, record.Kind.ToString(), record.Status));
            }
        }

        return matches;
    }

    private static bool Matches(CatalogItem document, AdvancedCatalogPredicate predicate,
        IReadOnlyDictionary<AdvancedCatalogPredicate, HashSet<string>> columnMatches) => predicate.Field switch
        {
            AdvancedCatalogField.Name => MatchText(StoredText(document.Name), predicate),
            AdvancedCatalogField.FullPath => MatchText(document.Path ?? document.Name, predicate),
            AdvancedCatalogField.Extension => MatchText(StoredText(Path.GetExtension(document.Name).TrimStart('.')), predicate),
            AdvancedCatalogField.DocumentType => MatchType(document.Kind, predicate),
            AdvancedCatalogField.SizeBytes => MatchNumber((decimal)document.Size, HasKnownSize(document), predicate, ParseSizeBytes),
            AdvancedCatalogField.Status => MatchText(StoredText(document.Status), predicate),
            AdvancedCatalogField.CustomProperty => MatchCustomProperty(document, predicate),
            AdvancedCatalogField.Metadata => MatchMetadata(document.Properties, predicate),
            AdvancedCatalogField.Contributed => columnMatches[predicate].Contains(document.Id),
            _ => false
        };

    private static IReadOnlyDictionary<AdvancedCatalogPredicate, HashSet<string>> BuildColumnMatches(
        IReadOnlyList<CatalogItem> candidates, AdvancedCatalogQuery query, IReadOnlyList<IDetailsColumn> columns,
        CancellationToken cancellationToken)
    {
        var byKey = columns.DistinctBy(column => column.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(column => column.Key, StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<AdvancedCatalogPredicate, HashSet<string>>();
        foreach (var predicate in query.Predicates.Where(predicate => predicate.Field == AdvancedCatalogField.Contributed).Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matches = new HashSet<string>(StringComparer.Ordinal);
            result.Add(predicate, matches);
            if (predicate.Key is null || !byKey.TryGetValue(predicate.Key, out var column))
            {
                if (predicate.Operator == AdvancedCatalogOperator.IsMissing)
                {
                    matches.UnionWith(candidates.Select(item => item.Id));
                }

                continue;
            }

            var comparison = predicate.Operator == AdvancedCatalogOperator.OneOf
                ? CatalogComparisonMethod.Equals
                : Enum.Parse<CatalogComparisonMethod>(predicate.Operator.ToString());
            var terms = predicate.Operator == AdvancedCatalogOperator.OneOf
                ? (predicate.Values ?? []).OfType<string>()
                : new[] { Convert.ToString(predicate.Value, CultureInfo.InvariantCulture) ?? string.Empty };
            foreach (var term in terms)
            {
                var filter = column.BuildFilter(comparison, term);
                foreach (var item in candidates.AsQueryable().Where(item => CheckCancellation(cancellationToken)).Where(filter))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    matches.Add(item.Id);
                }
            }
        }

        return result;
    }

    private static bool CheckCancellation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return true;
    }

    private static bool HasKnownSize(CatalogItem document) =>
        !document.Properties.TryGetValue("SizeKnown", out var value) ||
        !bool.TryParse(value?.ToString(), out var known) || known;

    private static bool MatchCustomProperty(CatalogItem document, AdvancedCatalogPredicate predicate)
    {
        // A missing key and an empty (or all-missing) value are equivalent here:
        // persistence layers may drop empty collections, so both count as missing
        // and both satisfy NotEquals.
        if (!document.Properties.TryGetValue(predicate.Key!, out var raw) || IsMissingValue(raw))
        {
            return predicate.Operator is AdvancedCatalogOperator.IsMissing or AdvancedCatalogOperator.NotEquals;
        }

        return MatchStoredValue(raw, unit: null, predicate);
    }

    private static bool MatchMetadata(IReadOnlyDictionary<string, object?> metadata, AdvancedCatalogPredicate predicate)
    {
        object? raw = null;
        var found = false;
        foreach (var pair in metadata)
        {
            if (string.Equals(pair.Key, predicate.Key, StringComparison.OrdinalIgnoreCase))
            {
                raw = pair.Value;
                found = true;
                break;
            }
        }

        if (!found)
        {
            return predicate.Operator == AdvancedCatalogOperator.IsMissing;
        }

        return MatchStoredValue(raw, unit: ExtractUnit(raw), predicate);
    }

    private static bool MatchStoredValue(object? raw, string? unit, AdvancedCatalogPredicate predicate)
    {
        if (raw is System.Collections.IEnumerable sequence && raw is not string)
        {
            return MatchSequence(sequence, unit, predicate);
        }

        if (IsMissingValue(raw))
        {
            return predicate.Operator == AdvancedCatalogOperator.IsMissing;
        }

        if (predicate.Operator == AdvancedCatalogOperator.IsMissing)
        {
            return false;
        }

        if (predicate.Operator == AdvancedCatalogOperator.IsPresent)
        {
            return true;
        }

        // Custom property text retains its literal spelling for text and equality operators.
        // Explicit ordering operators still support numeric and date values stored as strings.
        if (predicate.Field == AdvancedCatalogField.CustomProperty && raw is string text &&
            predicate.Operator is AdvancedCatalogOperator.Contains or AdvancedCatalogOperator.Equals
                or AdvancedCatalogOperator.NotEquals or AdvancedCatalogOperator.StartsWith
                or AdvancedCatalogOperator.EndsWith or AdvancedCatalogOperator.OneOf)
        {
            return MatchText(text, predicate);
        }

        if (TryGetInstant(raw, out var instant))
        {
            return MatchInstant(instant, unit, predicate);
        }

        if (TryGetNumber(raw, out var number))
        {
            return MatchNumber(number, hasValue: true, predicate, value => GetComparisonNumber(value, unit));
        }

        return MatchText(Convert.ToString(raw, CultureInfo.InvariantCulture), predicate);
    }

    /// <summary>
    /// Matches multi-value properties (such as the tag id list): an empty or
    /// all-missing sequence counts as missing, and also as not equal to any
    /// value. Otherwise any present item may satisfy the predicate, while
    /// NotEquals holds when no present item is equal.
    /// </summary>
    private static bool MatchSequence(System.Collections.IEnumerable sequence, string? unit, AdvancedCatalogPredicate predicate)
    {
        var items = new List<object?>();
        foreach (var item in sequence)
        {
            items.Add(item);
        }

        if (items.All(IsMissingValue))
        {
            return predicate.Operator is AdvancedCatalogOperator.IsMissing or AdvancedCatalogOperator.NotEquals;
        }

        if (predicate.Operator == AdvancedCatalogOperator.IsMissing)
        {
            return false;
        }

        if (predicate.Operator == AdvancedCatalogOperator.IsPresent)
        {
            return true;
        }

        if (predicate.Operator == AdvancedCatalogOperator.NotEquals)
        {
            return !items.Any(item => !IsMissingValue(item) &&
                MatchStoredValue(item, ExtractUnit(item) ?? unit, predicate with { Operator = AdvancedCatalogOperator.Equals }));
        }

        return items.Any(item => !IsMissingValue(item) &&
            MatchStoredValue(item, ExtractUnit(item) ?? unit, predicate));
    }

    private static bool MatchType(CatalogItemKind type, AdvancedCatalogPredicate predicate)
    {
        var stored = type.ToString();
        return predicate.Operator switch
        {
            AdvancedCatalogOperator.IsMissing => false,
            AdvancedCatalogOperator.IsPresent => true,
            _ => MatchText(stored, predicate)
        };
    }

    private static bool MatchText(string? stored, AdvancedCatalogPredicate predicate)
    {
        if (IsMissingValue(stored))
        {
            return predicate.Operator == AdvancedCatalogOperator.IsMissing;
        }

        var value = stored ?? string.Empty;
        switch (predicate.Operator)
        {
            case AdvancedCatalogOperator.IsMissing:
                return false;
            case AdvancedCatalogOperator.IsPresent:
                return true;
            case AdvancedCatalogOperator.Contains:
                return predicate.Value is string text && value.Contains(text, StringComparison.OrdinalIgnoreCase);
            case AdvancedCatalogOperator.Equals:
                return predicate.Value is string equals &&
                    string.Equals(value, equals, StringComparison.OrdinalIgnoreCase);
            case AdvancedCatalogOperator.NotEquals:
                return predicate.Value is string notEquals &&
                    !string.Equals(value, notEquals, StringComparison.OrdinalIgnoreCase);
            case AdvancedCatalogOperator.StartsWith:
                return predicate.Value is string prefix && value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
            case AdvancedCatalogOperator.EndsWith:
                return predicate.Value is string suffix && value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
            case AdvancedCatalogOperator.OneOf:
                return predicate.Values is not null &&
                    predicate.Values.OfType<string>().Any(option =>
                        string.Equals(value, option, StringComparison.OrdinalIgnoreCase));
            case AdvancedCatalogOperator.GreaterThan:
            case AdvancedCatalogOperator.GreaterThanOrEqual:
            case AdvancedCatalogOperator.LessThan:
            case AdvancedCatalogOperator.LessThanOrEqual:
                if (TryGetNumber(value, out var left) && TryGetNumber(predicate.Value, out var right))
                {
                    return CompareNumbers(left, right, predicate.Operator);
                }

                return false;
            default:
                return false;
        }
    }

    private static bool MatchNumber<T>(T stored, bool hasValue, AdvancedCatalogPredicate predicate,
        Func<object?, T?> normalize) where T : struct, INumber<T>
    {
        if (!hasValue)
        {
            return predicate.Operator == AdvancedCatalogOperator.IsMissing;
        }

        if (predicate.Operator == AdvancedCatalogOperator.IsMissing)
        {
            return false;
        }

        if (predicate.Operator == AdvancedCatalogOperator.IsPresent)
        {
            return true;
        }

        if (predicate.Operator == AdvancedCatalogOperator.OneOf)
        {
            return predicate.Values is not null &&
                predicate.Values.Any(option => normalize(option) is { } candidate &&
                    stored.Equals(candidate));
        }

        // Substring operators compare the stored number's invariant text with the needle as typed,
        // so a fragment such as "." or "2." must not need to parse as a number on its own.
        if (predicate.Operator is AdvancedCatalogOperator.Contains
            or AdvancedCatalogOperator.StartsWith or AdvancedCatalogOperator.EndsWith)
        {
            var text = stored.ToString(null, CultureInfo.InvariantCulture);
            var needle = Convert.ToString(predicate.Value, CultureInfo.InvariantCulture) ?? string.Empty;
            return predicate.Operator switch
            {
                AdvancedCatalogOperator.Contains => text.Contains(needle, StringComparison.OrdinalIgnoreCase),
                AdvancedCatalogOperator.StartsWith => text.StartsWith(needle, StringComparison.OrdinalIgnoreCase),
                _ => text.EndsWith(needle, StringComparison.OrdinalIgnoreCase)
            };
        }

        var normalized = normalize(predicate.Value);
        if (normalized is null)
        {
            return false;
        }

        return predicate.Operator switch
        {
            AdvancedCatalogOperator.Equals => stored.Equals(normalized.Value),
            AdvancedCatalogOperator.NotEquals => !stored.Equals(normalized.Value),
            AdvancedCatalogOperator.GreaterThan => stored > normalized.Value,
            AdvancedCatalogOperator.GreaterThanOrEqual => stored >= normalized.Value,
            AdvancedCatalogOperator.LessThan => stored < normalized.Value,
            AdvancedCatalogOperator.LessThanOrEqual => stored <= normalized.Value,
            _ => false
        };
    }

    private static double? GetComparisonNumber(object? raw, string? unit) =>
        TryGetNumber(raw, out var number) ? ConvertUnits(number, ExtractUnit(raw), unit) : null;

    internal static decimal? ParseSizeBytes(object? raw)
    {
        var text = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (ParseScaledSize(text, 1) is { } bytes)
        {
            return bytes;
        }

        var unitStart = text.Length;
        while (unitStart > 0 && char.IsAsciiLetter(text[unitStart - 1]))
        {
            unitStart--;
        }

        return unitStart < text.Length && TryByteScale(text[unitStart..]) is { } scale
            ? ParseScaledSize(text[..unitStart], scale)
            : null;
    }

    private static decimal? ParseScaledSize(string text, long scale)
    {
        if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number != 0)
        {
            try
            {
                return number * scale;
            }
            catch (OverflowException)
            {
                // Check the wider floating-point range below.
            }
        }

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var approximate))
        {
            return null;
        }

        // Values outside decimal's range still compare unambiguously to any Int64 size.
        var bytes = approximate * scale;
        if (!double.IsFinite(bytes))
        {
            return null;
        }

        if (bytes == 0)
        {
            return 0;
        }

        if (number == 0 && Math.Abs(bytes) < 1)
        {
            // Preserve the ordering of a nonzero threshold that rounds to zero in decimal.
            return bytes > 0 ? 0.0000000000000000000000000001m : -0.0000000000000000000000000001m;
        }

        return bytes > 0 ? decimal.MaxValue : decimal.MinValue;
    }

    private static bool MatchInstant(DateTimeOffset instant, string? unit, AdvancedCatalogPredicate predicate)
    {
        if (!string.IsNullOrWhiteSpace(unit))
        {
            return false;
        }

        if (predicate.Operator == AdvancedCatalogOperator.IsPresent)
        {
            return true;
        }

        if (predicate.Operator == AdvancedCatalogOperator.OneOf)
        {
            return predicate.Values is not null &&
                predicate.Values.Any(option => TryGetInstant(option, out var candidate) &&
                    instant.UtcDateTime.Equals(candidate.UtcDateTime));
        }

        if (!TryGetInstant(predicate.Value, out var comparison))
        {
            return predicate.Operator == AdvancedCatalogOperator.NotEquals && predicate.Value is string;
        }

        var left = instant.UtcDateTime;
        var right = comparison.UtcDateTime;
        return predicate.Operator switch
        {
            AdvancedCatalogOperator.Equals => left.Equals(right),
            AdvancedCatalogOperator.NotEquals => !left.Equals(right),
            AdvancedCatalogOperator.GreaterThan => left > right,
            AdvancedCatalogOperator.GreaterThanOrEqual => left >= right,
            AdvancedCatalogOperator.LessThan => left < right,
            AdvancedCatalogOperator.LessThanOrEqual => left <= right,
            _ => false
        };
    }

    private static bool CompareNumbers(double left, double right, AdvancedCatalogOperator op) => op switch
    {
        AdvancedCatalogOperator.GreaterThan => left > right,
        AdvancedCatalogOperator.GreaterThanOrEqual => left >= right,
        AdvancedCatalogOperator.LessThan => left < right,
        AdvancedCatalogOperator.LessThanOrEqual => left <= right,
        AdvancedCatalogOperator.Equals => left.Equals(right),
        AdvancedCatalogOperator.NotEquals => !left.Equals(right),
        _ => false
    };

    private static bool IsMissingValue(object? raw) => raw is null ||
        (raw is string text && string.IsNullOrWhiteSpace(text));

    private static string? StoredText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static bool TryGetNumber(object? raw, out double number)
    {
        switch (raw)
        {
            case null:
                number = 0;
                return false;
            case double d when double.IsFinite(d):
                number = d;
                return true;
            case float f when float.IsFinite(f):
                number = f;
                return true;
            case long l:
                number = l;
                return true;
            case int i:
                number = i;
                return true;
            case bool:
                number = 0;
                return false;
            case DateTime:
            case DateTimeOffset:
                number = 0;
                return false;
            default:
                return double.TryParse(
                    Convert.ToString(raw, CultureInfo.InvariantCulture),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out number);
        }
    }

    private static bool TryGetInstant(object? raw, out DateTimeOffset instant)
    {
        switch (raw)
        {
            case DateTimeOffset offset:
                instant = offset;
                return true;
            case DateTime dateTime:
                instant = new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc));
                return true;
            case string text when DateTimeOffset.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed):
                instant = parsed;
                return true;
            default:
                instant = default;
                return false;
        }
    }

    private static string? ExtractUnit(object? raw)
    {
        var text = raw as string;
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var parts = text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 ? parts[1] : null;
    }

    private static double? ConvertUnits(double value, string? fromUnit, string? toUnit)
    {
        if (string.Equals(fromUnit, toUnit, StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        if (TryByteScale(fromUnit) is { } from && TryByteScale(toUnit) is { } to)
        {
            return value * from / to;
        }

        return null;
    }

    private static long? TryByteScale(string? unit) => unit?.Trim().ToUpperInvariant() switch
    {
        null or "" or "B" => 1,
        "KB" => (1L << 10),
        "MB" => (1L << 20),
        "GB" => (1L << 30),
        "TB" => (1L << 40),
        _ => null
    };

    private static IReadOnlyList<CatalogItem> ClassifyByDuplicateStatus(
        IReadOnlyList<CatalogItem> candidates,
        AdvancedCatalogQuery query,
        CancellationToken cancellationToken)
    {
        var groups = new Dictionary<(long Size, string Hash), List<CatalogItem>>(
            EqualityComparer<(long, string)>.Default);

        foreach (var document in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (document.Kind != CatalogItemKind.File || !HasKnownSize(document))
            {
                continue;
            }

            var hash = TryNormalizeHash(document, query.HashAlgorithm);
            if (hash is null)
            {
                continue;
            }

            var key = (document.Size, hash);
            if (!groups.TryGetValue(key, out var list))
            {
                list = [];
                groups[key] = list;
            }

            list.Add(document);
        }

        var resultIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in groups.Values)
        {
            if (query.DuplicateFilter == DuplicateFilterMode.Duplicates && group.Count >= 2)
            {
                foreach (var doc in group)
                {
                    resultIds.Add(doc.Id);
                }
            }
            else if (query.DuplicateFilter == DuplicateFilterMode.Uniques && group.Count == 1)
            {
                resultIds.Add(group[0].Id);
            }
        }

        return candidates.Where(doc => resultIds.Contains(doc.Id)).ToArray();
    }

    /// <summary>
    /// Attempts to extract and normalize a hash value for the given document using the
    /// specified algorithm. Returns null if the hash is missing, invalid, or ambiguous.
    /// </summary>
    private static string? TryNormalizeHash(
        CatalogItem document,
        ComparisonAlgorithm algorithm)
    {
        return algorithm switch
        {
            ComparisonAlgorithm.Sha256 => TryNormalizeSha256(document),
            ComparisonAlgorithm.Crc32 => TryNormalizeCrc32(document),
            _ => null
        };
    }

    private static string? TryNormalizeSha256(
        CatalogItem document)
    {
        var raw = LookupHashValue(document, "sha256");
        if (raw is not string text)
        {
            return null;
        }

        var trimmed = text.Trim();
        if (trimmed.Length != 64)
        {
            return null;
        }

        foreach (var c in trimmed)
        {
            if (!Uri.IsHexDigit(c))
            {
                return null;
            }
        }

        return trimmed.ToLowerInvariant();
    }

    private static string? TryNormalizeCrc32(
        CatalogItem document)
    {
        var raw = LookupHashValue(document, "crc32");
        if (raw is null)
        {
            return null;
        }

        if (raw is uint u)
        {
            return u.ToString("x8", CultureInfo.InvariantCulture);
        }

        if (raw is int or long)
        {
            var num = Convert.ToInt64(raw, CultureInfo.InvariantCulture);
            return num is >= 0 and <= uint.MaxValue
                ? ((uint)num).ToString("x8", CultureInfo.InvariantCulture)
                : null;
        }

        if (raw is not string text)
        {
            return null;
        }

        var trimmed = text.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        // Handle "0x" prefixed hex.
        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && trimmed.Length > 2)
        {
            var hexPart = trimmed[2..];
            if (hexPart.Length <= 8
                && uint.TryParse(hexPart, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hexVal))
            {
                return hexVal.ToString("x8", CultureInfo.InvariantCulture);
            }

            return null;
        }

        // Exactly 8 hex chars: hex if contains a-f, ambiguous if all digits.
        if (trimmed.Length == 8 && IsAllHexDigits(trimmed))
        {
            if (ContainsAlphaHexDigit(trimmed))
            {
                return trimmed.ToLowerInvariant();
            }

            // All digits 0-9, exactly 8 chars → ambiguous → exclude.
            return null;
        }

        // All digits, not 8 chars → decimal.
        if (IsAllDigits(trimmed) && trimmed.Length != 8
            && uint.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var decimalVal))
        {
            return decimalVal.ToString("x8", CultureInfo.InvariantCulture);
        }

        return null;
    }

    /// <summary>
    /// Looks up a hash value from metadata (plugin-provided) or catalog properties.
    /// Uses case-insensitive key matching for property lookups.
    /// </summary>
    private static object? LookupHashValue(
        CatalogItem document,
        string key)
    {
        if (TryGetValueIgnoreCase(document.Properties, key, out var propVal))
        {
            return propVal;
        }

        return null;
    }

    private static bool TryGetValueIgnoreCase(
        IReadOnlyDictionary<string, object?> dict,
        string key,
        out object? value)
    {
        foreach (var kvp in dict)
        {
            if (string.Equals(kvp.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                value = kvp.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    private static bool IsAllHexDigits(string text)
    {
        foreach (var c in text)
        {
            if (!Uri.IsHexDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ContainsAlphaHexDigit(string text)
    {
        foreach (var c in text)
        {
            if ((c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAllDigits(string text)
    {
        foreach (var c in text)
        {
            if (c < '0' || c > '9')
            {
                return false;
            }
        }

        return true;
    }
}
