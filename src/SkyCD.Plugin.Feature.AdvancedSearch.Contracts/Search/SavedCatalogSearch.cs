using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Threading;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Models;
using SkyCD.SDK.Capabilities.Catalog.Exceptions;
using SkyCD.SDK.Properties;
using SkyCD.Plugin.Feature.AdvancedSearch.Exceptions;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Search;

/// <summary>Feature-level contract for reevaluating saved searches against a current catalog snapshot.</summary>
public static class SavedCatalogSearch
{
    /// <summary>Resolves all matching entries, irrespective of the editor's page size.</summary>
    public static IReadOnlyList<AdvancedSearchMatch> Evaluate(IReadOnlyList<CatalogItem> items,
        AdvancedCatalogQuery query, IReadOnlyList<IDetailsColumn>? columns = null, CancellationToken cancellationToken = default) =>
        SortMatches(EvaluateCore(items, query, cancellationToken, columns, ignoreUnsupportedFilters: true), query.SortKey, query.SortDescending);

    internal static IReadOnlyList<AdvancedSearchMatch> SortMatches(
        IReadOnlyList<AdvancedSearchMatch> matches,
        AdvancedFindSortKey sortKey,
        bool descending)
    {
        if (matches.Count == 0)
        {
            return matches;
        }

        IOrderedEnumerable<AdvancedSearchMatch> ordered = sortKey switch
        {
            AdvancedFindSortKey.Name => matches
                .OrderBy(static match => match.Name, StringComparer.OrdinalIgnoreCase),
            AdvancedFindSortKey.Size => matches
                .OrderBy(static match => match.Size),
            AdvancedFindSortKey.Type => matches
                .OrderBy(static match => match.Kind.ToString(), StringComparer.Ordinal),
            AdvancedFindSortKey.Status => matches
                .OrderBy(static match => match.Status is null, Comparer<bool>.Default)
                .ThenBy(static match => match.Status, StringComparer.OrdinalIgnoreCase),
            _ => matches
                .OrderBy(static match => match.FullPath, StringComparer.OrdinalIgnoreCase)
        };

        ordered = ordered
            .ThenBy(static match => match.FullPath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static match => match.Id, StringComparer.Ordinal);
        var sorted = ordered.ToArray();
        if (descending)
        {
            Array.Reverse(sorted);
        }

        return sorted;
    }

    internal static IReadOnlyList<AdvancedSearchMatch> EvaluateCore(
        IReadOnlyList<CatalogItem> records, AdvancedCatalogQuery query, CancellationToken cancellationToken,
        IReadOnlyList<IDetailsColumn>? detailsColumns = null, bool ignoreUnsupportedFilters = false)
    {
        Validate(query);
        var legacyPaths = query.Version == 1 ? BuildLegacyPaths(records, cancellationToken) : null;
        var candidates = GetScopeCandidates(records, query.Scope);
        if (query.DuplicateFilter != DuplicateFilterMode.None)
        {
            candidates = ClassifyByDuplicateStatus(candidates, query, cancellationToken);
        }

        var columnMatches = BuildColumnMatches(candidates, query, detailsColumns ?? [], cancellationToken, ignoreUnsupportedFilters);
        var matches = new List<AdvancedSearchMatch>();
        foreach (var record in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fullPath = legacyPaths?.GetValueOrDefault(record.Id) ?? record.Path ?? record.Name;
            var matchesQuery = MatchesGroup(record, fullPath, query.Root, columnMatches, detailsColumns ?? []);
            if (matchesQuery)
            {
                matches.Add(new AdvancedSearchMatch(record.Id, record.Name, fullPath, record.Size,
                    record.Kind, record.Kind.ToString(), record.Status));
            }
        }

        return matches;
    }

