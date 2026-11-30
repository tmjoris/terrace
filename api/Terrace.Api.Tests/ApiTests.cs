using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Terrace.Api.FootballData;
using Terrace.Api.Matches;

namespace Terrace.Api.Tests;

/// <summary>Runs the real API in memory with the data provider swapped for a fake.</summary>
public class TerraceApiFactory : WebApplicationFactory<Program>
{
    public FakeFootballDataClient Upstream { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IFootballDataClient>();
            services.AddSingleton<IFootballDataClient>(Upstream);
            services.RemoveAll<CompetitionCatalog>();
            services.AddSingleton(new CompetitionCatalog(false,
                [new CompetitionOption("PL", "Premier League"), new CompetitionOption("ELC", "Championship")]));
        });
    }
}

public class ApiTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    // A fresh app per test: MatchFeed caches, so tests must not share one.
    private static HttpClient Start(bool upstreamDown = false)
    {
        var now = DateTimeOffset.UtcNow;
        var factory = new TerraceApiFactory();
        factory.Upstream.Fail = upstreamDown;
        factory.Upstream.Matches =
        [
            TestData.Match(1, "FINISHED", now.AddDays(-2), homeId: 10, awayId: 20, home: 2, away: 1),
            TestData.Match(2, "IN_PLAY", now.AddMinutes(-30), homeId: 30, awayId: 10, home: 0, away: 0),
            TestData.Match(3, "TIMED", now.AddDays(3), homeId: 20, awayId: 30),
        ];
        return factory.CreateClient();
    }

    [Fact]
    public async Task Fixtures_are_grouped_and_can_be_filtered_by_team()
    {
        var client = Start();

        var all = await client.GetFromJsonAsync<FixturesView>("/api/competitions/PL/fixtures", Json);
        var team10 = await client.GetFromJsonAsync<FixturesView>("/api/competitions/pl/fixtures?teamId=10", Json);

        Assert.Equal((2, 3, 1), (all!.Live.Single().Id, all.Upcoming.Single().Id, all.Results.Single().Id));
        Assert.Equal(30, all.PollAfterSeconds);
        Assert.Empty(team10!.Upcoming);                     // team 10 isn't in match 3
        Assert.Equal(2, team10.Live.Count + team10.Results.Count);
    }

    [Fact]
    public async Task Provider_outage_with_nothing_cached_is_a_503_problem()
    {
        var response = await Start(upstreamDown: true).GetAsync("/api/competitions/PL/fixtures");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Unknown_competitions_and_matches_are_404()
    {
        var client = Start();

        foreach (var url in new[] { "/api/competitions/XYZ/fixtures", "/api/competitions/XYZ/teams", "/api/competitions/PL/matches/999" })
            Assert.True((await client.GetAsync(url)).StatusCode == HttpStatusCode.NotFound, url);
    }
}
