import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parseEvents } from '../src';

const fixture = JSON.parse(
  readFileSync(new URL('../fixtures/events.example.json', import.meta.url), 'utf8'),
) as { events: Record<string, unknown>[] } & Record<string, unknown>;

const withEvent = (changes: Record<string, unknown>) => ({
  ...fixture,
  events: [{ ...fixture.events[0], ...changes }],
});

describe('public events contract (MVP 3, E1)', () => {
  it('accepts the shared fixture (same file the C# contract test uses)', () => {
    const event = parseEvents(fixture).events[0];
    expect(event?.kind).toBe('ParallelIndependent');
    expect(event?.competitions).toHaveLength(2);
  });

  it('rejects unknown fields, unknown kinds and events without competitions', () => {
    expect(() => parseEvents(withEvent({ isDemo: false }))).toThrow();
    expect(() => parseEvents(withEvent({ kind: 'Secret' }))).toThrow();
    expect(() => parseEvents(withEvent({ competitions: [] }))).toThrow();
    expect(() => parseEvents(withEvent({ name: '<' }))).toThrow();
  });

  it('carries the public slots and decisions of a final (E5)', () => {
    const final = parseEvents(fixture).events[1]?.final;
    expect(final?.slots[0]?.substitute).toBe(true);
    expect(final?.decisions[0]?.kind).toBe('Decline');
    expect(() => parseEvents(withEvent({ final: { ...final, privateNote: 'x' } }))).toThrow();
  });
});
