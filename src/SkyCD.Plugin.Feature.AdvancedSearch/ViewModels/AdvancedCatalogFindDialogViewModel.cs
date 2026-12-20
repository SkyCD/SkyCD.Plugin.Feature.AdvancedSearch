using SkyCD.Plugin.Feature.AdvancedSearch.Views;
using SkyCD.SDK.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.Catalog.Exceptions;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkyCD.UI.Localization;

using SkyCD.Plugin.Feature.AdvancedSearch.Search;

namespace SkyCD.Plugin.Feature.AdvancedSearch.ViewModels;

/// <summary>
/// Reusable advanced query editor and results view over <see cref="AdvancedCatalogQuery"/>.
/// Typed filter rows compose into one AND/OR group, validation blocks incomplete rows,
/// and searches run off the UI thread with superseded passes cancelled and discarded.
/// </summary>
internal sealed partial class AdvancedCatalogFindDialogViewModel(ICatalogSearch session)
    : ObservableObject, IDisposable
{
    public const int PageSize = 100;
    private const int MaxTake = 1000;

    private readonly CancellationTokenSource windowLifetime = new();
    private CancellationTokenSource? searchCancellation;
    private AdvancedCatalogQuery? lastQuery;
    private bool refreshing;
    private int searchGeneration;
    private IReadOnlyList<AdvancedSearchMatch> allMatches = [];
    private bool disposed;
    private AdvancedCatalogQuery? initialQuery;
    public bool IsQueryEditor { get; private set; }

    internal void InitializeQueryEditor(AdvancedCatalogQuery? query)
    {
        IsQueryEditor = true;
        initialQuery = query;
        if (query is null) return;
        SelectedScopeType = query.Scope.Types is { Count: 1 } types ? types[0] : null;
        SelectedCombination = query.Root.Combination;
        SelectedSortKey = query.SortKey;
        SortDescending = query.SortDescending;
        SelectedDuplicateFilter = query.DuplicateFilter;
        SelectedHashAlgorithm = query.HashAlgorithm;
        foreach (var predicate in query.Root.Predicates)
        {
            var row = CreateFilterRow();
            row.LoadPredicate(predicate);
            Filters.Add(row);
        }
    }

    internal bool TryAcceptQuery(out AdvancedCatalogQuery query)
    {
        if (TryBuildQuery(out query, out var error)) return true;
        StatusText = error ?? SearchKeys.Text.Get(SearchKeys.AdvancedFindHint);
        return false;
    }

    public ObservableCollection<AdvancedCatalogFilterRowViewModel> Filters { get; } = [];

    public IReadOnlyList<AdvancedCatalogOperator> AvailableOperators { get; } =
        Enum.GetValues<AdvancedCatalogOperator>();

    public IReadOnlyList<CatalogQueryCombination> AvailableCombinations { get; } =
        Enum.GetValues<CatalogQueryCombination>();

    public IReadOnlyList<CatalogItemKind?> AvailableScopeTypes { get; } =
        [null, .. Enum.GetValues<CatalogItemKind>().Cast<CatalogItemKind?>()];

    public IReadOnlyList<AdvancedFindSortKey> AvailableSortKeys { get; } =
        Enum.GetValues<AdvancedFindSortKey>();

    [ObservableProperty]
    private CatalogQueryCombination selectedCombination = CatalogQueryCombination.All;

    [ObservableProperty]
    private CatalogItemKind? selectedScopeType;

    [ObservableProperty]
    private AdvancedFindSortKey selectedSortKey = AdvancedFindSortKey.FullPath;

    [ObservableProperty]
    private bool sortDescending;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDuplicateSearch))]
    private DuplicateFilterMode selectedDuplicateFilter = DuplicateFilterMode.None;

    [ObservableProperty]
    private ComparisonAlgorithm selectedHashAlgorithm = ComparisonAlgorithm.None;

    public IReadOnlyList<DuplicateFilterMode> AvailableDuplicateFilters { get; } =
        Enum.GetValues<DuplicateFilterMode>();

    public IReadOnlyList<ComparisonAlgorithm> AvailableHashAlgorithms { get; } =
        [ComparisonAlgorithm.Sha256, ComparisonAlgorithm.Crc32];

    public bool IsDuplicateSearch => SelectedDuplicateFilter != DuplicateFilterMode.None;

    partial void OnSelectedDuplicateFilterChanged(DuplicateFilterMode value)
    {
        if (value != DuplicateFilterMode.None && SelectedHashAlgorithm == ComparisonAlgorithm.None)
        {
            SelectedHashAlgorithm = ComparisonAlgorithm.Sha256;
        }
    }

    [ObservableProperty]
    private IReadOnlyList<AdvancedSearchMatch> results = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedResult))]
    private AdvancedSearchMatch? selectedResult;

    public bool HasSelectedResult => CanNavigateToResult(SelectedResult);

    [ObservableProperty]
    private bool isSearching;

    [ObservableProperty]
    private string statusText = SearchKeys.Text.Get(SearchKeys.AdvancedFindHint);

    [ObservableProperty]
    private int pageIndex;

    [ObservableProperty]
    private int pageCount = 1;

    [ObservableProperty]
    private int totalMatches;

    [ObservableProperty]
    private bool resultsTruncated;

    [ObservableProperty]
    private string pageLabel = string.Empty;

    public bool CanSearch() => !IsSearching;

    public bool CanCancelSearch() => IsSearching;

    public bool CanPage() => !IsSearching && PageCount > 1;

    public bool CanPreviousPage() => CanPage() && PageIndex > 0;

    public bool CanNextPage() => CanPage() && PageIndex < PageCount - 1;

    public bool CanNavigateToResult(AdvancedSearchMatch? result) => result is not null;

    [RelayCommand(CanExecute = nameof(CanSearch))]
    public async Task SearchAsync()
    {
        if (disposed)
        {
            return;
        }

        if (!TryBuildQuery(out var query, out var invalid))
        {
            ClearResults();
            StatusText = invalid ?? SearchKeys.Text.Get(SearchKeys.AdvancedFindHint);
            return;
        }

        searchCancellation?.Cancel();
        searchCancellation?.Dispose();
        searchCancellation = new CancellationTokenSource();
        var cancellationToken = searchCancellation.Token;
        var generation = ++searchGeneration;
        IsSearching = true;
        SearchCommand.NotifyCanExecuteChanged();
        CancelSearchCommand.NotifyCanExecuteChanged();
        StatusText = SearchKeys.Text.Get(SearchKeys.FindSearching);
        try
        {
            var matches = await session.SearchAsync(query, cancellationToken);

            if (disposed || generation != searchGeneration)
            {
                return;
            }

            lastQuery = query;
            ApplyMatches(matches);
        }
        catch (OperationCanceledException)
        {
            if (!disposed && generation == searchGeneration)
            {
                StatusText = SearchKeys.Text.Get(SearchKeys.AdvancedFindCancelled);
            }
        }
        catch (Exception exception)
        {
            if (!disposed && generation == searchGeneration)
            {
                if (exception is UnsupportedCatalogComparisonException)
                {
                    ClearResults();
                }

                StatusText = SearchKeys.Text.Format(SearchKeys.AdvancedFindFailed, SearchKeys.DescribeException(exception));
            }
        }
        finally
        {
            if (!disposed && generation == searchGeneration)
            {
                IsSearching = false;
                SearchCommand.NotifyCanExecuteChanged();
                CancelSearchCommand.NotifyCanExecuteChanged();
                RefreshPagingCommands();
            }
        }
    }

    internal async Task RefreshResultsAsync()
    {
        if (disposed || IsSearching || refreshing || lastQuery is not { } query)
        {
            return;
        }

        refreshing = true;
        var generation = searchGeneration;
        try
        {
            var matches = await session.SearchAsync(query, windowLifetime.Token);
            if (disposed || generation != searchGeneration || !ReferenceEquals(query, lastQuery))
            {
                return;
            }

            var sorted = SavedCatalogSearch.SortMatches(matches, SelectedSortKey, SortDescending);
            if (allMatches.SequenceEqual(sorted))
            {
                return;
            }

            var selectedId = SelectedResult?.Id;
            allMatches = sorted;
            TotalMatches = sorted.Count;
            ResultsTruncated = DisplayedMatchCount < sorted.Count;
            UpdatePaging(selectedId);
        }
        catch (OperationCanceledException) when (windowLifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (!disposed && generation == searchGeneration && ReferenceEquals(query, lastQuery))
            {
                StatusText = SearchKeys.Text.Format(SearchKeys.AdvancedFindFailed, SearchKeys.DescribeException(exception));
            }
        }
        finally
        {
            refreshing = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancelSearch))]
    private void CancelSearch()
    {
        searchCancellation?.Cancel();
    }

    [RelayCommand]
    private void AddFilter() => Filters.Add(CreateFilterRow());

    private AdvancedCatalogFilterRowViewModel CreateFilterRow() =>
        new(session.AvailableDetailsColumns, IsQueryEditor);

    [RelayCommand]
    private void RemoveFilter(AdvancedCatalogFilterRowViewModel? row)
    {
        if (row is not null)
        {
            Filters.Remove(row);
        }
    }

    [RelayCommand]
    private void ClearFilters()
    {
        Filters.Clear();
        if (initialQuery is not null) initialQuery = initialQuery with { Root = initialQuery.Root with { Groups = [] } };
        ClearResults();
    }

    [RelayCommand]
    private void ResetFilters()
    {
        Filters.Clear();
        initialQuery = null;
        Filters.Add(CreateFilterRow());
        SelectedCombination = CatalogQueryCombination.All;
        SelectedScopeType = null;
        SelectedDuplicateFilter = DuplicateFilterMode.None;
        SelectedHashAlgorithm = ComparisonAlgorithm.None;
        ClearResults();
    }

    [RelayCommand(CanExecute = nameof(CanPreviousPage))]
    private void PreviousPage()
    {
        if (PageIndex > 0)
        {
            PageIndex--;
            ApplyPage();
        }
    }

    [RelayCommand(CanExecute = nameof(CanNextPage))]
    private void NextPage()
    {
        if (PageIndex < PageCount - 1)
        {
            PageIndex++;
            ApplyPage();
        }
    }

    [RelayCommand(CanExecute = nameof(CanNavigateToResult))]
    private async Task NavigateToResultAsync(AdvancedSearchMatch? result)
    {
        if (result is not null && !await session.SelectItemAsync(result.Id))
        {
            StatusText = SearchKeys.Text.Get(SearchKeys.ResultUnavailable);
            await RefreshResultsAsync();
        }
    }

    partial void OnSelectedCombinationChanged(CatalogQueryCombination value) => ClearResults();

    partial void OnSelectedScopeTypeChanged(CatalogItemKind? value) => ClearResults();

    partial void OnSelectedSortKeyChanged(AdvancedFindSortKey value) => ReapplySort();

    partial void OnSortDescendingChanged(bool value) => ReapplySort();

    partial void OnIsSearchingChanged(bool value)
    {
        SearchCommand.NotifyCanExecuteChanged();
        CancelSearchCommand.NotifyCanExecuteChanged();
        RefreshPagingCommands();
    }

    partial void OnPageIndexChanged(int value) => RefreshPagingCommands();

    partial void OnPageCountChanged(int value) => RefreshPagingCommands();

    partial void OnSelectedResultChanged(AdvancedSearchMatch? value) =>
        NavigateToResultCommand.NotifyCanExecuteChanged();

    private bool TryBuildQuery(out AdvancedCatalogQuery query, out string? invalid)
    {
        query = null!;
        invalid = null;
        var predicates = new List<AdvancedCatalogPredicate>(Filters.Count);
        for (var index = 0; index < Filters.Count; index++)
        {
            if (!Filters[index].TryBuildPredicate(out var predicate, out var error) || predicate is null)
            {
                invalid = SearchKeys.Text.Format(
                    SearchKeys.AdvancedFindInvalid, index + 1, error ?? string.Empty);
                return false;
            }

            predicates.Add(predicate);
        }

        query = new AdvancedCatalogQuery
        {
            Version = initialQuery?.Version ?? AdvancedCatalogQuery.CurrentVersion,
            Scope = (initialQuery?.Scope ?? new CatalogQueryScope()) with
            {
                Types = SelectedScopeType is { } kind ? [kind] : initialQuery?.Scope.Types is { Count: > 1 } types ? types : null
            },
            Root = new CatalogQueryGroup { Combination = SelectedCombination, Predicates = predicates, Groups = initialQuery?.Root.Groups ?? [] },
            SortKey = SelectedSortKey,
            SortDescending = SortDescending,
            DuplicateFilter = SelectedDuplicateFilter,
            HashAlgorithm = SelectedHashAlgorithm
        };
        return true;
    }

    private int DisplayedMatchCount => Math.Min(allMatches.Count, MaxTake);

    private void ApplyMatches(IReadOnlyList<AdvancedSearchMatch> matches)
    {
        allMatches = matches;
        ResultsTruncated = DisplayedMatchCount < matches.Count;
        TotalMatches = matches.Count;
        PageIndex = 0;
        ReapplySort();
    }

    private void ReapplySort()
    {
        allMatches = SavedCatalogSearch.SortMatches(allMatches, SelectedSortKey, SortDescending);
        UpdatePaging();
    }

    private void UpdatePaging(string? selectedId = null)
    {
        PageCount = Math.Max(1, (DisplayedMatchCount + PageSize - 1) / PageSize);
        PageIndex = Math.Min(PageIndex, PageCount - 1);
        ApplyPage(selectedId);
    }



    private void ApplyPage(string? selectedId = null)
    {
        var matches = allMatches;
        var start = PageIndex * PageSize;
        Results = start >= DisplayedMatchCount
            ? []
            : matches.Skip(start).Take(Math.Min(PageSize, DisplayedMatchCount - start)).ToArray();
        SelectedResult = Results.FirstOrDefault(result => result.Id == selectedId) ?? Results.FirstOrDefault();
        PageLabel = SearchKeys.Text.Format(SearchKeys.Page, PageIndex + 1, PageCount);
        UpdatePageStatus();
        RefreshPagingCommands();
    }

    private void UpdatePageStatus()
    {
        if (allMatches.Count == 0)
        {
            StatusText = SearchKeys.Text.Get(SearchKeys.FindNoMatches);
            return;
        }

        var first = PageIndex * PageSize + 1;
        var last = Math.Min(DisplayedMatchCount, (PageIndex + 1) * PageSize);
        var status = SearchKeys.Text.Format(
            SearchKeys.AdvancedFindPageStatus, first, last, TotalMatches);
        if (ResultsTruncated)
        {
            status += " " + LocalizationService.Current.Format(
                SearchKeys.AdvancedFindTruncated, MaxTake);
        }

        StatusText = status;
    }

    private void ClearResults()
    {
        lastQuery = null;
        allMatches = [];
        Results = [];
        SelectedResult = null;
        TotalMatches = 0;
        ResultsTruncated = false;
        PageIndex = 0;
        PageCount = 1;
        PageLabel = string.Empty;
        StatusText = SearchKeys.Text.Get(SearchKeys.AdvancedFindHint);
        RefreshPagingCommands();
    }

    private void RefreshPagingCommands()
    {
        PreviousPageCommand.NotifyCanExecuteChanged();
        NextPageCommand.NotifyCanExecuteChanged();
        NavigateToResultCommand.NotifyCanExecuteChanged();
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        windowLifetime.Cancel();
        windowLifetime.Dispose();
        searchCancellation?.Cancel();
        searchCancellation?.Dispose();
        searchCancellation = null;
        GC.SuppressFinalize(this);
    }
}
