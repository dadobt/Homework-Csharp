namespace SearchHitAggregator.Web.Services;

public sealed class WordParseResult
{
    public IReadOnlyList<string> Words { get; init; } = [];

    public IReadOnlyList<string> Errors { get; init; } = [];

    public bool IsValid => Errors.Count == 0;
}
