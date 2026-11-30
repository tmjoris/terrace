using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Terrace.Api.FootballData;
using Terrace.Api.Matches;
using static Terrace.Api.Tests.TestData;

namespace Terrace.Api.Tests;

public class MatchFeedTests
{
    private readonly FakeTimeProvider _clock = new(Now);
    private readonly FakeFootballDataClient _upstream = new();
    private readonly MatchFeed _feed;

    public MatchFeedTests()
    {
        _upstream.Matches = [Match(1, "FINISHED", Now.AddDays(-1), home: 2, away: 1)];
        _feed = new MatchFeed(_upstream, _clock, NullLogger<MatchFeed>.Instance);
    }

    private Task<Snapshot> Get() => _feed.GetCompetitionAsync("PL", CancellationToken.None);

    [Fact]
    public async Task Caches_for_the_cache_period_then_refreshes()
    {
        await Get();
        _clock.Advance(TimeSpan.FromMinutes(5));
        await Get();
        Assert.Equal(1, _upstream.Calls);

        _clock.Advance(CachePolicy.QuietTtl);
        await Get();
        Assert.Equal(2, _upstream.Calls);
    }

    [Fact]
    public async Task Serves_the_last_good_data_marked_stale_when_the_provider_fails()
    {
        var first = await Get();
        _clock.Advance(CachePolicy.QuietTtl + TimeSpan.FromSeconds(1));
        _upstream.Fail = true;

        var second = await Get();

        Assert.True(second.Stale);
        Assert.Equal(first.FetchedAt, second.FetchedAt);   // so the UI can say how old it is
        Assert.Single(second.Matches);
    }

    [Fact]
    public async Task Backs_off_after_a_failure_then_recovers()
    {
        await Get();
        _clock.Advance(CachePolicy.QuietTtl + TimeSpan.FromSeconds(1));
        _upstream.Fail = true;

        await Get();                                       // fails: call 2
        _clock.Advance(TimeSpan.FromSeconds(10));
        await Get();                                       // inside back-off: no call
        Assert.Equal(2, _upstream.Calls);

        _clock.Advance(CachePolicy.FailureBackOff);
        _upstream.Fail = false;
        var recovered = await Get();                       // back-off over: call 3 succeeds
        Assert.Equal(3, _upstream.Calls);
        Assert.False(recovered.Stale);
    }

    [Fact]
    public async Task Fails_when_the_provider_is_down_and_nothing_is_cached()
    {
        _upstream.Fail = true;

        await Assert.ThrowsAsync<UpstreamUnavailableException>(Get);
    }

    [Fact]
    public async Task Concurrent_requests_on_an_empty_cache_share_one_provider_call()
    {
        _upstream.Hold = new TaskCompletionSource();

        var requests = Enumerable.Range(0, 20).Select(_ => Get()).ToList();
        _upstream.Hold.SetResult();
        await Task.WhenAll(requests);

        Assert.Equal(1, _upstream.Calls);
    }
}
