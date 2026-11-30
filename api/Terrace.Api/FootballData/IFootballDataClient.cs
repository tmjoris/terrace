namespace Terrace.Api.FootballData;

/// <summary>
/// Where match data comes from. The real implementation calls football-data.org;
/// the sample one generates fixtures locally so the app runs without an API key;
/// tests use a hand-written fake.
///
/// There is deliberately no "get one match" call: match pages are served from the
/// cached competition list, which keeps us well inside the free plan's rate limit.
/// </summary>
public interface IFootballDataClient
{
    /// <summary>All matches this season for a competition code such as "PL".</summary>
    Task<UpstreamMatchList> GetMatchesAsync(string competitionCode, CancellationToken ct);
}
