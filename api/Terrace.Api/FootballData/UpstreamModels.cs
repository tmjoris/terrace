namespace Terrace.Api.FootballData;

// The parts of the football-data.org v4 JSON we use. Anything not listed is ignored.
// Docs: https://docs.football-data.org/general/v4/match.html

public record UpstreamMatchList(List<UpstreamMatch> Matches);

public record UpstreamMatch(
    int Id,
    DateTimeOffset UtcDate,
    string Status,
    int? Matchday,
    UpstreamTeam HomeTeam,
    UpstreamTeam AwayTeam,
    UpstreamScore Score,
    UpstreamCompetition? Competition = null,
    string? Venue = null);

public record UpstreamTeam(int? Id, string? Name, string? ShortName, string? Tla);

public record UpstreamScore(string? Winner, UpstreamGoals FullTime, UpstreamGoals HalfTime);

public record UpstreamGoals(int? Home, int? Away);

public record UpstreamCompetition(string Code, string Name);

/// <summary>Thrown when football-data.org can't give us an answer (down, slow, rate limited, bad key).</summary>
public class UpstreamUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
