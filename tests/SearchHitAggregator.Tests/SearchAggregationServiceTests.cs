using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SearchHitAggregator.Web.Configuration;
using SearchHitAggregator.Web.Services;

namespace SearchHitAggregator.Tests;

public sealed class SearchAggregationServiceTests
{
    [Fact]
    public async Task SearchAsync_SumsHitsPerProvider()
    {
        var service = CreateService(
            new FakeSearchProvider("Provider A", new Dictionary<string, long>
            {
                ["hello"] = 5,
                ["world"] = 8
            }),
            new FakeSearchProvider("Provider B", new Dictionary<string, long>
            {
                ["hello"] = 1,
                ["world"] = 2
            }));

        var result = await service.SearchAsync("hello world", CancellationToken.None);

        Assert.Empty(result.ValidationErrors);
        Assert.Equal(["hello", "world"], result.SearchedWords);
        Assert.Equal(13, result.Results.Single(provider => provider.ProviderName == "Provider A").TotalHits);
        Assert.Equal(3, result.Results.Single(provider => provider.ProviderName == "Provider B").TotalHits);
    }

    [Fact]
    public async Task SearchAsync_RepeatedWords_AreSearchedRepeatedly()
    {
        var provider = new FakeSearchProvider("Provider A", new Dictionary<string, long>
        {
            ["hello"] = 5
        });
        var service = CreateService(provider);

        var result = await service.SearchAsync("hello hello", CancellationToken.None);

        Assert.Equal(10, result.Results.Single().TotalHits);
        Assert.Equal(["hello", "hello"], provider.Queries);
    }

    [Fact]
    public async Task SearchAsync_WhenOneProviderFails_ReturnsPartialResults()
    {
        var service = CreateService(
            new FakeSearchProvider("Provider A", new Dictionary<string, long>
            {
                ["hello"] = 5
            }),
            new ThrowingSearchProvider("Provider B"));

        var result = await service.SearchAsync("hello", CancellationToken.None);

        var providerA = result.Results.Single(provider => provider.ProviderName == "Provider A");
        var providerB = result.Results.Single(provider => provider.ProviderName == "Provider B");

        Assert.True(providerA.IsSuccess);
        Assert.Equal(5, providerA.TotalHits);
        Assert.False(providerB.IsSuccess);
        Assert.Equal(0, providerB.TotalHits);
        Assert.Equal(["hello"], providerB.FailedWords);
        Assert.Equal("Showing partial results. Try refreshing for full data", providerB.ErrorMessage);
    }

    [Fact]
    public async Task SearchAsync_WhenProviderTimesOut_ReturnsPartialResults()
    {
        var service = CreateService(
            new FakeSearchProvider("Provider A", new Dictionary<string, long>
            {
                ["hello"] = 5
            }),
            new TimeoutSearchProvider("Provider B"));

        var result = await service.SearchAsync("hello", CancellationToken.None);

        var providerA = result.Results.Single(provider => provider.ProviderName == "Provider A");
        var providerB = result.Results.Single(provider => provider.ProviderName == "Provider B");

        Assert.True(providerA.IsSuccess);
        Assert.Equal(5, providerA.TotalHits);
        Assert.False(providerB.IsSuccess);
        Assert.Equal(0, providerB.TotalHits);
        Assert.Equal(["hello"], providerB.FailedWords);
        Assert.NotNull(providerB.ErrorMessage);
    }

    [Fact]
    public async Task SearchAsync_WhenSpecificWordFails_ReturnsPartialTotalAndFailedWord()
    {
        var service = CreateService(new PartiallyFailingSearchProvider(
            "Provider A",
            new Dictionary<string, long>
            {
                ["hello"] = 5,
                ["again"] = 8
            },
            "world"));

        var result = await service.SearchAsync("hello world again", CancellationToken.None);

        var provider = result.Results.Single();

        Assert.False(provider.IsSuccess);
        Assert.Equal(13, provider.TotalHits);
        Assert.Equal(["world"], provider.FailedWords);
        Assert.NotNull(provider.ErrorMessage);
    }

