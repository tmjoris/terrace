namespace Terrace.Api.FootballData;

/// <summary>
/// Made-up fixtures for running Terrace without an API key.
///
/// Results and upcoming games are placed relative to when the app started.
/// One fixture is "live": it kicks off on a repeating 110-minute cycle, so there
/// is nearly always a game in progress and its score follows a fixed goal
/// timeline as real time passes, which is what lets you see polling work.
///
/// The team names are fictional on purpose: this is not real data.
/// </summary>
public class SampleFootballDataClient : IFootballDataClient
{
    public const string CompetitionCode = "PL";
    public const int LiveMatchId = 5006;
    public static readonly TimeSpan LiveCycle = TimeSpan.FromMinutes(110);

    private record Fixture(int Id, int Home, int Away, TimeSpan Offset, int[] HomeGoals, int[] AwayGoals, bool Live = false);

    private static readonly UpstreamTeam[] Teams =
    [
        new(901, "Northbridge FC", "Northbridge", "NBR"),
        new(902, "Harbour Athletic", "Harbour", "HAR"),
        new(903, "Millfield United", "Millfield", "MIL"),
        new(904, "Eastgate Rovers", "Eastgate", "EGR"),
        new(905, "Kingsmoor Town", "Kingsmoor", "KMT"),
        new(906, "Riverside City", "Riverside", "RVC"),
    ];

    private static readonly Fixture[] Fixtures =
    [
        new(5001, 0, 1, TimeSpan.FromDays(-14), [12, 67], [80]),
        new(5002, 2, 3, TimeSpan.FromDays(-14), [], []),
        new(5003, 4, 5, TimeSpan.FromDays(-7), [33], [5, 44, 90]),
        new(5004, 1, 2, TimeSpan.FromDays(-7), [58], []),
        new(5005, 3, 0, TimeSpan.FromDays(-3), [], [21, 76]),
        new(LiveMatchId, 5, 2, TimeSpan.Zero, [8, 31, 62], [50], Live: true),
        new(5007, 0, 4, TimeSpan.FromDays(2), [], []),
        new(5008, 3, 5, TimeSpan.FromDays(2) + TimeSpan.FromHours(3), [], []),
        new(5009, 1, 4, TimeSpan.FromDays(9), [], []),
        new(5010, 2, 0, TimeSpan.FromDays(9), [], []),
    ];

    private static readonly UpstreamCompetition Competition = new(CompetitionCode, "Sample League");

    private readonly TimeProvider _clock;
    private readonly DateTimeOffset _anchor;

    public SampleFootballDataClient(TimeProvider clock)
    {
        _clock = clock;
        var now = clock.GetUtcNow();
        _anchor = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
    }

    public Task<UpstreamMatchList> GetMatchesAsync(string competitionCode, CancellationToken ct)
    {
        var now = _clock.GetUtcNow();
        var matches = competitionCode == CompetitionCode ? Fixtures.Select(f => Build(f, now)).ToList() : [];
        return Task.FromResult(new UpstreamMatchList(matches));
    }

    /// <summary>The live fixture kicks off 5 minutes before the start of each 110-minute cycle.</summary>
    public static DateTimeOffset LiveKickOff(DateTimeOffset now)
    {
        var cycleStart = new DateTimeOffset(now.UtcTicks - now.UtcTicks % LiveCycle.Ticks, TimeSpan.Zero);
        return cycleStart - TimeSpan.FromMinutes(5);
    }

    private UpstreamMatch Build(Fixture f, DateTimeOffset now)
    {
        var kickOff = f.Live ? LiveKickOff(now) : _anchor + f.Offset;
        var elapsed = (int)Math.Floor((now - kickOff).TotalMinutes);

        // 45 minutes, a 15 minute break, then 45 more. No stoppage time in the sample.
        var (status, played) = elapsed switch
        {
            < 0 => ("TIMED", 0),
            < 45 => ("IN_PLAY", elapsed),
            < 60 => ("PAUSED", 45),
            < 105 => ("IN_PLAY", elapsed - 15),
            _ => ("FINISHED", 90),
        };

        UpstreamGoals GoalsUpTo(int minute) =>
            new(f.HomeGoals.Count(g => g <= minute), f.AwayGoals.Count(g => g <= minute));

        var notStarted = status == "TIMED";
        var fullTime = notStarted ? new UpstreamGoals(null, null) : GoalsUpTo(played);
        var halfTime = played >= 45 ? GoalsUpTo(45) : new UpstreamGoals(null, null);
        var winner = status != "FINISHED" ? null
            : fullTime.Home > fullTime.Away ? "HOME_TEAM"
            : fullTime.Home < fullTime.Away ? "AWAY_TEAM"
            : "DRAW";

        return new UpstreamMatch(
            f.Id, kickOff, status, Matchday: null,
            Teams[f.Home], Teams[f.Away],
            new UpstreamScore(winner, fullTime, halfTime),
            Competition,
            Venue: $"{Teams[f.Home].ShortName} Park");
    }
}
