using System.Text.Json;

namespace Terrace.Api.FootballData;

/// <summary>
/// Calls football-data.org. Takes IHttpClientFactory rather than an HttpClient so a
/// long-lived singleton still gets pooled, regularly recycled connections.
/// </summary>
public class HttpFootballDataClient(IHttpClientFactory factory, ILogger<HttpFootballDataClient> logger)
    : IFootballDataClient
{
    public const string ClientName = "football-data";
    public const string BaseAddress = "https://api.football-data.org/v4/";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<UpstreamMatchList> GetMatchesAsync(string competitionCode, CancellationToken ct)
    {
        var path = $"competitions/{Uri.EscapeDataString(competitionCode)}/matches";
        var http = factory.CreateClient(ClientName);

        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(path, ct);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            // A TaskCanceledException we didn't ask for means HttpClient's timeout fired.
            logger.LogWarning(e, "football-data.org request failed: {Path}", path);
            throw new UpstreamUnavailableException("The live data provider could not be reached.", e);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                // 429 = over the free plan's 10 requests a minute; 403 = bad key or competition not on the plan.
                logger.LogWarning("football-data.org returned {Status} for {Path}", (int)response.StatusCode, path);
                throw new UpstreamUnavailableException($"The live data provider returned {(int)response.StatusCode}.");
            }

            try
            {
                await using var body = await response.Content.ReadAsStreamAsync(ct);
                return await JsonSerializer.DeserializeAsync<UpstreamMatchList>(body, Json, ct)
                       ?? new UpstreamMatchList([]);
            }
            catch (JsonException e)
            {
                throw new UpstreamUnavailableException("The live data provider sent a response we couldn't read.", e);
            }
        }
    }
}
