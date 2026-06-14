using System.ComponentModel.DataAnnotations;

namespace SearchHitAggregator.Web.Models;

public sealed class SearchRequestModel
{
    [StringLength(1_000)]
    public string? Query { get; init; }
}
