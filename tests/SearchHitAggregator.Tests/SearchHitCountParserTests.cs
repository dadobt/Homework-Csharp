using SearchHitAggregator.Web.Services;

namespace SearchHitAggregator.Tests;

public sealed class SearchHitCountParserTests
{
    [Theory]
    [InlineData("{\"hits\":123}", 123)]
    [InlineData("{\"totalHits\":456}", 456)]
    [InlineData("{\"totalSearchHits\":654}", 654)]
    [InlineData("{\"total\":789}", 789)]
    [InlineData("{\"count\":\"42\"}", 42)]
    [InlineData("987", 987)]
    public void Parse_SupportsCommonResponseShapes(string json, long expected)
    {
        var result = SearchHitCountParser.Parse(json, "Provider");

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Parse_UnsupportedShape_ThrowsProviderException()
    {
        Assert.Throws<SearchProviderException>(() =>
            SearchHitCountParser.Parse("{\"items\":[]}", "Provider"));
    }
}
