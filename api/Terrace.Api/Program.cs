using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Terrace.Api;
using Terrace.Api.FootballData;
using Terrace.Api.Matches;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<TerraceOptions>(builder.Configuration.GetSection("Terrace"));
builder.Services.AddSingleton(TimeProvider.System);

// No API key means sample mode: the app still runs end to end with made-up fixtures.
// Set the key with:  dotnet user-secrets set "FootballData:ApiKey" "<your key>"
var apiKey = builder.Configuration["FootballData:ApiKey"];
var sampleData = string.IsNullOrWhiteSpace(apiKey);

if (sampleData)
{
    builder.Services.AddSingleton<IFootballDataClient, SampleFootballDataClient>();
    builder.Services.AddSingleton(new CompetitionCatalog(true,
        [new CompetitionOption(SampleFootballDataClient.CompetitionCode, "Sample League")]));
}
else
{
    builder.Services.AddHttpClient(HttpFootballDataClient.ClientName, http =>
    {
        http.BaseAddress = new Uri(HttpFootballDataClient.BaseAddress);
        http.DefaultRequestHeaders.Add("X-Auth-Token", apiKey);
        http.Timeout = TimeSpan.FromSeconds(8);
    });
    builder.Services.AddSingleton<IFootballDataClient, HttpFootballDataClient>();
    builder.Services.AddSingleton(sp =>
        new CompetitionCatalog(false, sp.GetRequiredService<IOptions<TerraceOptions>>().Value.Competitions));
}

builder.Services.AddSingleton<MatchFeed>();

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var app = builder.Build();

if (sampleData)
    app.Logger.LogWarning("No FootballData:ApiKey configured: serving built-in SAMPLE data, not real fixtures.");

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseDefaultFiles();   // In the container the built React app is served from wwwroot.
app.UseStaticFiles();

app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapTerraceEndpoints();

app.Run();

public partial class Program;
