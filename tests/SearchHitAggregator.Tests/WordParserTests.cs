using Microsoft.Extensions.Options;
using SearchHitAggregator.Web.Configuration;
using SearchHitAggregator.Web.Services;

namespace SearchHitAggregator.Tests;

public sealed class WordParserTests
{
    private readonly WordParser _parser = new();

    [Fact]
    public void Parse_SplitsOnWhitespace()
    {
        var result = _parser.Parse(" hello   world\tagain ");

        Assert.True(result.IsValid);
        Assert.Equal(["hello", "world", "again"], result.Words);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_EmptyOrWhitespaceInput_ReturnsValidationError(string? input)
    {
        var result = _parser.Parse(input);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("at least one word", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Parse_TooManyWords_ReturnsValidationError()
    {
        var input = string.Join(' ', Enumerable.Range(1, WordParser.MaxWords + 1).Select(index => $"word{index}"));

        var result = _parser.Parse(input);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains(WordParser.MaxWords.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_UsesConfiguredMaxWords()
    {
        var parser = new WordParser(Options.Create(new SearchInputOptions
        {
            MaxWords = 2
        }));

        var result = parser.Parse("one two three");

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("2", StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_RepeatedWords_ArePreserved()
    {
        var result = _parser.Parse("hello hello world");

        Assert.True(result.IsValid);
        Assert.Equal(["hello", "hello", "world"], result.Words);
    }
}
