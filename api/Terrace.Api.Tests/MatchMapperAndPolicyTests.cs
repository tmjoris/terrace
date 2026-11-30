using Terrace.Api.Matches;
using static Terrace.Api.Tests.TestData;

namespace Terrace.Api.Tests;

public class MatchMapperAndPolicyTests
{
    [Fact]
    public void Maps_provider_statuses_to_what_a_fan_cares_about()
    {
        Assert.Equal(MatchPhase.Upcoming, MatchMapper.PhaseOf("TIMED"));
        Assert.Equal(MatchPhase.Live, MatchMapper.PhaseOf("IN_PLAY"));
        Assert.Equal(MatchPhase.Live, MatchMapper.PhaseOf("PAUSED"));        // half-time is still live
        Assert.Equal(MatchPhase.Finished, MatchMapper.PhaseOf("FINISHED"));
        Assert.Equal(MatchPhase.Off, MatchMapper.PhaseOf("POSTPONED"));
        Assert.Equal(MatchPhase.Off, MatchMapper.PhaseOf("SOMETHING_NEW"));  // unknown codes don't crash
    }

    [Fact]
    public void Groups_and_orders_fixtures()
    {
        var matches = new[]
        {
            Match(1, "FINISHED", Now.AddDays(-7), home: 1, away: 0),
            Match(2, "FINISHED", Now.AddDays(-1), home: 2, away: 2),
            Match(3, "IN_PLAY", Now.AddMinutes(-20), home: 0, away: 0),
            Match(4, "TIMED", Now.AddDays(3)),
            Match(5, "TIMED", Now.AddDays(1)),
            Match(6, "POSTPONED", Now.AddDays(2)),
        }.Select(MatchMapper.ToView);

        var grouped = MatchMapper.Group("PL", matches, Now, stale: false);

        Assert.Equal(new[] { 3 }, grouped.Live.Select(m => m.Id));
        Assert.Equal(new[] { 5, 4 }, grouped.Upcoming.Select(m => m.Id));   // soonest first
        Assert.Equal(new[] { 2, 1 }, grouped.Results.Select(m => m.Id));    // newest first
        Assert.Equal(new[] { 6 }, grouped.Other.Select(m => m.Id));
        Assert.Equal(30, grouped.PollAfterSeconds);                         // something is live
    }

    [Fact]
    public void Cache_is_short_only_when_a_score_can_change()
    {
        MatchView View(string status, DateTimeOffset kickOff) => MatchMapper.ToView(Match(1, status, kickOff));

        Assert.Equal(CachePolicy.LiveTtl, CachePolicy.FreshFor([View("IN_PLAY", Now)], Now));
        Assert.Equal(CachePolicy.LiveTtl, CachePolicy.FreshFor([View("TIMED", Now.AddMinutes(5))], Now));
        Assert.Equal(CachePolicy.QuietTtl,
            CachePolicy.FreshFor([View("FINISHED", Now.AddDays(-1)), View("TIMED", Now.AddDays(2))], Now));
    }
}
