import { beforeEach, describe, expect, it } from 'vitest';
import { resetFollowsForTests, sanitize, toggleFollow } from '../src/follow';

const id = '00000000-0000-4000-8000-000000000001';

class MemoryStorage {
  data = new Map<string, string>();
  failWrites = false;
  getItem(key: string) {
    return this.data.get(key) ?? null;
  }
  setItem(key: string, value: string) {
    if (this.failWrites) throw new DOMException('quota', 'QuotaExceededError');
    this.data.set(key, value);
  }
}

let store: MemoryStorage;

beforeEach(() => {
  store = new MemoryStorage();
  (globalThis as { window?: unknown }).window = { localStorage: store };
  resetFollowsForTests();
});

describe('follow without login (E5)', () => {
  it('keeps only well-formed ids, without duplicates', () => {
    expect(sanitize({ participants: [id, id, '<script>', 42], teams: 'x', other: [id] })).toEqual({
      participants: [id],
      teams: [],
      seasons: [],
    });
    expect(sanitize(null)).toEqual({ participants: [], teams: [], seasons: [] });
  });

  it('saves the ids in this browser and toggles them off', () => {
    toggleFollow('participants', id);
    expect(JSON.parse(store.getItem('griffy:follows:v1') ?? '{}')).toMatchObject({ participants: [id] });
    toggleFollow('participants', id);
    expect(JSON.parse(store.getItem('griffy:follows:v1') ?? '{}')).toMatchObject({ participants: [] });
  });

  it('ignores invalid ids and survives a browser that refuses to save', () => {
    toggleFollow('seasons', 'not-an-id');
    expect(store.getItem('griffy:follows:v1')).toBeNull();
    store.failWrites = true;
    expect(() => toggleFollow('teams', id)).not.toThrow();
  });

  it('ignores a corrupted value in storage', () => {
    store.data.set('griffy:follows:v1', '{not json');
    resetFollowsForTests();
    expect(() => toggleFollow('teams', id)).not.toThrow();
    expect(JSON.parse(store.getItem('griffy:follows:v1') ?? '{}')).toMatchObject({ teams: [id] });
  });
});