    private static IReadOnlyDictionary<string, string> BuildLegacyPaths(IReadOnlyList<CatalogItem> records, CancellationToken cancellationToken)
    {
        var byId = records.DistinctBy(item => item.Id, StringComparer.Ordinal)
            .ToDictionary(item => item.Id, StringComparer.Ordinal);
        return byId.Values.ToDictionary(item => item.Id, item =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var parts = new Stack<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            CatalogItem? current = item;
            while (current is not null && seen.Add(current.Id))
            {
                if (!string.IsNullOrWhiteSpace(current.Name)) parts.Push(current.Name);
                current = current.ParentId is { } parent && byId.TryGetValue(parent, out var ancestor) ? ancestor : null;
            }
            return string.Join(" / ", parts);
        }, StringComparer.Ordinal);
    }

    private static IReadOnlyList<CatalogItem> GetScopeCandidates(IReadOnlyList<CatalogItem> records, CatalogQueryScope scope)
    {
        IEnumerable<CatalogItem> candidates = records;
        if (scope.RootId is { } rootId)
        {
            if (scope.ImmediateChildrenOnly)
            {
                candidates = records.Where(record => (record.ParentId ?? string.Empty) == rootId);
            }
            else if (!scope.IncludeDescendants)
            {
                candidates = records.Where(record => record.Id == rootId);
            }
            else if (!records.Any(record => record.Id == rootId))
            {
                return [];
            }
            else
            {
                var children = records.ToLookup(record => record.ParentId, StringComparer.Ordinal);
                var included = new HashSet<string>(StringComparer.Ordinal) { rootId };
                var pending = new Stack<string>();
                pending.Push(rootId);
                while (pending.TryPop(out var parentId))
                {
                    foreach (var child in children[parentId])
                    {
                        if (included.Add(child.Id)) pending.Push(child.Id);
                    }
                }
                candidates = records.Where(record => included.Contains(record.Id));
            }
        }
        if (scope.Types is { Count: > 0 } types)
        {
            candidates = candidates.Where(record => types.Contains(record.Kind));
        }
        return candidates.ToArray();
    }

    private static IEnumerable<AdvancedCatalogPredicate> EnumeratePredicates(CatalogQueryGroup group) =>
        group.Predicates.Concat(group.Groups.SelectMany(EnumeratePredicates));

    private static bool MatchesGroup(CatalogItem item, string fullPath, CatalogQueryGroup group,
        IReadOnlyDictionary<AdvancedCatalogPredicate, HashSet<string>> columnMatches, IReadOnlyList<IDetailsColumn> columns)
    {
        if (group.Predicates.Count == 0 && group.Groups.Count == 0) return true;
        return group.Combination == CatalogQueryCombination.All
            ? group.Predicates.All(predicate => Matches(item, fullPath, predicate, columnMatches, columns)) &&
              group.Groups.All(child => MatchesGroup(item, fullPath, child, columnMatches, columns))
            : group.Predicates.Any(predicate => Matches(item, fullPath, predicate, columnMatches, columns)) ||
              group.Groups.Any(child => MatchesGroup(item, fullPath, child, columnMatches, columns));
    }

    private static bool Matches(CatalogItem document, string fullPath, AdvancedCatalogPredicate predicate,
        IReadOnlyDictionary<AdvancedCatalogPredicate, HashSet<string>> columnMatches, IReadOnlyList<IDetailsColumn> columns) => predicate.Field switch
        {
            AdvancedCatalogField.Name => MatchText(StoredText(document.Name), predicate),
            AdvancedCatalogField.FullPath => MatchText(fullPath, predicate),
            AdvancedCatalogField.Extension => MatchText(StoredText(Path.GetExtension(document.Name).TrimStart('.')), predicate),
            AdvancedCatalogField.DocumentType => MatchType(document.Kind, predicate),
            AdvancedCatalogField.SizeBytes => MatchNumber((decimal)document.Size, HasKnownSize(document), predicate, ParseSizeBytes),
            AdvancedCatalogField.Status => MatchText(StoredText(document.Status), predicate),
            AdvancedCatalogField.CustomProperty => MatchCustomProperty(document, predicate),
            AdvancedCatalogField.Metadata => MatchMetadata(document.Properties, predicate),
            AdvancedCatalogField.Contributed => columnMatches[predicate].Contains(document.Id),
            AdvancedCatalogField.QuickFind => predicate.Operator == AdvancedCatalogOperator.Contains &&
                predicate.Value is string text && !string.IsNullOrWhiteSpace(text) && MatchesQuickFind(document, fullPath, text, columns),
            _ => false
        };

    private static IReadOnlyDictionary<AdvancedCatalogPredicate, HashSet<string>> BuildColumnMatches(
        IReadOnlyList<CatalogItem> candidates, AdvancedCatalogQuery query, IReadOnlyList<IDetailsColumn> columns,
        CancellationToken cancellationToken, bool ignoreUnsupportedFilters)
    {
        var byKey = columns.DistinctBy(column => column.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(column => column.Key, StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<AdvancedCatalogPredicate, HashSet<string>>();
        foreach (var predicate in EnumeratePredicates(query.Root).Where(predicate => predicate.Field == AdvancedCatalogField.Contributed).Distinct())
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
                System.Linq.Expressions.Expression<Func<CatalogItem, bool>> filter;
                try
                {
                    filter = column.BuildFilter(comparison, term);
                }
                catch (UnsupportedCatalogComparisonException) when (ignoreUnsupportedFilters)
                {
                    continue;
                }
                foreach (var item in candidates.AsQueryable().Where(item => CheckCancellation(cancellationToken)).Where(filter))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    matches.Add(item.Id);
                }
            }
        }

        return result;
    }

    private static bool MatchesQuickFind(CatalogItem item, string fullPath, string text, IReadOnlyList<IDetailsColumn> columns)
    {
        bool Matches(string? value) => value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;
        if (Matches(fullPath)) return true;
        foreach (var (key, value) in item.Properties)
        {
            if (QuickFindExcludedProperties.Contains(key) || value is not (string or bool or long or double or DateTimeOffset)) continue;
            if (value is string stored && stored.StartsWith("skycd:protected:", StringComparison.Ordinal)) continue;
            if (Matches(value.ToString())) return true;
        }
        return columns.Any(column => Matches(column.GetValue(item)) || Matches(column.Title));
    }

    private static readonly HashSet<string> QuickFindExcludedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        KnownPropertyKeys.FullName, KnownPropertyKeys.RealDirectoryFullName, KnownPropertyKeys.RealDirectoryName,
        KnownPropertyKeys.RootDirectory, KnownPropertyKeys.LiveSourceType
    };

    public static void Validate(AdvancedCatalogQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Version is < 1 or > AdvancedCatalogQuery.CurrentVersion)
        {
            throw new InvalidCatalogSearchQueryException(
                "Unsupported query version '{0}'. Maximum supported version is '{1}'.",
                query.Version,
                AdvancedCatalogQuery.CurrentVersion);
        }

        if (query.Scope is null || !Enum.IsDefined(query.SortKey)
            || query.Scope.Types?.Any(type => !Enum.IsDefined(type)) == true
            || (query.Scope.ImmediateChildrenOnly && query.Scope.RootId != string.Empty
                && string.IsNullOrWhiteSpace(query.Scope.RootId)))
        {
            throw new InvalidCatalogSearchQueryException("Query scope or sort settings are invalid.");
        }

        if (query.Skip < 0)
        {
            throw new InvalidCatalogSearchQueryException("Skip must be zero or positive, but was '{0}'.", query.Skip);
        }

        if (query.Take is < 1 or > 1000)
        {
            throw new InvalidCatalogSearchQueryException(
                "Take must be between 1 and '{0}', but was '{1}'.",
                1000,
                query.Take);
        }

        if (!Enum.IsDefined(query.DuplicateFilter))
        {
            throw new InvalidCatalogSearchQueryException("Duplicate filter mode is invalid.");
        }

        if (!Enum.IsDefined(query.HashAlgorithm))
        {
            throw new InvalidCatalogSearchQueryException("Hash algorithm is invalid.");
        }

        if (query.DuplicateFilter != DuplicateFilterMode.None && query.HashAlgorithm == ComparisonAlgorithm.None)
        {
            throw new InvalidCatalogSearchQueryException(
                "A hash algorithm is required when duplicate filtering is enabled.");
        }

        ValidateGroup(query.Root);
    }

    private static void ValidateGroup(CatalogQueryGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (!Enum.IsDefined(group.Combination) || group.Predicates is null || group.Groups is null)
        {
            throw new InvalidCatalogSearchQueryException("Query group is invalid.");
        }
        foreach (var predicate in group.Predicates)
        {
            if (predicate is null || !Enum.IsDefined(predicate.Field) || !Enum.IsDefined(predicate.Operator))
            {
                throw new InvalidCatalogSearchQueryException("Query predicate is invalid.");
            }
            ValidatePredicate(predicate);
        }

        foreach (var nested in group.Groups)
        {
            ValidateGroup(nested);
        }
    }

    private static void ValidatePredicate(AdvancedCatalogPredicate predicate)
    {
        var needsKey = predicate.Field is AdvancedCatalogField.CustomProperty or AdvancedCatalogField.Metadata
            or AdvancedCatalogField.Contributed;
        if (needsKey && string.IsNullOrWhiteSpace(predicate.Key))
        {
            throw new InvalidCatalogSearchQueryException(
                "Predicate for field '{0}' requires a non-empty key.",
                predicate.Field.ToString());
        }

        if (!needsKey && !string.IsNullOrWhiteSpace(predicate.Key))
        {
            throw new InvalidCatalogSearchQueryException(
                "Predicate for field '{0}' must not specify a key.",
                predicate.Field.ToString());
        }

        if (predicate.Operator is AdvancedCatalogOperator.IsMissing or AdvancedCatalogOperator.IsPresent)
        {
            return;
        }

        if (predicate.Operator == AdvancedCatalogOperator.OneOf)
        {
            if (predicate.Values is null || predicate.Values.Count == 0)
            {
                throw new InvalidCatalogSearchQueryException(
                    "Operator '{0}' requires at least one comparison value.",
                    predicate.Operator.ToString());
            }

            return;
        }

        if (predicate.Value is null)
        {
            throw new InvalidCatalogSearchQueryException(
                "Operator '{0}' requires a comparison value.",
                predicate.Operator.ToString());
        }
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
