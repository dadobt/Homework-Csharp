using System.Net;
using Microsoft.Extensions.Options;
using SearchHitAggregator.Web.Configuration;
using SearchHitAggregator.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services
    .AddOptions<SearchProvidersOptions>()
    .Bind(builder.Configuration.GetSection(SearchProvidersOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<SearchInputOptions>()
    .Bind(builder.Configuration.GetSection(SearchInputOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton<IWordParser, WordParser>();
builder.Services.AddScoped<ISearchAggregationService, SearchAggregationService>();
builder.Services.AddScoped<ISearchProviderExecutor, SearchProviderExecutor>();

AddSearchProvider<AltavistaSearchProvider>(builder, options => options.Altavista);
AddSearchProvider<ClassicSongSearchProvider>(builder, options => options.ClassicSong);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
return;

static SocketsHttpHandler CreateProviderHandler() => new()
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    MaxConnectionsPerServer = 20,
    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
};

static void AddSearchProvider<TProvider>(
    WebApplicationBuilder builder,
    Func<SearchProvidersOptions, SearchProviderOptions> selectOptions)
    where TProvider : class, ISearchProvider
{
    builder.Services.AddHttpClient<TProvider>((serviceProvider, client) =>
        {
            var options = selectOptions(
                serviceProvider.GetRequiredService<IOptions<SearchProvidersOptions>>().Value);
            client.BaseAddress = new Uri(options.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        })
        .ConfigurePrimaryHttpMessageHandler(CreateProviderHandler);

    builder.Services.AddScoped<ISearchProvider>(serviceProvider =>
        serviceProvider.GetRequiredService<TProvider>());
}
