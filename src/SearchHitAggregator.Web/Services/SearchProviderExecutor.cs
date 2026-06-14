using Microsoft.Extensions.Options;
using SearchHitAggregator.Web.Configuration;

namespace SearchHitAggregator.Web.Services;

public sealed class SearchProviderExecutor : ISearchProviderExecutor
{
    private readonly SearchProvidersOptions _options;

    public SearchProviderExecutor(IOptions<SearchProvidersOptions> options)
    {
        _options = options.Value;
    }

    public async Task<IReadOnlyList<SearchWordOutcome>> SearchAsync(
        ISearchProvider provider,
        IReadOnlyList<string> words,
        CancellationToken cancellationToken)
    {
        using var semaphore = new SemaphoreSlim(_options.MaxConcurrentWordsPerProvider);
        var wordTasks = words.Select(word => SearchWordAsync(provider, word, semaphore, cancellationToken));

        return await Task.WhenAll(wordTasks);
    }

    private async Task<SearchWordOutcome> SearchWordAsync(
        ISearchProvider provider,
        string word,
        SemaphoreSlim semaphore,
        CancellationToken cancellationToken)
    {
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            var result = await GetHitCountWithRetriesAsync(provider, word, cancellationToken);
            return SearchWordOutcome.Success(word, result.HitCount, result.RetryCount);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (SearchWordFailedException exception)
        {
            return SearchWordOutcome.Failure(word, exception.RetryCount, exception.OriginalException);
        }
        finally
        {
            semaphore.Release();
        }
    }

    private async Task<SearchWordResult> GetHitCountWithRetriesAsync(
        ISearchProvider provider,
        string word,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var hitCount = await provider.GetHitCountAsync(word, cancellationToken);
                return new SearchWordResult(hitCount, attempt);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception) when (attempt < _options.RetryCount && IsTransient(exception))
            {
                var delayMilliseconds = GetRetryDelayMilliseconds();
                if (delayMilliseconds > 0)
                {
                    await Task.Delay(delayMilliseconds, cancellationToken);
                }
            }
            catch (Exception exception)
            {
                throw new SearchWordFailedException(attempt, exception);
            }
        }
    }

    private static bool IsTransient(Exception exception)
    {
        if (exception is TaskCanceledException or TimeoutException or HttpRequestException)
        {
            return true;
        }

        if (exception is SearchProviderException providerException)
        {
            if (providerException.IsTransient.HasValue)
            {
                return providerException.IsTransient.Value;
            }

            if (providerException.StatusCode.HasValue)
            {
                var statusCode = (int)providerException.StatusCode.Value;
                return statusCode == StatusCodes.Status429TooManyRequests || statusCode >= 500;
            }
        }

        return false;
    }

    private int GetRetryDelayMilliseconds()
    {
        var min = Math.Min(_options.RetryDelayMinMilliseconds, _options.RetryDelayMaxMilliseconds);
        var max = Math.Max(_options.RetryDelayMinMilliseconds, _options.RetryDelayMaxMilliseconds);

        return Random.Shared.Next(min, max + 1);
    }

    private sealed record SearchWordResult(long HitCount, int RetryCount);

    private sealed class SearchWordFailedException : Exception
    {
        public SearchWordFailedException(int retryCount, Exception innerException)
            : base("Search word failed after retries.", innerException)
        {
            RetryCount = retryCount;
            OriginalException = innerException;
        }

        public int RetryCount { get; }

        public Exception OriginalException { get; }
    }
}
