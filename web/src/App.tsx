import { useEffect, useState } from "react";
import { api, type Catalog, type Fixtures, type Match, type Team } from "./api";
import { age, formatKickOff, involves, scoreText, statusLabel } from "./format";
import { useMatchRoute, useNow, usePolled, useStoredNumber } from "./hooks";

const RESULTS_PAGE = 10;

export default function App() {
  const [catalog, setCatalog] = useState<Catalog | null>(null);
  const [code, setCode] = useState<string | null>(null);
  const [catalogError, setCatalogError] = useState<string | null>(null);
  const matchId = useMatchRoute();

  useEffect(() => {
    api.catalog().then(
      (c) => { setCatalog(c); setCode(c.competitions[0]?.code ?? null); },
      (e) => setCatalogError(e instanceof Error ? e.message : String(e)),
    );
  }, []);

  return (
    <div className="app">
      <header className="top">
        <a href="#/" className="brand">Terrace</a>
        {catalog && catalog.competitions.length > 1 && (
          <select aria-label="Competition" value={code ?? ""} onChange={(e) => { setCode(e.target.value); window.location.hash = "#/"; }}>
            {catalog.competitions.map((c) => <option key={c.code} value={c.code}>{c.name}</option>)}
          </select>
        )}
      </header>

      {catalog?.sampleData && (
        <p className="notice">
          Sample mode: these teams and fixtures are made up. Add a football-data.org API key to see real matches.
        </p>
      )}
      {catalogError && <p className="notice error">Couldn't reach the Terrace API: {catalogError}</p>}

      {code && (matchId === null ? <FixturesPage code={code} /> : <MatchPage code={code} matchId={matchId} />)}
    </div>
  );
}

function FixturesPage({ code }: { code: string }) {
  const [followed, setFollowed] = useStoredNumber(`terrace.followed.${code}`);
  const [onlyMine, setOnlyMine] = useState(false);
  const [resultsShown, setResultsShown] = useState(RESULTS_PAGE);
  const [teams, setTeams] = useState<Team[]>([]);
  const filterTeam = onlyMine ? followed : null;
  const { data, error } = usePolled(() => api.fixtures(code, filterTeam), [code, filterTeam]);
  const now = useNow();

  useEffect(() => {
    api.teams(code).then(setTeams, () => setTeams([]));
  }, [code]);

  return (
    <main>
      <div className="follow">
        <label>
          Follow
          <select value={followed ?? ""} onChange={(e) => setFollowed(e.target.value ? Number(e.target.value) : null)}>
            <option value="">No team</option>
            {teams.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
          </select>
        </label>
        {followed !== null && (
          <label className="check">
            <input type="checkbox" checked={onlyMine} onChange={(e) => setOnlyMine(e.target.checked)} />
            Only my team
          </label>
        )}
      </div>

      <Freshness data={data} error={error} now={now} />
      {!data && !error && <p className="muted">Loading fixtures…</p>}

      {data && (
        <>
          <Section title="Live" matches={data.live} followed={followed} live />
          <Section title="Upcoming" matches={data.upcoming.slice(0, 10)} followed={followed} />
          <Section title="Results" matches={data.results.slice(0, resultsShown)} followed={followed} />
          {data.results.length > resultsShown && (
            <button className="more" onClick={() => setResultsShown((n) => n + RESULTS_PAGE)}>More results</button>
          )}
          <Section title="Postponed and other" matches={data.other} followed={followed} />
          {data.live.length + data.upcoming.length + data.results.length + data.other.length === 0 && (
            <p className="muted">No matches found.</p>
          )}
        </>
      )}
    </main>
  );
}

function Freshness({ data, error, now }: { data: Fixtures | { fetchedAt: string; stale: boolean } | null; error: string | null; now: Date }) {
  if (error && data) return <p className="notice error">Can't refresh right now ({error}). Showing data from {age(data.fetchedAt, now)}.</p>;
  if (error) return <p className="notice error">{error}</p>;
  if (data?.stale) return <p className="notice warn">The live feed is down. Showing the last update, from {age(data.fetchedAt, now)}.</p>;
  if (data) return <p className="updated">Updated {age(data.fetchedAt, now)}</p>;
  return null;
}

function Section({ title, matches, followed, live = false }: { title: string; matches: Match[]; followed: number | null; live?: boolean }) {
  if (matches.length === 0) return null;
  return (
    <section>
      <h2 className={live ? "live-heading" : ""}>{title}</h2>
      <ul className="cards">
        {matches.map((m) => (
          <li key={m.id}>
            <a href={`#/match/${m.id}`} className={`card ${involves(m, followed) ? "mine" : ""} ${m.phase}`}>
              <span className="when">{statusLabel(m) || formatKickOff(m.kickOff)}</span>
              <span className="team home">{m.home.shortName}</span>
              <span className="score">{scoreText(m)}</span>
              <span className="team away">{m.away.shortName}</span>
            </a>
          </li>
        ))}
      </ul>
    </section>
  );
}

function MatchPage({ code, matchId }: { code: string; matchId: number }) {
  const { data, error } = usePolled(() => api.match(code, matchId), [code, matchId]);
  const now = useNow();
  const m = data?.match;

  return (
    <main>
      <a href="#/" className="back">← All fixtures</a>
      <Freshness data={data} error={error} now={now} />
      {!data && !error && <p className="muted">Loading match…</p>}

      {m && (
        <article className={`match ${m.phase}`}>
          <p className="status">{statusLabel(m) || formatKickOff(m.kickOff)}</p>
          <div className="scoreline">
            <h1 className="team">{m.home.name}</h1>
            <p className="big-score" aria-live="polite">{scoreText(m)}</p>
            <h1 className="team">{m.away.name}</h1>
          </div>
          {m.halfTime.home !== null && <p className="muted">Half-time {m.halfTime.home}–{m.halfTime.away}</p>}

          <dl className="facts">
            <dt>Kick-off</dt><dd>{formatKickOff(m.kickOff)}</dd>
            {m.venue && (<><dt>Venue</dt><dd>{m.venue}</dd></>)}
            {m.matchday && (<><dt>Matchday</dt><dd>{m.matchday}</dd></>)}
          </dl>

          {data.pollAfterSeconds && (
            <p className="muted small">This page refreshes itself every {data.pollAfterSeconds} seconds while the match is live.</p>
          )}
        </article>
      )}
    </main>
  );
}
