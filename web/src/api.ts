// Types mirror Terrace.Api/Matches/MatchViews.cs (JSON is camelCase, enums are lower-case strings).

export type Phase = "upcoming" | "live" | "finished" | "off";

export interface Team {
  id: number;
  name: string;
  shortName: string;
}

export interface Score {
  home: number | null;
  away: number | null;
}

export interface Match {
  id: number;
  kickOff: string;
  status: string;
  phase: Phase;
  matchday: number | null;
  home: Team;
  away: Team;
  score: Score;
  halfTime: Score;
  venue: string | null;
}

export interface Fixtures {
  competition: string;
  fetchedAt: string;
  stale: boolean;
  pollAfterSeconds: number | null;
  live: Match[];
  upcoming: Match[];
  results: Match[];
  other: Match[];
}

export interface MatchDetail {
  match: Match;
  fetchedAt: string;
  stale: boolean;
  pollAfterSeconds: number | null;
}

export interface Catalog {
  sampleData: boolean;
  competitions: { code: string; name: string }[];
}

async function get<T>(path: string): Promise<T> {
  const response = await fetch(path);
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new Error(problem?.title ?? `${response.status} ${response.statusText}`);
  }
  return response.json() as Promise<T>;
}

export const api = {
  catalog: () => get<Catalog>("/api/competitions"),
  fixtures: (code: string, teamId: number | null) =>
    get<Fixtures>(`/api/competitions/${code}/fixtures${teamId ? `?teamId=${teamId}` : ""}`),
  teams: (code: string) => get<Team[]>(`/api/competitions/${code}/teams`),
  match: (code: string, id: number) => get<MatchDetail>(`/api/competitions/${code}/matches/${id}`),
};
