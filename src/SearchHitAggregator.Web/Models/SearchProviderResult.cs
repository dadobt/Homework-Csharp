namespace SearchHitAggregator.Web.Models;

public sealed class SearchProviderResult
{
    public string ProviderName { get; init; } = string.Empty;

    public long? TotalHits { get; init; }

    public bool IsSuccess { get; init; }

    public string? ErrorMessage { get; init; }

    public IReadOnlyList<string> FailedWords { get; init; } = [];

    public IReadOnlyDictionary<string, int> RetriedWords { get; init; } = new Dictionary<string, int>();
}
