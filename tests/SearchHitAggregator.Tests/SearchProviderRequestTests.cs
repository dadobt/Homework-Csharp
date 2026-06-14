using System.Net;
using Microsoft.Extensions.Options;
using SearchHitAggregator.Web.Configuration;
using SearchHitAggregator.Web.Services;

namespace SearchHitAggregator.Tests;

public sealed class SearchProviderRequestTests
{
    [Fact]
    public async Task AltavistaSearchProvider_SendsGetRequestWithEncodedQueryAndToken()
    {
        HttpRequestMessage? capturedRequest = null;
        var provider = new AltavistaSearchProvider(
            CreateHttpClient(request =>
            {
                capturedRequest = request;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"hits\":12}")
                });
            }),
            CreateOptions());

        var result = await provider.GetHitCountAsync("hello world", CancellationToken.None);

        Assert.Equal(12, result);
        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Get, capturedRequest.Method);
        Assert.Equal("/api/AltavistaSearchEngine?query=hello%20world", capturedRequest.RequestUri?.PathAndQuery);
        Assert.True(capturedRequest.Headers.TryGetValues("X-Api-Token", out var tokens));
        Assert.Equal("altavista-token", tokens.Single());
    }

    [Fact]
    public async Task ClassicSongSearchProvider_SendsPostRequestWithJsonBodyAndToken()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;
        var provider = new ClassicSongSearchProvider(
            CreateHttpClient(async request =>
            {
                capturedRequest = request;
                capturedBody = request.Content is null
                    ? null
                    : await request.Content.ReadAsStringAsync();

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"totalHits\":34}")
                };
            }),
            CreateOptions());

        var result = await provider.GetHitCountAsync("hello", CancellationToken.None);

        Assert.Equal(34, result);
        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Post, capturedRequest.Method);
        Assert.Equal("/api/ClassicSongSearchEngine", capturedRequest.RequestUri?.PathAndQuery);
        Assert.Contains("\"query\":\"hello\"", capturedBody);
        Assert.True(capturedRequest.Headers.TryGetValues("X-Api-Token", out var tokens));
        Assert.Equal("classic-token", tokens.Single());
    }

    private static HttpClient CreateHttpClient(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) =>
        new(new FakeHttpMessageHandler(handler))
        {
            BaseAddress = new Uri("https://example.test/")
        };

    private static IOptions<SearchProvidersOptions> CreateOptions() =>
        Options.Create(new SearchProvidersOptions
        {
            Altavista = new SearchProviderOptions
            {
                BaseUrl = "https://example.test",
                ApiToken = "altavista-token",
                TimeoutSeconds = 5
            },
            ClassicSong = new SearchProviderOptions
            {
                BaseUrl = "https://example.test",
                ApiToken = "classic-token",
                TimeoutSeconds = 5
            }
        });

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _handler;

        public FakeHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            _handler(request);
    }
}
