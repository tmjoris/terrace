namespace Terrace.Api.Matches;

/// <summary>
/// How long fetched data stays fresh. The free football-data.org plan allows
/// 10 requests a minute, so we only refresh often when a score can change.
/// </summary>
public static class CachePolicy
{
    public static readonly TimeSpan LiveTtl = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan QuietTtl = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan KickOffWindow = TimeSpan.FromMinutes(10);

    /// <summary>After a failed refresh, wait this long before asking the provider again.</summary>
    public static readonly TimeSpan FailureBackOff = TimeSpan.FromSeconds(30);

    public static TimeSpan FreshFor(IEnumerable<MatchView> matches, DateTimeOffset now)
    {
        foreach (var m in matches)
        {
            if (m.Phase == MatchPhase.Live)
                return LiveTtl;
            // A game about to start will flip to live soon; don't sit on a 10 minute cache through kick-off.
            if (m.Phase == MatchPhase.Upcoming && m.KickOff - now <= KickOffWindow)
                return LiveTtl;
        }
        return QuietTtl;
    }

    /// <summary>Tells the browser how often to poll: only while something is live.</summary>
    public static int? PollAfterSeconds(IEnumerable<MatchView> matches) =>
        matches.Any(m => m.Phase == MatchPhase.Live) ? (int)LiveTtl.TotalSeconds : null;
}
