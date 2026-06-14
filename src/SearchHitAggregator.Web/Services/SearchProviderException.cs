using System.Net;

namespace SearchHitAggregator.Web.Services;

public sealed class SearchProviderException : Exception
{
    public SearchProviderException(string message)
        : base(message)
    {
    }

    public SearchProviderException(string message, HttpStatusCode statusCode)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public SearchProviderException(string message, bool isTransient)
        : base(message)
    {
        IsTransient = isTransient;
    }

    public SearchProviderException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public HttpStatusCode? StatusCode { get; }

    public bool? IsTransient { get; }
}
