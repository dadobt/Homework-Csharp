namespace SearchHitAggregator.Web.Models;

public sealed class SearchPageViewModel
{
    public string? Query { get; init; }

    public IReadOnlyList<string> SearchedWords { get; init; } = [];

    public IReadOnlyList<string> ValidationErrors { get; init; } = [];

    public SearchDiagnosticsViewModel Diagnostics { get; init; } = new();

    public IReadOnlyList<SearchProviderResult> Results { get; init; } = [];
}
