import { describe, expect, it } from "vitest";
import type { Match } from "./api";
import { age, formatKickOff, scoreText } from "./format";

const match = (score: Match["score"]): Match => ({
  id: 1,
  kickOff: "2026-11-28T15:00:00Z",
  status: "TIMED",
  phase: "upcoming",
  matchday: 14,
  home: { id: 10, name: "Home FC", shortName: "Home" },
  away: { id: 20, name: "Away FC", shortName: "Away" },
  score,
  halfTime: { home: null, away: null },
  venue: null,
});

describe("format", () => {
  it("shows kick-off in the viewer's own time zone", () => {
    expect(formatKickOff("2026-11-28T15:00:00Z", "Europe/London")).toBe("Sat 28 Nov, 15:00");
    expect(formatKickOff("2026-11-28T15:00:00Z", "America/New_York")).toBe("Sat 28 Nov, 10:00");
  });

  it("shows v before kick-off and the score after, including 0-0", () => {
    expect(scoreText(match({ home: null, away: null }))).toBe("v");
    expect(scoreText(match({ home: 0, away: 0 }))).toBe("0–0");
  });

  it("describes how old the data is in words", () => {
    const now = new Date("2026-11-28T15:00:00Z");
    expect(age("2026-11-28T15:00:00Z", now)).toBe("just now");
    expect(age("2026-11-28T14:59:15Z", now)).toBe("45 seconds ago");
    expect(age("2026-11-28T14:45:00Z", now)).toBe("15 minutes ago");
    expect(age("2026-11-28T15:00:30Z", now)).toBe("just now"); // clock skew never goes negative
  });
});
