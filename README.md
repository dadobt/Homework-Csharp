# SearchHitAggregator

SearchHitAggregator is an ASP.NET Core MVC application that accepts one or more search words, queries configured upstream search providers, and displays total hit counts per provider.

The app is built to tolerate flaky upstream providers: searches can return partial results, failed words are shown, and transient provider failures are retried with jittered backoff.

## Requirements

- .NET SDK 10.0.300 or compatible SDK
- Visual Studio 2022, Rider, or the .NET CLI
- Internet access when calling the real upstream search APIs

The web and test projects target `net8.0`.

## Project Structure

```text
SearchHitAggregator.sln
src/
  SearchHitAggregator.Web/
    Controllers/        MVC controllers
    Models/             Request, page, result, and diagnostics view models
    Configuration/      Options bound from appsettings
    Services/           Search providers, aggregation, retries, parsing
    Views/              Razor views
tests/
  SearchHitAggregator.Tests/
    Unit tests for parsing, providers, aggregation, executor, and controller behavior
```

## Run

Open the URL printed by `dotnet run`, enter words such as:

```text
hello world
```

The page shows:

- searched words
- retried words, for example `hello (2)`
- total hits per provider
- partial totals if some words fail
- failed word names when partial results are shown

## Build

```powershell
dotnet build SearchHitAggregator.sln
```

## Test

```powershell
dotnet test SearchHitAggregator.sln
```

If the web app is running under IIS Express and locks the output DLL, use an alternate artifacts path:

```powershell
dotnet test SearchHitAggregator.sln --artifacts-path .\artifacts
```

## Configuration

Settings are in:

- `src/SearchHitAggregator.Web/appsettings.json`
- `src/SearchHitAggregator.Web/appsettings.Development.json`

Current configuration shape:

```json
{
  "SearchInput": {
    "MaxWords": 20
  },
  "SearchProviders": {
    "RetryCount": 5,
    "RetryDelayMinMilliseconds": 100,
    "RetryDelayMaxMilliseconds": 1000,
    "MaxConcurrentWordsPerProvider": 4,
    "Altavista": {
      "BaseUrl": "https://...",
      "ApiToken": "...",
      "TimeoutSeconds": 15
    },
    "ClassicSong": {
      "BaseUrl": "https://...",
      "ApiToken": "...",
      "TimeoutSeconds": 15
    }
  }
}
```

### SearchInput

- `MaxWords`: maximum number of words accepted in one search.

### SearchProviders

- `RetryCount`: number of retries for transient failures.
- `RetryDelayMinMilliseconds`: lower bound for random retry delay.
- `RetryDelayMaxMilliseconds`: upper bound for random retry delay.
- `MaxConcurrentWordsPerProvider`: maximum concurrent word lookups per provider.
- `BaseUrl`: upstream API base URL for a provider.
- `ApiToken`: token sent as `X-Api-Token`.
- `TimeoutSeconds`: typed `HttpClient` timeout for that provider.

The API tokens are included because this is a coding assignment. In production, keep secrets in user secrets, environment variables, Azure Key Vault, or another secret store.

## Architecture

The app is split into small responsibilities:

- `HomeController` handles MVC request/response flow and delegates search work.
- `WordParser` trims input, splits on whitespace, preserves repeated words, and validates max word count.
- `SearchAggregationService` coordinates all configured providers and builds the page view model.
- `SearchProviderExecutor` owns word-level concurrency, retry behavior, jittered backoff, and transient failure handling.
- `ISearchProvider` abstracts provider-specific HTTP integrations.
- `AltavistaSearchProvider` calls the Altavista GET endpoint.
- `ClassicSongSearchProvider` calls the ClassicSong POST endpoint.
- `SearchHitCountParser` reads hit counts from supported response shapes.

## Failure Handling

A provider failure does not fail the whole request.

If a word fails for one provider after retries:

- successful word counts are still summed
- the provider row is marked as partial
- the failed word is displayed
- the message shown is:

```text
Showing partial results. Try refreshing for full data
```

Retries are only attempted for transient failures:

- `HttpRequestException`
- `TimeoutException`
- provider timeout represented by `TaskCanceledException`
- HTTP `429`
- HTTP `5xx`
- `SearchProviderException` explicitly marked transient

Non-transient failures, such as bad request, unauthorized, invalid JSON, or unsupported response shape, fail immediately for that word.

## HTTP Connection Management

Outbound HTTP uses `IHttpClientFactory` typed clients.

Each provider client has:

- provider-specific base address
- provider-specific timeout
- `SocketsHttpHandler` pooling
- `PooledConnectionLifetime`
- `MaxConnectionsPerServer`
- GZip and Deflate decompression

## Adding a Provider

To add another provider:

1. Create a class implementing `ISearchProvider`.
2. Add provider options to `SearchProvidersOptions`.
3. Add configuration under `SearchProviders` in appsettings.
4. Register it in `Program.cs` using `AddSearchProvider<TProvider>`.
5. Add request-shape tests and aggregation tests if behavior differs.

## Test Coverage

The test project covers:

- word parsing and max-word validation
- hit-count response parsing
- provider request method, path, body, and token headers
- aggregation and partial result behavior
- retry counts and retry diagnostics
- transient vs non-transient retry handling
- bounded word concurrency
- controller cancellation handling

## Assumptions

- Input is split into individual whitespace-delimited words.
- Each word is searched separately.
- Repeated words are searched repeatedly.
- Results are summed per provider.
- Provider failures are isolated to that provider and word.
- The UI shows hit counts and diagnostics, not individual upstream search results.
- Raw upstream responses and stack traces are never shown in the UI.

## Future Improvements

- Extract transient failure classification into a dedicated policy class.
- Add circuit breaker behavior per provider.
- Add metrics for retry counts, provider latency, and failure rates.
- Add distributed tracing.
- Add caching for repeated queries.
- Add rate limiting.
- Add provider-specific response DTOs instead of a shared generic hit-count parser.
