using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;

/// <summary>
/// One editable advanced-search predicate. Values stay in text form; the search
/// service parses numbers and dates with invariant culture, so the editor never
/// interprets localized display strings.
/// </summary>
public sealed partial class AdvancedCatalogFilterRowViewModel : ObservableObject
{
    private static readonly AdvancedCatalogField[] AllFields = Enum.GetValues<AdvancedCatalogField>();

    public AdvancedCatalogFilterRowViewModel() : this([]) { }

    internal AdvancedCatalogFilterRowViewModel(IReadOnlyList<IDetailsColumn> detailsColumns, bool includeQuickFind = false)
    {
        var searchableColumns = detailsColumns.Where(column => column.SupportedExpressions.Count > 0).ToArray();
        selectedColumn = searchableColumns.FirstOrDefault();
        Fields = [.. AllFields.Where(option => option != AdvancedCatalogField.Contributed && (includeQuickFind || option != AdvancedCatalogField.QuickFind)).Cast<object>(), .. searchableColumns];
    }

    internal void LoadPredicate(AdvancedCatalogPredicate predicate)
    {
        if (predicate.Field == AdvancedCatalogField.Contributed)
        {
            SelectedColumn = Fields.OfType<IDetailsColumn>().FirstOrDefault(column => string.Equals(column.Key, predicate.Key, StringComparison.OrdinalIgnoreCase));
        }
        SelectedField = predicate.Field;
        SelectedOperator = predicate.Operator;
        Key = predicate.Key ?? string.Empty;
        ValueText = predicate.Operator == AdvancedCatalogOperator.OneOf
            ? string.Join("; ", predicate.Values?.Select(value => Convert.ToString(value, CultureInfo.InvariantCulture)) ?? [])
            : Convert.ToString(predicate.Value, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    public IReadOnlyList<object> Fields { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedFieldOption))]
    private IDetailsColumn? selectedColumn;

    public object? SelectedFieldOption
    {
        get => IsContributed ? SelectedColumn : SelectedField;
        set
        {
            if (value is IDetailsColumn column)
            {
                SelectedColumn = column;
                SelectedField = AdvancedCatalogField.Contributed;
            }
            else if (value is AdvancedCatalogField builtInField)
            {
                SelectedField = builtInField;
            }
        }
    }

    public bool IsContributed => SelectedField == AdvancedCatalogField.Contributed;

    private static readonly AdvancedCatalogOperator[] AllOperators = Enum.GetValues<AdvancedCatalogOperator>();
    private static readonly AdvancedCatalogOperator[] TextOperators = AllOperators
        .Where(static op => op is not (AdvancedCatalogOperator.GreaterThan or AdvancedCatalogOperator.GreaterThanOrEqual
            or AdvancedCatalogOperator.LessThan or AdvancedCatalogOperator.LessThanOrEqual))
        .ToArray();

    public IReadOnlyList<AdvancedCatalogOperator> Operators
    {
        get
        {
            if (IsContributed)
            {
                return GetContributedOperators();
            }

            var compatible = SelectedField switch
            {
                AdvancedCatalogField.QuickFind => [AdvancedCatalogOperator.Contains],
                AdvancedCatalogField.Name or AdvancedCatalogField.FullPath or AdvancedCatalogField.Extension
                    or AdvancedCatalogField.DocumentType or AdvancedCatalogField.Status => TextOperators,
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
    private string key = string.Empty;

    [ObservableProperty]
    private string valueText = string.Empty;

    public bool IsKeyed => SelectedField is AdvancedCatalogField.CustomProperty or AdvancedCatalogField.Metadata;

    public bool IsValueRequired => SelectedOperator is not
        AdvancedCatalogOperator.IsMissing and not AdvancedCatalogOperator.IsPresent;

    partial void OnSelectedFieldChanged(AdvancedCatalogField value)
    {
        OnPropertyChanged(nameof(IsKeyed));
        OnPropertyChanged(nameof(IsContributed));
        OnPropertyChanged(nameof(SelectedFieldOption));
        OnPropertyChanged(nameof(Operators));
        if (IsContributed)
        {
            SelectSupportedOperator();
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

    partial void OnSelectedColumnChanged(IDetailsColumn? value)
    {
        if (IsContributed)
        {
            OnPropertyChanged(nameof(Operators));
            SelectSupportedOperator();
        }
    }

    private IReadOnlyList<AdvancedCatalogOperator> GetContributedOperators()
    {
        var supported = SelectedColumn?.SupportedExpressions ?? [];
        return AllOperators.Where(op => op == AdvancedCatalogOperator.OneOf
            ? supported.Contains(CatalogComparisonMethod.Equals)
            : Enum.TryParse<CatalogComparisonMethod>(op.ToString(), out var comparison) && supported.Contains(comparison)).ToArray();
    }

    private void SelectSupportedOperator()
    {
        var operators = GetContributedOperators();
        if (operators.Count > 0 && !operators.Contains(SelectedOperator))
        {
            SelectedOperator = operators.Contains(AdvancedCatalogOperator.IsPresent)
                ? AdvancedCatalogOperator.IsPresent
                : operators[0];
        }
    }

    partial void OnSelectedOperatorChanged(AdvancedCatalogOperator value)
    {
        OnPropertyChanged(nameof(IsValueRequired));
        OnPropertyChanged(nameof(Operators));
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
        var key = IsContributed ? SelectedColumn?.Key : Key?.Trim();
        if ((IsKeyed || IsContributed) && string.IsNullOrWhiteSpace(key))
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
                values.Any(option => CatalogSearch.ParseSizeBytes(option) is null))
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
            CatalogSearch.ParseSizeBytes(value) is null)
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
