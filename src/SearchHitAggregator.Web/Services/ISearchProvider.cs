namespace SearchHitAggregator.Web.Services;

public interface ISearchProvider
{
    string Name { get; }

    Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken);
}
