using Microsoft.Extensions.Options;
using SearchHitAggregator.Web.Configuration;

namespace SearchHitAggregator.Web.Services;

public sealed class AltavistaSearchProvider : ISearchProvider
{
    private readonly HttpClient _httpClient;
    private readonly SearchProviderOptions _options;

    public AltavistaSearchProvider(HttpClient httpClient, IOptions<SearchProvidersOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value.Altavista;
    }

    public string Name => "Altavista";

    public async Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/AltavistaSearchEngine?query={Uri.EscapeDataString(query)}");
        request.Headers.Add("X-Api-Token", _options.ApiToken);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new SearchProviderException($"{Name} returned HTTP {(int)response.StatusCode}.", response.StatusCode);
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        return SearchHitCountParser.Parse(json, Name);
    }
}
