using System;
using SkyCD.SDK.Localization;
using SkyCD.UI.Localization;

namespace SkyCD.Plugin.Feature.AdvancedSearch.Views;

public static class SearchKeys
{
    internal static string DescribeException(Exception exception)
    {
        var key = ExceptionTranslationKey.FromType(exception.GetType());
        var arguments = ExceptionTranslationKey.GetArguments(exception);
        var text = Text.Format(key, arguments);
        if (text != key)
        {
            return text;
        }

        var coreText = LocalizationService.Current.ForNamespace("core").Format(key, arguments);
        return coreText != key ? coreText : exception.Message;
    }

    public const string Search = "dialog.advanced_search.search";
    public const string Cancel = "dialog.advanced_search.cancel";
    public const string SaveAsCollection = "dynamic_collections.save_search";
    public const string UseQuery = "dialog.advanced_search.use_query";
    public const string QuickFindField = "dialog.advanced_search.quick_find_field";
    public const string Close = "dialog.advanced_search.close";

    public const string ResultUnavailable = "message.advanced_search.result_unavailable";
    public const string Namespace = "plugins.feature.advancedsearch";
    internal static readonly ILocalizationScope Text = LocalizationService.Current.ForNamespace(Namespace);

    public const string AddFilter = "dialog.advanced_search.add_filter";
    public const string AdvancedFieldCustomProperty = "dialog.advanced_search.advanced_field_custom_property";
    public const string AdvancedFieldDocumentType = "dialog.advanced_search.advanced_field_document_type";
    public const string AdvancedFieldExtension = "dialog.advanced_search.advanced_field_extension";
    public const string AdvancedFieldFullPath = "dialog.advanced_search.advanced_field_full_path";
    public const string AdvancedFieldMetadata = "dialog.advanced_search.advanced_field_metadata";
    public const string AdvancedFieldSizeBytes = "dialog.advanced_search.advanced_field_size_bytes";
    public const string AdvancedFilterInvalidSize = "message.advanced_search.filter_invalid_size";
    public const string AdvancedFilterKeyRequired = "message.advanced_search.filter_key_required";
    public const string AdvancedFilterOneOfRequired = "message.advanced_search.filter_one_of_required";
    public const string AdvancedFilterValueRequired = "message.advanced_search.filter_value_required";
    public const string AdvancedFind = "dialog.advanced_search.title";
    public const string AdvancedFindAllFiles = "message.advanced_search.all_files";
    public const string AdvancedFindCancelled = "message.advanced_search.cancelled";
    public const string AdvancedFindComparisonAlgorithm = "message.advanced_search.comparison_algorithm";
    public const string AdvancedFindDuplicateMode = "message.advanced_search.duplicate_mode";
    public const string AdvancedFindDuplicates = "message.advanced_search.duplicates";
    public const string AdvancedFindFailed = "message.advanced_search.failed";
    public const string AdvancedFindHint = "message.advanced_search.hint";
    public const string AdvancedFindInvalid = "message.advanced_search.invalid";
    public const string AdvancedFindPageStatus = "message.advanced_search.page_status";
    public const string AdvancedFindTruncated = "message.advanced_search.truncated";
    public const string AdvancedFindUniques = "message.advanced_search.uniques";
    public const string ClearFilters = "dialog.advanced_search.clear_filters";
    public const string FilterField = "dialog.advanced_search.filter_field";
    public const string FilterKey = "dialog.advanced_search.filter_key";
    public const string FilterOperator = "dialog.advanced_search.filter_operator";
    public const string FindNoMatches = "message.advanced_search.find_no_matches";
    public const string FindSearching = "message.advanced_search.find_searching";
    public const string MatchMode = "dialog.advanced_search.match_mode";
    public const string Name2 = "dialog.advanced_search.name2";
    public const string NextPage = "dialog.advanced_search.next_page";
    public const string OpenResult = "dialog.advanced_search.open_result";
    public const string Page = "message.advanced_search.page";
    public const string PreviousPage = "dialog.advanced_search.previous_page";
    public const string RemoveFilter = "dialog.advanced_search.remove_filter";
    public const string ResetFilters = "dialog.advanced_search.reset_filters";
    public const string Results = "dialog.advanced_search.results";
    public const string Scope = "dialog.advanced_search.scope";
    public const string SearchScopeAll = "dialog.advanced_search.search_scope_all";
    public const string Size = "dialog.advanced_search.size";
    public const string SortBy = "dialog.advanced_search.sort_by";
    public const string SortDescending = "dialog.advanced_search.sort_descending";
    public const string Status = "dialog.advanced_search.status";
    public const string Type = "dialog.advanced_search.type";
    public const string Value = "dialog.advanced_search.value";
}
