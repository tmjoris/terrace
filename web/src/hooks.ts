import { useEffect, useState, type DependencyList } from "react";

/**
 * Loads data, then loads it again after `pollAfterSeconds` if the server asks for it.
 * The server only sets that while a match is live, so quiet pages make no repeat requests.
 * On failure the last good data stays on screen and we retry after 30 seconds.
 */
export function usePolled<T extends { pollAfterSeconds: number | null }>(load: () => Promise<T>, deps: DependencyList) {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    let timer: number | undefined;
    setData(null);
    setError(null);

    const run = async () => {
      try {
        const result = await load();
        if (cancelled) return;
        setData(result);
        setError(null);
        if (result.pollAfterSeconds) timer = window.setTimeout(run, result.pollAfterSeconds * 1000);
      } catch (e) {
        if (cancelled) return;
        setError(e instanceof Error ? e.message : String(e));
        timer = window.setTimeout(run, 30_000);
      }
    };

    run();
    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, deps); // the caller lists what `load` depends on

  return { data, error };
}

/** Re-render every `ms` so "updated 20 seconds ago" stays true. */
export function useNow(ms = 5_000): Date {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    const id = window.setInterval(() => setNow(new Date()), ms);
    return () => window.clearInterval(id);
  }, [ms]);
  return now;
}

/** The match id in the URL hash (#/match/123), or null on the fixtures page. */
export function useMatchRoute(): number | null {
  const read = () => {
    const found = window.location.hash.match(/^#\/match\/(\d+)$/);
    return found ? Number(found[1]) : null;
  };
  const [matchId, setMatchId] = useState(read);
  useEffect(() => {
    const onChange = () => setMatchId(read());
    window.addEventListener("hashchange", onChange);
    return () => window.removeEventListener("hashchange", onChange);
  }, []);
  return matchId;
}

/** A value kept in localStorage, so a followed team survives a page reload. */
export function useStoredNumber(key: string): [number | null, (value: number | null) => void] {
  const read = () => {
    const raw = window.localStorage.getItem(key);
    return raw === null ? null : Number(raw);
  };
  const [value, setValue] = useState(read);
  useEffect(() => setValue(read()), [key]); // re-read when switching competition

  const update = (next: number | null) => {
    if (next === null) window.localStorage.removeItem(key);
    else window.localStorage.setItem(key, String(next));
    setValue(next);
  };
  return [value, update];
}
