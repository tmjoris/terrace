using System.Collections.Concurrent;
using Terrace.Api.FootballData;

namespace Terrace.Api.Matches;

public record Snapshot(IReadOnlyList<MatchView> Matches, DateTimeOffset FetchedAt, bool Stale);

/// <summary>
/// Sits between our endpoints and the data provider.
///
///  - One provider call per competition per cache period, however many fans are asking.
///  - Concurrent requests on an empty or expired cache wait for a single refresh
///    instead of all calling the provider at once.
///  - If the provider fails, the last good data is served marked as stale, and we
///    back off for a while instead of hammering a service that is already struggling.
/// </summary>
public class MatchFeed(IFootballDataClient client, TimeProvider clock, ILogger<MatchFeed> logger)
{
    private sealed record Entry(
        IReadOnlyList<MatchView> Matches, DateTimeOffset FetchedAt,
        DateTimeOffset FreshUntil, DateTimeOffset? BackOffUntil);

    private readonly ConcurrentDictionary<string, Entry> _entries = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new();

    public async Task<Snapshot> GetCompetitionAsync(string code, CancellationToken ct)
    {
        if (TryCached(code, out var cached))
            return cached;

        var gate = _gates.GetOrAdd(code, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            // Someone else may have refreshed while we were waiting for the gate.
            if (TryCached(code, out cached))
                return cached;

            return await RefreshAsync(code, ct);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<Snapshot> RefreshAsync(string code, CancellationToken ct)
    {
        try
        {
            var upstream = await client.GetMatchesAsync(code, ct);
            var now = clock.GetUtcNow();
            var matches = upstream.Matches.Select(MatchMapper.ToView).ToList();
            _entries[code] = new Entry(matches, now, now + CachePolicy.FreshFor(matches, now), BackOffUntil: null);
            return new Snapshot(matches, now, Stale: false);
        }
        catch (UpstreamUnavailableException e) when (_entries.TryGetValue(code, out var last))
        {
            logger.LogWarning(e, "Serving stale {Code} data from {FetchedAt}", code, last.FetchedAt);
            _entries[code] = last with { BackOffUntil = clock.GetUtcNow() + CachePolicy.FailureBackOff };
            return new Snapshot(last.Matches, last.FetchedAt, Stale: true);
        }
        // With nothing cached, UpstreamUnavailableException propagates and the endpoint returns 503.
    }

    private bool TryCached(string code, out Snapshot snapshot)
    {
        var now = clock.GetUtcNow();
        if (_entries.TryGetValue(code, out var e))
        {
            if (now < e.FreshUntil)
            {
                snapshot = new Snapshot(e.Matches, e.FetchedAt, Stale: false);
                return true;
            }
            if (e.BackOffUntil is { } until && now < until)
            {
                snapshot = new Snapshot(e.Matches, e.FetchedAt, Stale: true);
                return true;
            }
        }
        snapshot = null!;
        return false;
    }
}
