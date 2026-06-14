using System.Net;
using Microsoft.Extensions.Options;
using SearchHitAggregator.Web.Configuration;
using SearchHitAggregator.Web.Services;

namespace SearchHitAggregator.Tests;

public sealed class SearchProviderExecutorTests
{
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task SearchAsync_RetriesRetryableStatusCodes(HttpStatusCode statusCode)
    {
        var provider = new SequenceSearchProvider(
            new SearchProviderException("Transient HTTP failure.", statusCode),
            10);
        var executor = CreateExecutor(retryCount: 2);

        var results = await executor.SearchAsync(provider, ["hello"], CancellationToken.None);

        var result = Assert.Single(results);
        Assert.False(result.IsFailure);
        Assert.Equal(10, result.HitCount);
        Assert.Equal(1, result.RetryCount);
        Assert.Equal(2, provider.Attempts);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task SearchAsync_DoesNotRetryNonRetryableStatusCodes(HttpStatusCode statusCode)
    {
        var provider = new SequenceSearchProvider(
            new SearchProviderException("Permanent HTTP failure.", statusCode),
            10);
        var executor = CreateExecutor(retryCount: 2);

        var results = await executor.SearchAsync(provider, ["hello"], CancellationToken.None);

        var result = Assert.Single(results);
        Assert.True(result.IsFailure);
        Assert.IsType<SearchProviderException>(result.Exception);
        Assert.Equal(0, result.RetryCount);
        Assert.Equal(1, provider.Attempts);
    }

    [Theory]
    [MemberData(nameof(RetryableExceptions))]
    public async Task SearchAsync_RetriesRetryableExceptions(Exception exception)
    {
        var provider = new SequenceSearchProvider(exception, 10);
        var executor = CreateExecutor(retryCount: 2);

        var results = await executor.SearchAsync(provider, ["hello"], CancellationToken.None);

        var result = Assert.Single(results);
        Assert.False(result.IsFailure);
        Assert.Equal(10, result.HitCount);
        Assert.Equal(1, result.RetryCount);
        Assert.Equal(2, provider.Attempts);
    }

    [Fact]
    public async Task SearchAsync_ExhaustsRetriesAndReturnsFailure()
    {
        var provider = new AlwaysThrowingSearchProvider(
            new SearchProviderException("Transient failure.", isTransient: true));
        var executor = CreateExecutor(retryCount: 3);

        var results = await executor.SearchAsync(provider, ["hello"], CancellationToken.None);

        var result = Assert.Single(results);
        Assert.True(result.IsFailure);
        Assert.Equal(3, result.RetryCount);
        Assert.Equal(4, provider.Attempts);
    }

    [Fact]
    public async Task SearchAsync_PropagatesCallerCancellation()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();
        var provider = new SuccessfulSearchProvider();
        var executor = CreateExecutor(retryCount: 3);

        var exception = await Record.ExceptionAsync(() =>
            executor.SearchAsync(provider, ["hello"], cancellationTokenSource.Token));

        Assert.IsAssignableFrom<OperationCanceledException>(exception);
    }

    [Fact]
    public async Task SearchAsync_HandlesProviderTimeoutAsRetryableFailureWhenNotCallerCanceled()
    {
        var provider = new AlwaysThrowingSearchProvider(new TaskCanceledException("Provider timed out."));
        var executor = CreateExecutor(retryCount: 2);

        var results = await executor.SearchAsync(provider, ["hello"], CancellationToken.None);

        var result = Assert.Single(results);
        Assert.True(result.IsFailure);
        Assert.Equal(2, result.RetryCount);
        Assert.Equal(3, provider.Attempts);
    }

    [Fact]
    public async Task SearchAsync_RespectsMaxConcurrentWordsPerProvider()
    {
        var provider = new ConcurrentSearchProvider();
        var executor = CreateExecutor(retryCount: 0, maxConcurrency: 2);

        var results = await executor.SearchAsync(
            provider,
            ["one", "two", "three", "four"],
            CancellationToken.None);

        Assert.All(results, result => Assert.False(result.IsFailure));
        Assert.True(provider.MaxConcurrentObserved > 1);
        Assert.True(provider.MaxConcurrentObserved <= 2);
    }

    public static TheoryData<Exception> RetryableExceptions() =>
        new()
        {
            new HttpRequestException("Network failure."),
            new TimeoutException("Timeout."),
            new TaskCanceledException("Provider timeout."),
            new SearchProviderException("Explicit transient.", isTransient: true)
        };

    private static SearchProviderExecutor CreateExecutor(int retryCount, int maxConcurrency = 4) =>
        new(Options.Create(new SearchProvidersOptions
        {
            RetryCount = retryCount,
            RetryDelayMinMilliseconds = 0,
            RetryDelayMaxMilliseconds = 0,
            MaxConcurrentWordsPerProvider = maxConcurrency
        }));

    private sealed class SequenceSearchProvider : ISearchProvider
    {
        private readonly Queue<object> _results;

        public SequenceSearchProvider(params object[] results)
        {
            _results = new Queue<object>(results);
        }

        public string Name => "Sequence";

        public int Attempts { get; private set; }

        public Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken)
        {
            Attempts++;
            var result = _results.Dequeue();

            if (result is Exception exception)
            {
                throw exception;
            }

            return Task.FromResult((long)(int)result);
        }
    }

    private sealed class AlwaysThrowingSearchProvider : ISearchProvider
    {
        private readonly Exception _exception;

        public AlwaysThrowingSearchProvider(Exception exception)
        {
            _exception = exception;
        }

        public string Name => "AlwaysThrowing";

        public int Attempts { get; private set; }

        public Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken)
        {
            Attempts++;
            throw _exception;
        }
    }

    private sealed class SuccessfulSearchProvider : ISearchProvider
    {
        public string Name => "Successful";

        public Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken) =>
            Task.FromResult(1L);
    }

    private sealed class ConcurrentSearchProvider : ISearchProvider
    {
        private int _currentConcurrent;

        public string Name => "Concurrent";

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
