# Terrace

A small matchday companion for fans: live scores, fixtures and results, and a "follow my team" filter.
A C# API sits between the browser and [football-data.org](https://www.football-data.org/), and a mobile-first React front end shows the data.

![Terrace fixtures page on a laptop](docs/screenshots/01-fixtures-desktop.png)

## A fan's matchday

The screenshots were taken in **sample mode**, which runs without an API key. The teams and fixtures are made up
(the banner says so), and one match is always in progress so live updates can be seen. With a key, the same
screens show real competitions.

### 1. Open it on a phone

Live games come first, then upcoming fixtures in the fan's own time zone, then recent results.

<img src="docs/screenshots/02-fixtures-phone.png" alt="Fixtures on a phone" width="260">

### 2. Follow a team

Pick a team and its games are marked in blue wherever they appear. The choice is saved in the browser, so it's still
there next time. Tick **Only my team** to hide everything else.

<table>
  <tr>
    <td><img src="docs/screenshots/03-follow-team.png" alt="Northbridge FC games highlighted" width="260"></td>
    <td><img src="docs/screenshots/04-only-my-team.png" alt="Only Northbridge FC games shown" width="260"></td>
  </tr>
  <tr>
    <td align="center">Following Northbridge FC</td>
    <td align="center">Only my team</td>
  </tr>
</table>

### 3. Watch a live score

While a match is live, the page refreshes itself every 30 seconds, as often as the server says to. When the match
ends it stops asking. Finished matches show the full-time and half-time scores.

<table>
  <tr>
    <td><img src="docs/screenshots/05-live-match.png" alt="Live match at half-time" width="260"></td>
    <td><img src="docs/screenshots/06-finished-match.png" alt="Finished match" width="260"></td>
  </tr>
  <tr>
    <td align="center">Live, at half-time</td>
    <td align="center">Full time</td>
  </tr>
</table>

## How it's built

```
Browser (React) ──poll while live──► Terrace API (.NET 10) ──cached──► football-data.org
                                     MatchFeed: cache, single refresh,
                                     stale fallback, back-off
```

## The problem it solves

football-data.org's free plan allows **10 requests a minute**. If every fan's browser called it directly, the
key would be exposed and the limit would run out within seconds. So the API:

- **Caches per competition.** 30 seconds while a match is live or about to kick off, 10 minutes otherwise.
  One upstream call serves every fan.
- **Refreshes once.** When the cache expires under load, concurrent requests wait for a single refresh instead
  of all calling the provider (tested with 20 simultaneous requests → 1 call).
- **Fails gracefully.** If the provider is down, slow (8 s timeout), rate-limited or returns bad JSON, fans get
  the last good data marked `stale`, and the UI says how old it is. The API then backs off for 30 seconds instead of
  hammering a struggling service. With nothing cached yet, it returns `503` with problem details.
- **Serves the teams list and match pages from the cached fixtures,** so they cost no extra upstream requests.
- **Tells the browser when to poll.** `pollAfterSeconds` is only set while something is live, so quiet pages make
  no repeat requests.

## Run it

```bash
# Sample mode: no API key needed. Made-up teams, with one match always in progress.
docker build -t terrace .
docker run -p 5090:8080 terrace                # http://localhost:5090

# Real data: get a free key at football-data.org, then
docker run -p 5090:8080 -e FootballData__ApiKey=<your key> terrace
```

For local development (needs the .NET 10 SDK and Node 22):

```bash
cd api/Terrace.Api
dotnet user-secrets set "FootballData:ApiKey" "<your key>"   # optional: skip for sample mode
dotnet run                                                   # API on http://localhost:5090
cd ../../web && npm install && npm run dev                   # UI on http://localhost:5174
```

The API key is only ever read from configuration (user secrets, an environment variable, or Azure app settings).
It's never committed and never sent to the browser.

## API

| Endpoint | |
|---|---|
| `GET /api/competitions` | Competitions this deployment serves, and whether it's in sample mode |
| `GET /api/competitions/{code}/fixtures?teamId=` | Matches grouped into `live`, `upcoming`, `results` and `other`, plus `fetchedAt`, `stale` and `pollAfterSeconds` |
| `GET /api/competitions/{code}/teams` | Teams, for the follow picker |
| `GET /api/competitions/{code}/matches/{id}` | One match, with the same freshness fields |
| `GET /health`, `GET /openapi/v1.json` | Health check, OpenAPI document |

## How I checked it works

15 focused tests in total.

- **C#, 12 tests (xUnit):**
  - Status mapping (half-time still counts as live; unknown statuses are handled safely), fixture grouping, cache timing.
  - Every MatchFeed rule: caching, stale fallback, back-off and recovery, failing with nothing cached, and a single
    refresh under 20 concurrent requests. Time is controlled with `FakeTimeProvider` rather than waiting.
  - The sample data's live score at set minutes.
  - Integration tests: the real API starts in memory with the provider swapped for a fake, which can fail on demand
    (grouping and team filter, 503 on outage, 404s).
- **React, 3 tests (Vitest):** kick-off in the viewer's time zone, "v" before kick-off vs "0–0", and "updated 45 seconds ago" wording.

![All 15 tests passing: 12 xUnit, 3 Vitest](docs/screenshots/07-tests.png)
- **CI** builds the Docker image and smoke-tests it in sample mode.

## Decisions

- **Sample mode instead of mocks in the UI.** Without a key, a built-in client generates fixtures relative to the
  current time, with one match always live on a 110-minute cycle. Anyone can clone the repo and see polling work.
  The teams are fictional, and the UI shows a banner so nobody mistakes the sample for real results.
- **`IHttpClientFactory`**, so the singleton feed still gets pooled, regularly recycled connections.
- **One container** serves both the API and the built front end: a single origin means no CORS setup, and one Azure resource.

## Deploying to Azure

The image runs as-is on **Azure Container Apps** or **App Service for Containers**. Push it to Azure Container
Registry and set `FootballData__ApiKey` as a secret app setting. The cache is in memory, so with more than one instance
each keeps its own copy. That's fine at this size; Redis would be the next step.

## What I'd do next

- SignalR to push score changes instead of polling.
- Match events (goals, cards) if moving to a paid data plan.
- Pause polling when the browser tab is hidden.
- A shared cache (Redis) for running several instances.
