using Microsoft.AspNetCore.Http.HttpResults;
using Terrace.Api.FootballData;
using Terrace.Api.Matches;

namespace Terrace.Api;

public static class Endpoints
{
    public static IEndpointRouteBuilder MapTerraceEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/competitions", (CompetitionCatalog catalog) =>
            TypedResults.Ok(new { catalog.SampleData, catalog.Competitions }));

        var competition = api.MapGroup("/competitions/{code}");
        competition.MapGet("/fixtures", GetFixtures);
        competition.MapGet("/teams", GetTeams);
        competition.MapGet("/matches/{matchId:int}", GetMatch);

        return app;
    }

    private static async Task<Results<Ok<FixturesView>, NotFound, ProblemHttpResult>> GetFixtures(
        string code, int? teamId, CompetitionCatalog catalog, MatchFeed feed, CancellationToken ct)
    {
        if (catalog.Find(code) is not { } comp)
            return TypedResults.NotFound();

        try
        {
            var snapshot = await feed.GetCompetitionAsync(comp.Code, ct);
            var matches = teamId is null ? snapshot.Matches : snapshot.Matches.Where(m => m.Involves(teamId.Value));
            return TypedResults.Ok(MatchMapper.Group(comp.Code, matches, snapshot.FetchedAt, snapshot.Stale));
        }
        catch (UpstreamUnavailableException)
        {
            return Unavailable();
        }
    }

    private static async Task<Results<Ok<List<TeamView>>, NotFound, ProblemHttpResult>> GetTeams(
        string code, CompetitionCatalog catalog, MatchFeed feed, CancellationToken ct)
    {
        if (catalog.Find(code) is not { } comp)
            return TypedResults.NotFound();

        try
        {
            // Teams come from the cached fixtures, so this costs no extra provider request.
            var snapshot = await feed.GetCompetitionAsync(comp.Code, ct);
            var teams = snapshot.Matches
                .SelectMany(m => new[] { m.Home, m.Away })
                .Where(t => t.Id != 0)
                .DistinctBy(t => t.Id)
                .OrderBy(t => t.Name)
                .ToList();
            return TypedResults.Ok(teams);
        }
        catch (UpstreamUnavailableException)
        {
            return Unavailable();
        }
    }

    private static async Task<Results<Ok<MatchDetailView>, NotFound, ProblemHttpResult>> GetMatch(
        string code, int matchId, CompetitionCatalog catalog, MatchFeed feed, CancellationToken ct)
    {
        if (catalog.Find(code) is not { } comp)
            return TypedResults.NotFound();

        try
        {
            // Served from the same cached competition list: opening a match page never costs a provider call.
            var snapshot = await feed.GetCompetitionAsync(comp.Code, ct);
            var match = snapshot.Matches.FirstOrDefault(m => m.Id == matchId);
            if (match is null)
                return TypedResults.NotFound();

            return TypedResults.Ok(new MatchDetailView(
                match, snapshot.FetchedAt, snapshot.Stale, CachePolicy.PollAfterSeconds([match])));
        }
        catch (UpstreamUnavailableException)
        {
            return Unavailable();
        }
    }

    private static ProblemHttpResult Unavailable() => TypedResults.Problem(
        statusCode: StatusCodes.Status503ServiceUnavailable,
        title: "Live data is unavailable right now",
        detail: "The match data provider isn't responding and there is no saved copy yet. Try again shortly.");
}
