using Microsoft.Extensions.Options;
using SearchHitAggregator.Web.Configuration;

namespace SearchHitAggregator.Web.Services;

public sealed class WordParser : IWordParser
{
    public const int MaxWords = 20;

    private readonly SearchInputOptions _options;

    public WordParser()
        : this(Options.Create(new SearchInputOptions()))
    {
    }

    public WordParser(IOptions<SearchInputOptions> options)
    {
        _options = options.Value;
    }

    public WordParseResult Parse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return new WordParseResult
            {
                Errors = ["Enter at least one word to search."]
            };
        }

        var words = input
            .Trim()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (words.Length == 0)
        {
            return new WordParseResult
            {
                Errors = ["Enter at least one word to search."]
            };
        }

        if (words.Length > _options.MaxWords)
        {
            return new WordParseResult
            {
                Words = words,
                Errors = [$"Enter {_options.MaxWords} words or fewer."]
            };
        }

        return new WordParseResult
        {
            Words = words
        };
    }
}
