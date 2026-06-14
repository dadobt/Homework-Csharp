namespace SearchHitAggregator.Web.Services;

public interface IWordParser
{
    WordParseResult Parse(string? input);
}
