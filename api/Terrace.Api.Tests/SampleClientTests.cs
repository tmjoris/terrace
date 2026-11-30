using Microsoft.Extensions.Time.Testing;
using Terrace.Api.FootballData;

namespace Terrace.Api.Tests;

public class SampleClientTests
{
    [Fact]
    public async Task Live_sample_match_score_follows_the_clock()
    {
        // Goals: home 8', 31', 62'; away 50'. The live match kicks off 5 minutes before each cycle starts.
        var cycleStart = SampleFootballDataClient.LiveKickOff(TestData.Now) + TimeSpan.FromMinutes(5);

        async Task<UpstreamMatch> At(int minutesIntoCycle)
        {
            var client = new SampleFootballDataClient(new FakeTimeProvider(cycleStart.AddMinutes(minutesIntoCycle)));
            var list = await client.GetMatchesAsync("PL", CancellationToken.None);
            return list.Matches.Single(m => m.Id == SampleFootballDataClient.LiveMatchId);
        }

        var (early, halfTime, late, fullTime) = (await At(5), await At(50), await At(80), await At(103));

        Assert.Equal(("IN_PLAY", 1, 0), (early.Status, early.Score.FullTime.Home, early.Score.FullTime.Away));
        Assert.Equal(("PAUSED", 2, 0), (halfTime.Status, halfTime.Score.FullTime.Home, halfTime.Score.FullTime.Away));
        Assert.Equal(("IN_PLAY", 3, 1), (late.Status, late.Score.FullTime.Home, late.Score.FullTime.Away));
        Assert.Equal(("FINISHED", "HOME_TEAM"), (fullTime.Status, fullTime.Score.Winner));
    }
}
