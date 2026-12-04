/**
 * Griffy Rating (MVP 3 E6, DP-49 to DP-51): classic Elo per category, public and recalculable by anyone.
 * Mirror of Griffy.Domain.Competition.Engine.GriffyRating (C#), checked against test-vectors/rating.
 *
 * - Everyone starts at 1500. After each match: new = old + 32 × (score − expected).
 * - Score: win 1, draw 0.5, loss 0. A penalty shootout is a draw; a double defeat is a loss for both.
 * - Expected = 1 / (1 + 10^((opponent − own) / 400)). The margin never changes the gain.
 * - Walkovers and friendlies count; voided matches do not. Matches go in the order their result was first
 *   recorded, then by match id. Categories (modalities) never mix; in Pro Clubs the competitor is the team.
 */
export const GRIFFY_RATING = { initial: 1500, k: 32 } as const;

export interface RatingMatch {
  matchId: string;
  home: string;
  away: string;
  homeGoals: number;
  awayGoals: number;
  /** When the result was first recorded (ISO 8601 with offset). */
  order: string;
  bothLose: boolean;
}

export interface RatingResult {
  participantId: string;
  rating: number;
  played: number;
  wins: number;
  draws: number;
  losses: number;
}

export function expectedScore(own: number, opponent: number): number {
  return 1 / (1 + 10 ** ((opponent - own) / 400));
}

const byId = (a: string, b: string) => {
  const x = a.toLowerCase();
  const y = b.toLowerCase();
  return x < y ? -1 : x > y ? 1 : 0;
};

export function griffyRating(matches: readonly RatingMatch[]): RatingResult[] {
  const state = new Map<string, RatingResult>();
  const of = (id: string) => {
    let entry = state.get(id);
    if (!entry) {
      entry = { participantId: id, rating: GRIFFY_RATING.initial, played: 0, wins: 0, draws: 0, losses: 0 };
      state.set(id, entry);
    }
    return entry;
  };
  const ordered = [...matches].sort(
    (a, b) => Date.parse(a.order) - Date.parse(b.order) || byId(a.matchId, b.matchId),
  );
  for (const m of ordered) {
    const home = of(m.home);
    const away = of(m.away);
    const [homeScore, awayScore] = m.bothLose
      ? [0, 0]
      : m.homeGoals > m.awayGoals
        ? [1, 0]
        : m.homeGoals < m.awayGoals
          ? [0, 1]
          : [0.5, 0.5];
    const homeAfter = home.rating + GRIFFY_RATING.k * (homeScore - expectedScore(home.rating, away.rating));
    const awayAfter = away.rating + GRIFFY_RATING.k * (awayScore - expectedScore(away.rating, home.rating));
    for (const [entry, score, after] of [
      [home, homeScore, homeAfter],
      [away, awayScore, awayAfter],
    ] as const) {
      entry.rating = after;
      entry.played += 1;
      if (score === 1) entry.wins += 1;
      else if (score === 0.5) entry.draws += 1;
      else entry.losses += 1;
    }
  }
  return [...state.values()].sort((a, b) => b.rating - a.rating || byId(a.participantId, b.participantId));
}
