using SearchHitAggregator.Web.Models;

namespace SearchHitAggregator.Web.Services;

public interface ISearchAggregationService
{
    Task<SearchPageViewModel> SearchAsync(string? input, CancellationToken cancellationToken);
}
