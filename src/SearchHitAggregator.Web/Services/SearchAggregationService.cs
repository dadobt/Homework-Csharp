using SearchHitAggregator.Web.Models;

namespace SearchHitAggregator.Web.Services;

public sealed class SearchAggregationService : ISearchAggregationService
{
    private const string FriendlyProviderError = "Showing partial results. Try refreshing for full data";

    private readonly IReadOnlyList<ISearchProvider> _providers;
    private readonly IWordParser _wordParser;
    private readonly ILogger<SearchAggregationService> _logger;
    private readonly ISearchProviderExecutor _providerExecutor;

    public SearchAggregationService(
        IEnumerable<ISearchProvider> providers,
        IWordParser wordParser,
        ILogger<SearchAggregationService> logger,
        ISearchProviderExecutor providerExecutor)
    {
        _providers = providers.ToArray();
        _wordParser = wordParser;
        _logger = logger;
        _providerExecutor = providerExecutor;
    }

    public async Task<SearchPageViewModel> SearchAsync(string? input, CancellationToken cancellationToken)
    {
        var parseResult = _wordParser.Parse(input);
        if (!parseResult.IsValid)
        {
            return new SearchPageViewModel
            {
                Query = input,
                SearchedWords = parseResult.Words,
                ValidationErrors = parseResult.Errors
            };
        }

        var providerTasks = _providers.Select(provider =>
            SearchProviderAsync(provider, parseResult.Words, cancellationToken));

        var results = await Task.WhenAll(providerTasks);

        return new SearchPageViewModel
        {
            Query = input,
            SearchedWords = parseResult.Words,
            Diagnostics = new SearchDiagnosticsViewModel
            {
                RetriedWords = results
                    .SelectMany(result => result.RetriedWords)
                    .GroupBy(retriedWord => retriedWord.Key)
                    .ToDictionary(
                        group => group.Key,
                        group => group.Sum(retriedWord => retriedWord.Value))
            },
            Results = results
        };
    }

    private async Task<SearchProviderResult> SearchProviderAsync(
        ISearchProvider provider,
        IReadOnlyList<string> words,
        CancellationToken cancellationToken)
    {
        var wordResults = await _providerExecutor.SearchAsync(provider, words, cancellationToken);

        var totalHits = wordResults.Sum(result => result.HitCount);
        var failedWords = wordResults
            .Where(result => result.IsFailure)
            .Select(result => result.Word)
            .ToArray();
        var retriedWords = new Dictionary<string, int>();

        foreach (var result in wordResults)
        {
            AddRetryCount(retriedWords, result.Word, result.RetryCount);

            if (result.Exception is not null)
            {
                _logger.LogWarning(
                    result.Exception,
                    "Search provider {ProviderName} failed for word {Word}.",
                    provider.Name,
                    result.Word);
            }
        }

        return new SearchProviderResult
        {
            ProviderName = provider.Name,
            TotalHits = totalHits,
            IsSuccess = failedWords.Length == 0,
            ErrorMessage = failedWords.Length == 0 ? null : FriendlyProviderError,
            FailedWords = failedWords,
            RetriedWords = retriedWords
        };
    }

    private static void AddRetryCount(IDictionary<string, int> retriedWords, string word, int retryCount)
    {
        if (retryCount == 0)
        {
            return;
        }

        retriedWords.TryGetValue(word, out var existingRetryCount);
        retriedWords[word] = existingRetryCount + retryCount;
    }

}
