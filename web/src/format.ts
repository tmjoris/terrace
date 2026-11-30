import type { Match } from "./api";

/** "Sat 28 Nov, 15:00" in the viewer's own time zone (or a given one, for tests). */
export function formatKickOff(iso: string, timeZone?: string): string {
  const date = new Date(iso);
  const day = date.toLocaleDateString("en-GB", { weekday: "short", day: "numeric", month: "short", timeZone });
  const time = date.toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit", timeZone });
  return `${day}, ${time}`;
}

/** The short badge shown next to a match. */
export function statusLabel(match: Match): string {
  switch (match.status) {
    case "IN_PLAY":
    case "LIVE":
      return "LIVE";
    case "PAUSED":
      return "HT";
    case "FINISHED":
    case "AWARDED":
      return "FT";
    case "POSTPONED":
      return "Postponed";
    case "SUSPENDED":
      return "Suspended";
    case "CANCELLED":
      return "Cancelled";
    default:
      return "";
  }
}

/** "2–1" once a match has started, "v" before. */
export function scoreText(match: Match): string {
  const { home, away } = match.score;
  return home === null || away === null ? "v" : `${home}–${away}`;
}

/** How old the data is, in words: "just now", "45 seconds ago", "3 minutes ago". */
export function age(fetchedAt: string, now: Date = new Date()): string {
  const seconds = Math.max(0, Math.round((now.getTime() - new Date(fetchedAt).getTime()) / 1000));
  if (seconds < 10) return "just now";
  if (seconds < 60) return `${seconds} seconds ago`;
  const minutes = Math.floor(seconds / 60);
  if (minutes < 60) return minutes === 1 ? "1 minute ago" : `${minutes} minutes ago`;
  const hours = Math.floor(minutes / 60);
  return hours === 1 ? "1 hour ago" : `${hours} hours ago`;
}

/** Did this team play in the match? Used to highlight the team a fan follows. */
export function involves(match: Match, teamId: number | null): boolean {
  return teamId !== null && (match.home.id === teamId || match.away.id === teamId);
}
