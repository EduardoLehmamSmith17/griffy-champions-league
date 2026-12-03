import { useSyncExternalStore } from 'react';

/**
 * MVP 3 E5 (D25): "Seguir" without login. Only public ids are kept, in this browser's localStorage; nothing goes
 * to any server. When the browser refuses storage (private mode, blocked, full), the choice lives in memory for
 * this tab and the page says so.
 */
export type FollowKind = 'participants' | 'teams' | 'seasons';

export interface Follows {
  participants: string[];
  teams: string[];
  seasons: string[];
}

const KEY = 'griffy:follows:v1';
const MAX_PER_KIND = 100;
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const empty = (): Follows => ({ participants: [], teams: [], seasons: [] });

/** Keeps only well-formed ids (a tampered value never reaches the page). */
export function sanitize(value: unknown): Follows {
  const result = empty();
  if (!value || typeof value !== 'object') return result;
  for (const kind of ['participants', 'teams', 'seasons'] as const) {
    const list = (value as Record<string, unknown>)[kind];
    if (Array.isArray(list)) {
      result[kind] = [
        ...new Set(list.filter((x): x is string => typeof x === 'string' && uuid.test(x))),
      ].slice(0, MAX_PER_KIND);
    }
  }
  return result;
}

let current: Follows = empty();
let persistent = true;
let loaded = false;
const listeners = new Set<() => void>();

function storage(): Storage | null {
  try {
    return typeof window === 'undefined' ? null : window.localStorage;
  } catch {
    return null;
  }
}

function load() {
  if (loaded) return;
  loaded = true;
  const store = storage();
  if (!store) {
    persistent = false;
    return;
  }
  try {
    const raw = store.getItem(KEY);
    current = raw ? sanitize(JSON.parse(raw)) : empty();
  } catch {
    current = empty();
  }
}

function emit() {
  snapshot = { follows: current, persistent };
  for (const listener of listeners) listener();
}

let snapshot = { follows: current, persistent };

export function toggleFollow(kind: FollowKind, id: string) {
  load();
  if (!uuid.test(id)) return;
  const list = current[kind];
  current = {
    ...current,
    [kind]: list.includes(id) ? list.filter((x) => x !== id) : [...list, id].slice(-MAX_PER_KIND),
  };
  try {
    const store = storage();
    if (!store) throw new Error('no storage');
    store.setItem(KEY, JSON.stringify(current));
    persistent = true;
  } catch {
    persistent = false; // kept in memory for this tab
  }
  emit();
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  const onStorage = (event: StorageEvent) => {
    if (event.key !== KEY) return;
    try {
      current = sanitize(event.newValue ? JSON.parse(event.newValue) : null);
    } catch {
      current = empty();
    }
    emit();
  };
  window.addEventListener('storage', onStorage);
  return () => {
    listeners.delete(listener);
    window.removeEventListener('storage', onStorage);
  };
}

function getSnapshot() {
  if (!loaded) {
    load();
    snapshot = { follows: current, persistent };
  }
  return snapshot;
}

export function useFollows() {
  const state = useSyncExternalStore(subscribe, getSnapshot, getSnapshot);
  return {
    ...state,
    isFollowing: (kind: FollowKind, id: string) => state.follows[kind].includes(id),
    toggle: toggleFollow,
    any: state.follows.participants.length + state.follows.teams.length + state.follows.seasons.length > 0,
  };
}

/** Test hook: forget the in-memory state so the next read comes from storage again. */
export function resetFollowsForTests() {
  loaded = false;
  current = empty();
  persistent = true;
  snapshot = { follows: current, persistent };
}