    [Fact]
    public async Task SearchAsync_WhenWordFailsTemporarily_RetriesAndUsesRecoveredResult()
    {
        var provider = new TransientFlakySearchProvider("Provider A", failCount: 2, hitCount: 7);
        var service = CreateService(
            new SearchProvidersOptions
            {
                RetryCount = 5,
                RetryDelayMinMilliseconds = 0,
                RetryDelayMaxMilliseconds = 0,
                MaxConcurrentWordsPerProvider = 4
            },
            provider);

        var result = await service.SearchAsync("hello", CancellationToken.None);

        var providerResult = result.Results.Single();

        Assert.True(providerResult.IsSuccess);
        Assert.Equal(7, providerResult.TotalHits);
        Assert.Empty(providerResult.FailedWords);
        Assert.Equal(2, providerResult.RetriedWords["hello"]);
        Assert.Equal(2, result.Diagnostics.RetriedWords["hello"]);
        Assert.Equal(3, provider.Attempts);
    }

    [Fact]
    public async Task SearchAsync_WhenWordExhaustsRetries_TracksRetryCount()
    {
        var service = CreateService(
            new SearchProvidersOptions
            {
                RetryCount = 5,
                RetryDelayMinMilliseconds = 0,
                RetryDelayMaxMilliseconds = 0,
                MaxConcurrentWordsPerProvider = 4
            },
            new TransientThrowingSearchProvider("Provider A"));

        var result = await service.SearchAsync("hello", CancellationToken.None);

        var providerResult = result.Results.Single();

        Assert.False(providerResult.IsSuccess);
        Assert.Equal(["hello"], providerResult.FailedWords);
        Assert.Equal(5, providerResult.RetriedWords["hello"]);
        Assert.Equal(5, result.Diagnostics.RetriedWords["hello"]);
    }

    [Fact]
    public async Task SearchAsync_DoesNotRetryNonTransientFailures()
    {
        var provider = new CountingThrowingSearchProvider(
            "Provider A",
            new SearchProviderException("Bad request."));
        var service = CreateService(
            new SearchProvidersOptions
            {
                RetryCount = 5,
                RetryDelayMinMilliseconds = 0,
                RetryDelayMaxMilliseconds = 0,
                MaxConcurrentWordsPerProvider = 4
            },
            provider);

        var result = await service.SearchAsync("hello", CancellationToken.None);

        var providerResult = result.Results.Single();

        Assert.False(providerResult.IsSuccess);
        Assert.Equal(["hello"], providerResult.FailedWords);
        Assert.Empty(providerResult.RetriedWords);
        Assert.Empty(result.Diagnostics.RetriedWords);
        Assert.Equal(1, provider.Attempts);
    }

    [Fact]
    public async Task SearchAsync_RetriesTransientStatusCodes()
    {
        var provider = new TransientFlakySearchProvider(
            "Provider A",
            failCount: 1,
            hitCount: 7);
        var service = CreateService(
            new SearchProvidersOptions
            {
                RetryCount = 5,
                RetryDelayMinMilliseconds = 0,
                RetryDelayMaxMilliseconds = 0,
                MaxConcurrentWordsPerProvider = 4
            },
            provider);

        var result = await service.SearchAsync("hello", CancellationToken.None);

        var providerResult = result.Results.Single();

        Assert.True(providerResult.IsSuccess);
        Assert.Equal(7, providerResult.TotalHits);
        Assert.Equal(1, providerResult.RetriedWords["hello"]);
        Assert.Equal(2, provider.Attempts);
    }

    [Fact]
    public async Task SearchAsync_SearchesWordsConcurrentlyWithinConfiguredLimit()
    {
        var provider = new ConcurrentSearchProvider("Provider A");
        var service = CreateService(
            new SearchProvidersOptions
            {
                RetryCount = 0,
                RetryDelayMinMilliseconds = 0,
                RetryDelayMaxMilliseconds = 0,
                MaxConcurrentWordsPerProvider = 2
            },
            provider);

        var result = await service.SearchAsync("one two three four", CancellationToken.None);

        Assert.True(result.Results.Single().IsSuccess);
        Assert.Equal(4, result.Results.Single().TotalHits);
        Assert.True(provider.MaxConcurrentObserved > 1);
        Assert.True(provider.MaxConcurrentObserved <= 2);
    }

