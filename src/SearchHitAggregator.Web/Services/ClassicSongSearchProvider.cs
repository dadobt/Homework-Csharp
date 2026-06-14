using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SearchHitAggregator.Web.Configuration;

namespace SearchHitAggregator.Web.Services;

public sealed class ClassicSongSearchProvider : ISearchProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly HttpClient _httpClient;
    private readonly SearchProviderOptions _options;

    public ClassicSongSearchProvider(HttpClient httpClient, IOptions<SearchProvidersOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value.ClassicSong;
    }

    public string Name => "ClassicSong";

    public async Task<long> GetHitCountAsync(string query, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/ClassicSongSearchEngine");
        request.Headers.Add("X-Api-Token", _options.ApiToken);
        request.Content = new StringContent(
            JsonSerializer.Serialize(new SearchRequest(query), JsonOptions),
            Encoding.UTF8,
            "application/json");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new SearchProviderException($"{Name} returned HTTP {(int)response.StatusCode}.", response.StatusCode);
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        return SearchHitCountParser.Parse(json, Name);
    }

    private sealed record SearchRequest(string Query);
}
