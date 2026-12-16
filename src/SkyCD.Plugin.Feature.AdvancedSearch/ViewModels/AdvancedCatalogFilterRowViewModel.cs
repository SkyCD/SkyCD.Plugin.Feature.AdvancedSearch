using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Capabilities.Catalog.Search;
using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using SkyCD.UI.Localization;

namespace SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;

/// <summary>
/// One editable advanced-search predicate. Values stay in text form; the search
/// service parses numbers and dates with invariant culture, so the editor never
/// interprets localized display strings.
/// </summary>
public sealed partial class AdvancedCatalogFilterRowViewModel(Func<string, bool> isValidSize) : ObservableObject
{
    private static readonly AdvancedCatalogField[] AllFields = Enum.GetValues<AdvancedCatalogField>();

    private IReadOnlyList<AdvancedSearchField> contributedFields = [];

    public IReadOnlyList<AdvancedSearchField> ContributedFields
    {
        get => contributedFields;
        set
        {
            contributedFields = value ?? [];
            OnPropertyChanged(nameof(ContributedFields));
            OnPropertyChanged(nameof(Fields));
            if (SelectedField == AdvancedCatalogField.Contributed && SelectedContributedField is null)
            {
                SelectedContributedField = contributedFields.FirstOrDefault();
            }
        }
    }

    public IReadOnlyList<AdvancedCatalogField> Fields => [.. AllFields.Where(candidate =>
        candidate != AdvancedCatalogField.Contributed || contributedFields.Count > 0)
        .Where(static candidate => candidate != AdvancedCatalogField.Location)];

    private static readonly AdvancedCatalogOperator[] AllOperators = Enum.GetValues<AdvancedCatalogOperator>();
    private static readonly AdvancedCatalogOperator[] PresenceOperators =
        [AdvancedCatalogOperator.IsPresent, AdvancedCatalogOperator.IsMissing];
    private static readonly AdvancedCatalogOperator[] TextOperators = AllOperators
        .Where(static op => op is not (AdvancedCatalogOperator.GreaterThan or AdvancedCatalogOperator.GreaterThanOrEqual
            or AdvancedCatalogOperator.LessThan or AdvancedCatalogOperator.LessThanOrEqual))
        .ToArray();

    public IReadOnlyList<AdvancedCatalogOperator> Operators
    {
        get
        {
            var compatible = SelectedField switch
            {
                AdvancedCatalogField.QuickFind => [AdvancedCatalogOperator.Contains],
                AdvancedCatalogField.Contributed => SelectedContributedField?.HasValue != true
                    ? PresenceOperators
                    : TextOperators,
                AdvancedCatalogField.Name or AdvancedCatalogField.FullPath or AdvancedCatalogField.Extension
                    or AdvancedCatalogField.DocumentType or AdvancedCatalogField.Status
                    or AdvancedCatalogField.Location => TextOperators,
                _ => AllOperators
            };

            // A previously saved rule remains editable even if its operator is no longer suggested.
            return compatible.Contains(SelectedOperator) ? compatible : [.. compatible, SelectedOperator];
        }
    }

    [ObservableProperty]
    private AdvancedCatalogField selectedField = AdvancedCatalogField.Name;

    [ObservableProperty]
    private AdvancedCatalogOperator selectedOperator = AdvancedCatalogOperator.Contains;

    [ObservableProperty]
    private AdvancedSearchField? selectedContributedField;

    [ObservableProperty]
    private string key = string.Empty;

    [ObservableProperty]
    private string valueText = string.Empty;

    public bool IsKeyed => SelectedField is AdvancedCatalogField.CustomProperty or AdvancedCatalogField.Metadata;

    public bool IsContributed => SelectedField == AdvancedCatalogField.Contributed;

    public bool IsValueRequired => SelectedOperator is not
        AdvancedCatalogOperator.IsMissing and not AdvancedCatalogOperator.IsPresent;

