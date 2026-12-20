using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.Plugin.Feature.AdvancedSearch.Exceptions;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

/// <summary>Reads and writes the persisted versioned catalog search query format.</summary>
public static class CatalogSearchQueryJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Serializes a catalog query using the shared persisted representation.</summary>
    public static string Serialize(AdvancedCatalogQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        SavedCatalogSearch.Validate(query);
        return JsonSerializer.Serialize(query, Options);
    }

    /// <summary>Deserializes a supported version, retaining the types of predicate values.</summary>
    /// <exception cref="JsonException">The query has an invalid or unsupported persisted representation.</exception>
    public static AdvancedCatalogQuery Deserialize(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var version) ||
            version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || !root.TryGetProperty("root", out _) ||
            !root.TryGetProperty("scope", out _))
        {
            throw new JsonException("The persisted catalog query is missing required fields.");
        }

        VerifyVersion(number);
        var query = root.Deserialize<AdvancedCatalogQuery>(Options) ?? throw new JsonException("The persisted catalog query is empty.");
        if (query.Root is null || query.Scope is null)
        {
            throw new JsonException("The persisted catalog query is missing its scope or predicates.");
        }

        query = query with { Root = NormalizeGroup(query.Root) };
        try
        {
            SavedCatalogSearch.Validate(query);
        }
        catch (InvalidCatalogSearchQueryException exception)
        {
            throw new JsonException("Invalid persisted catalog query.", exception);
        }
        return query;
    }

    private static void VerifyVersion(int version)
    {
        if (version is < 1 or > AdvancedCatalogQuery.CurrentVersion)
        {
            throw new JsonException($"Unsupported catalog query version '{version}'.");
        }
    }

    private static CatalogQueryGroup NormalizeGroup(CatalogQueryGroup group)
    {
        if (group.Predicates is null || group.Groups is null || group.Predicates.Any(predicate => predicate is null) ||
            group.Groups.Any(child => child is null))
        {
            throw new JsonException("The persisted catalog query contains an invalid group.");
        }

        return group with
        {
            Predicates = group.Predicates.Select(predicate => predicate with
            {
                Value = NormalizeValue(predicate.Value, predicate.Field),
                Values = predicate.Values?.Select(value => NormalizeValue(value, predicate.Field)).ToArray()
            }).ToArray(),
            Groups = group.Groups.Select(NormalizeGroup).ToArray()
        };
    }

    private static object? NormalizeValue(object? value, AdvancedCatalogField field) => value switch
    {
        JsonElement { ValueKind: JsonValueKind.Number } number when field == AdvancedCatalogField.SizeBytes &&
            !number.TryGetInt64(out _) => number.GetRawText(),
        JsonElement element => NormalizeElement(element),
        _ => value
    };

    private static object? NormalizeElement(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number when element.TryGetInt64(out var integer) => integer,
        JsonValueKind.Number when element.TryGetDouble(out var number) => number,
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.Array => element.EnumerateArray().Select(NormalizeElement).ToArray(),
        _ => element.GetRawText()
    };
}