    [Fact]
    public async Task SearchAsync_InvalidInput_ReturnsValidationErrorsWithoutCallingProviders()
    {
        var provider = new FakeSearchProvider("Provider A", new Dictionary<string, long>());
        var service = CreateService(provider);

        var result = await service.SearchAsync("   ", CancellationToken.None);

        Assert.NotEmpty(result.ValidationErrors);
        Assert.Empty(result.Results);
        Assert.Empty(provider.Queries);
    }

    private static SearchAggregationService CreateService(params ISearchProvider[] providers) =>
        CreateService(
            new SearchProvidersOptions
            {
                RetryCount = 0,
                RetryDelayMinMilliseconds = 0,
                RetryDelayMaxMilliseconds = 0,
                MaxConcurrentWordsPerProvider = 4
            },
            providers);

    private static SearchAggregationService CreateService(
        SearchProvidersOptions options,
        params ISearchProvider[] providers) =>
        new(
            providers,
            new WordParser(),
            NullLogger<SearchAggregationService>.Instance,
            new SearchProviderExecutor(Options.Create(options)));

    private sealed class FakeSearchProvider : ISearchProvider
    {
        private readonly IReadOnlyDictionary<string, long> _hitCounts;
        private readonly List<string> _queries = [];

        public FakeSearchProvider(string name, IReadOnlyDictionary<string, long> hitCounts)
        {
            Name = name;
            _hitCounts = hitCounts;
        }

        public string Name { get; }

        public IReadOnlyList<string> Queries => _queries;

        public Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken)
        {
            _queries.Add(query);
            return Task.FromResult(_hitCounts[query]);
        }
    }

    private sealed class ThrowingSearchProvider : ISearchProvider
    {
        public ThrowingSearchProvider(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Provider failed.");
    }

    private sealed class TimeoutSearchProvider : ISearchProvider
    {
        public TimeoutSearchProvider(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken) =>
            throw new TaskCanceledException("Provider timed out.");
    }

    private sealed class TransientThrowingSearchProvider : ISearchProvider
    {
        public TransientThrowingSearchProvider(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken) =>
            throw new SearchProviderException("Provider failed.", isTransient: true);
    }

    private sealed class PartiallyFailingSearchProvider : ISearchProvider
    {
        private readonly IReadOnlyDictionary<string, long> _hitCounts;
        private readonly string _failedWord;

        public PartiallyFailingSearchProvider(
            string name,
            IReadOnlyDictionary<string, long> hitCounts,
            string failedWord)
        {
            Name = name;
            _hitCounts = hitCounts;
            _failedWord = failedWord;
        }

        public string Name { get; }

        public Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken)
        {
            if (query == _failedWord)
            {
                throw new InvalidOperationException("Word failed.");
            }

            return Task.FromResult(_hitCounts[query]);
        }
    }

    private sealed class TransientFlakySearchProvider : ISearchProvider
    {
        private readonly int _failCount;
        private readonly long _hitCount;

        public TransientFlakySearchProvider(string name, int failCount, long hitCount)
        {
            Name = name;
            _failCount = failCount;
            _hitCount = hitCount;
        }

        public string Name { get; }

        public int Attempts { get; private set; }

        public Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken)
        {
            Attempts++;
            if (Attempts <= _failCount)
            {
                throw new SearchProviderException("Temporary failure.", isTransient: true);
            }

            return Task.FromResult(_hitCount);
        }
    }

    private sealed class CountingThrowingSearchProvider : ISearchProvider
    {
        private readonly Exception _exception;

        public CountingThrowingSearchProvider(string name, Exception exception)
        {
            Name = name;
            _exception = exception;
        }

        public string Name { get; }

        public int Attempts { get; private set; }

        public Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken)
        {
            Attempts++;
            throw _exception;
        }
    }

    private sealed class ConcurrentSearchProvider : ISearchProvider
    {
        private int _currentConcurrent;

        public ConcurrentSearchProvider(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public int MaxConcurrentObserved { get; private set; }

        public async Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken)
        {
            var current = Interlocked.Increment(ref _currentConcurrent);
            MaxConcurrentObserved = Math.Max(MaxConcurrentObserved, current);

            try
            {
                await Task.Delay(50, cancellationToken);
                return 1;
            }
            finally
            {
                Interlocked.Decrement(ref _currentConcurrent);
            }
        }
    }
}
