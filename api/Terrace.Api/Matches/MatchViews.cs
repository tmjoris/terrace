using Terrace.Api.FootballData;

namespace Terrace.Api.Matches;

/// <summary>How a fan thinks about a match, rather than the provider's eight status codes.</summary>
public enum MatchPhase { Upcoming, Live, Finished, Off }

public record TeamView(int Id, string Name, string ShortName);

public record ScoreView(int? Home, int? Away);

public record MatchView(
    int Id, DateTimeOffset KickOff, string Status, MatchPhase Phase, int? Matchday,
    TeamView Home, TeamView Away, ScoreView Score, ScoreView HalfTime, string? Venue);

public record FixturesView(
    string Competition, DateTimeOffset FetchedAt, bool Stale, int? PollAfterSeconds,
    IReadOnlyList<MatchView> Live, IReadOnlyList<MatchView> Upcoming,
    IReadOnlyList<MatchView> Results, IReadOnlyList<MatchView> Other);

public record MatchDetailView(MatchView Match, DateTimeOffset FetchedAt, bool Stale, int? PollAfterSeconds);

public static class MatchMapper
{
    public static MatchPhase PhaseOf(string status) => status switch
    {
        "SCHEDULED" or "TIMED" => MatchPhase.Upcoming,
        "IN_PLAY" or "PAUSED" or "LIVE" => MatchPhase.Live,
        "FINISHED" or "AWARDED" => MatchPhase.Finished,
        _ => MatchPhase.Off, // POSTPONED, SUSPENDED, CANCELLED, or anything new the provider adds
    };

    public static MatchView ToView(UpstreamMatch m) => new(
        m.Id, m.UtcDate, m.Status, PhaseOf(m.Status), m.Matchday,
        ToTeam(m.HomeTeam), ToTeam(m.AwayTeam),
        new ScoreView(m.Score.FullTime.Home, m.Score.FullTime.Away),
        new ScoreView(m.Score.HalfTime.Home, m.Score.HalfTime.Away),
        m.Venue);

    // Cup draws can list a fixture before the teams are known.
    private static TeamView ToTeam(UpstreamTeam t) => new(
        t.Id ?? 0,
        t.Name ?? "To be confirmed",
        t.ShortName ?? t.Name ?? "TBC");

    public static FixturesView Group(string competition, IEnumerable<MatchView> matches,
                                     DateTimeOffset fetchedAt, bool stale)
    {
        var list = matches.ToList();
        return new FixturesView(
            competition, fetchedAt, stale, CachePolicy.PollAfterSeconds(list),
            Live: list.Where(m => m.Phase == MatchPhase.Live).OrderBy(m => m.KickOff).ToList(),
            Upcoming: list.Where(m => m.Phase == MatchPhase.Upcoming).OrderBy(m => m.KickOff).ToList(),
            Results: list.Where(m => m.Phase == MatchPhase.Finished).OrderByDescending(m => m.KickOff).ToList(),
            Other: list.Where(m => m.Phase == MatchPhase.Off).OrderBy(m => m.KickOff).ToList());
    }

    public static bool Involves(this MatchView m, int teamId) => m.Home.Id == teamId || m.Away.Id == teamId;
}
