import { describe, expect, it } from 'vitest';
import { byRating } from './rating';

describe('byRating (zigzag "ordenar pelo Griffy Rating")', () => {
  const list = [{ id: 'a' }, { id: 'b' }, { id: 'c' }, { id: 'd' }];

  it('puts the best rating first and treats players without matches as 1500', () => {
    const ratings = [
      { participantId: 'a', rating: 1480, played: 3 },
      { participantId: 'c', rating: 1530, played: 3 },
    ];
    expect(byRating(list, ratings).map((x) => x.id)).toEqual(['c', 'b', 'd', 'a']);
  });

  it('keeps the organizer order on ties', () => {
    expect(byRating(list, []).map((x) => x.id)).toEqual(['a', 'b', 'c', 'd']);
  });
});
