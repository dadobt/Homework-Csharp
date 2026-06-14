using System.ComponentModel.DataAnnotations;

namespace SearchHitAggregator.Web.Configuration;

public sealed class SearchProvidersOptions
{
    public const string SectionName = "SearchProviders";

    [Range(0, 10)]
    public int RetryCount { get; init; } = 5;

    [Range(0, 60_000)]
    public int RetryDelayMinMilliseconds { get; init; } = 100;

    [Range(0, 60_000)]
    public int RetryDelayMaxMilliseconds { get; init; } = 1_000;

    [Range(1, 20)]
    public int MaxConcurrentWordsPerProvider { get; init; } = 4;

    [Required]
    public SearchProviderOptions Altavista { get; init; } = new();

    [Required]
    public SearchProviderOptions ClassicSong { get; init; } = new();
}
