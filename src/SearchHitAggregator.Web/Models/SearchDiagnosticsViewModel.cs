namespace SearchHitAggregator.Web.Models;

public sealed class SearchDiagnosticsViewModel
{
    public IReadOnlyDictionary<string, int> RetriedWords { get; init; } = new Dictionary<string, int>();
}
