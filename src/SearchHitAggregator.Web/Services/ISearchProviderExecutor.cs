namespace SearchHitAggregator.Web.Services;

public interface ISearchProviderExecutor
{
    Task<IReadOnlyList<SearchWordOutcome>> SearchAsync(
        ISearchProvider provider,
        IReadOnlyList<string> words,
        CancellationToken cancellationToken);
}
