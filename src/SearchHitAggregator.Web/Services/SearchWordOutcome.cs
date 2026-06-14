namespace SearchHitAggregator.Web.Services;

public sealed record SearchWordOutcome(
    string Word,
    long HitCount,
    int RetryCount,
    Exception? Exception)
{
    public bool IsFailure => Exception is not null;

    public static SearchWordOutcome Success(string word, long hitCount, int retryCount) =>
        new(word, hitCount, retryCount, null);

    public static SearchWordOutcome Failure(string word, int retryCount, Exception exception) =>
        new(word, 0, retryCount, exception);
}
