using Terrace.Api.FootballData;

namespace Terrace.Api.Tests;

public static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    public static UpstreamMatch Match(int id, string status, DateTimeOffset kickOff,
                                      int homeId = 1, int awayId = 2, int? home = null, int? away = null) =>
        new(id, kickOff, status, Matchday: 14,
            new UpstreamTeam(homeId, $"Team {homeId}", $"T{homeId}", $"T{homeId:00}"),
            new UpstreamTeam(awayId, $"Team {awayId}", $"T{awayId}", $"T{awayId:00}"),
            new UpstreamScore(null, new UpstreamGoals(home, away), new UpstreamGoals(null, null)));
}

/// <summary>A data provider we control: count calls, return what we choose, or fail on demand.</summary>
public class FakeFootballDataClient : IFootballDataClient
{
    public List<UpstreamMatch> Matches { get; set; } = [];
    public bool Fail { get; set; }

    private int _calls;
    public int Calls => _calls;

    /// <summary>When set, calls wait on this so a test can hold several requests in flight at once.</summary>
    public TaskCompletionSource? Hold { get; set; }

    public async Task<UpstreamMatchList> GetMatchesAsync(string competitionCode, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);
        if (Hold is not null)
            await Hold.Task;
        if (Fail)
            throw new UpstreamUnavailableException("fake outage");
        return new UpstreamMatchList([.. Matches]);
    }
}
