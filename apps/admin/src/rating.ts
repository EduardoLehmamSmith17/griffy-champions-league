import type { Rating } from './types';
/** E6 (DP-52): best Griffy Rating first; competitors without matches are at 1500; ties keep the current order. */
export function byRating<T extends { id: string }>(list: readonly T[], ratings: readonly Rating[]): T[] {
  const of = (id: string) => ratings.find((r) => r.participantId === id)?.rating ?? 1500;
  return list
    .map((item, index) => ({ item, index }))
    .sort((a, b) => of(b.item.id) - of(a.item.id) || a.index - b.index)
    .map((x) => x.item);
}