    partial void OnSelectedFieldChanged(AdvancedCatalogField value)
    {
        OnPropertyChanged(nameof(IsKeyed));
        OnPropertyChanged(nameof(IsContributed));
        OnPropertyChanged(nameof(Operators));
        if (value is AdvancedCatalogField.Contributed)
        {
            SelectedContributedField ??= contributedFields.FirstOrDefault();
            if (SelectedOperator is not (AdvancedCatalogOperator.IsMissing or AdvancedCatalogOperator.IsPresent))
            {
                SelectedOperator = AdvancedCatalogOperator.IsPresent;
            }
        }
        else if (value is AdvancedCatalogField.Location or AdvancedCatalogField.QuickFind)
        {
            SelectedOperator = AdvancedCatalogOperator.Contains;
        }
        else if (value is AdvancedCatalogField.SizeBytes)
        {
            SelectedOperator = AdvancedCatalogOperator.Equals;
        }
        else if (SelectedOperator is AdvancedCatalogOperator.GreaterThan
            or AdvancedCatalogOperator.GreaterThanOrEqual
            or AdvancedCatalogOperator.LessThan
            or AdvancedCatalogOperator.LessThanOrEqual)
        {
            SelectedOperator = AdvancedCatalogOperator.Contains;
        }
    }

    partial void OnSelectedOperatorChanged(AdvancedCatalogOperator value)
    {
        OnPropertyChanged(nameof(IsValueRequired));
        OnPropertyChanged(nameof(Operators));
    }

    partial void OnSelectedContributedFieldChanged(AdvancedSearchField? value)
    {
        Key = value?.Key ?? string.Empty;
        OnPropertyChanged(nameof(Operators));
        if (value?.HasValue != true)
        {
            if (SelectedOperator is not (AdvancedCatalogOperator.IsMissing or AdvancedCatalogOperator.IsPresent))
            {
                SelectedOperator = AdvancedCatalogOperator.IsPresent;
            }
        }
        else if (SelectedOperator is AdvancedCatalogOperator.IsMissing or AdvancedCatalogOperator.IsPresent)
        {
            SelectedOperator = AdvancedCatalogOperator.Contains;
        }
    }

    /// <summary>
    /// Builds the typed predicate, or returns false with a human-readable reason
    /// when the row is incomplete. <c>OneOf</c> splits <see cref="ValueText"/> on
    /// semicolons so one row can list several accepted values.
    /// </summary>
    public bool TryBuildPredicate(out AdvancedCatalogPredicate? predicate, out string? error)
    {
        predicate = null;
        error = null;
        var key = Key?.Trim() ?? string.Empty;
        if (IsContributed && SelectedContributedField is not { Key.Length: > 0 })
        {
            error = SearchKeys.Text.Get(SearchKeys.AdvancedFilterKeyRequired);
            return false;
        }

        if (IsKeyed && string.IsNullOrWhiteSpace(key))
        {
            error = SearchKeys.Text.Get(SearchKeys.AdvancedFilterKeyRequired);
            return false;
        }

        var value = ValueText?.Trim() ?? string.Empty;
        if (IsValueRequired && string.IsNullOrEmpty(value) && SelectedOperator != AdvancedCatalogOperator.OneOf)
        {
            error = SearchKeys.Text.Get(SearchKeys.AdvancedFilterValueRequired);
            return false;
        }

        if (SelectedOperator == AdvancedCatalogOperator.OneOf)
        {
            var values = value
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(static option => option.Length > 0)
                .Select(static option => (object?)option)
                .ToArray();
            if (values.Length == 0)
            {
                error = SearchKeys.Text.Get(SearchKeys.AdvancedFilterOneOfRequired);
                return false;
            }

            if (SelectedField == AdvancedCatalogField.SizeBytes &&
                values.Any(option => !isValidSize((string)option!)))
            {
                error = SearchKeys.Text.Get(SearchKeys.AdvancedFilterInvalidSize);
                return false;
            }

            predicate = new AdvancedCatalogPredicate
            {
                Field = SelectedField,
                Operator = SelectedOperator,
                Key = IsKeyed || IsContributed ? key : null,
                Values = values
            };
            return true;
        }

        if (SelectedField == AdvancedCatalogField.SizeBytes && IsValueRequired &&
            !isValidSize(value))
        {
            error = SearchKeys.Text.Get(SearchKeys.AdvancedFilterInvalidSize);
            return false;
        }

        predicate = new AdvancedCatalogPredicate
        {
            Field = SelectedField,
            Operator = SelectedOperator,
            Key = IsKeyed || IsContributed ? key : null,
            Value = IsValueRequired ? value : null
        };
        return true;
    }
}
