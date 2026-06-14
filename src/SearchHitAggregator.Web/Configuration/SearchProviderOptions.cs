using System.ComponentModel.DataAnnotations;

namespace SearchHitAggregator.Web.Configuration;

public sealed class SearchProviderOptions
{
    [Required]
    public string BaseUrl { get; init; } = string.Empty;

    [Required]
    public string ApiToken { get; init; } = string.Empty;

    [Range(1, 60)]
    public int TimeoutSeconds { get; init; } = 5;
}
