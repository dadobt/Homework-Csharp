using System.ComponentModel.DataAnnotations;

namespace SearchHitAggregator.Web.Configuration;

public sealed class SearchInputOptions
{
    public const string SectionName = "SearchInput";

    [Range(1, 100)]
    public int MaxWords { get; init; } = 20;
}
