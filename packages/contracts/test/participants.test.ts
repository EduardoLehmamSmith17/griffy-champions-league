import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parseParticipants } from '../src';

const fixture = JSON.parse(
  readFileSync(new URL('../fixtures/participants.example.json', import.meta.url), 'utf8'),
) as { participants: Record<string, unknown>[] } & Record<string, unknown>;

const withParticipant = (changes: Record<string, unknown>) => ({
  ...fixture,
  participants: [{ ...fixture.participants[0], ...changes }],
});

describe('public participants contract', () => {
  it('accepts the shared fixture (same file the C# integration test uses)', () => {
    expect(parseParticipants(fixture).participants[0]?.displayName).toBe('Jogador Exemplo');
  });

  it.each(['fullName', 'adminNotes', 'status', 'isDemo'])(
    'rejects the private field %s (D10, DP-15)',
    (field) => {
      expect(() => parseParticipants(withParticipant({ [field]: 'x' }))).toThrow();
    },
  );

  it.each([
    'https://evil.example/x.webp',
    'javascript:alert(1)',
    '../secrets.json',
    'images/participants/x.svg',
  ])('rejects photo path %s', (photoPath) => {
    expect(() => parseParticipants(withParticipant({ photoPath }))).toThrow();
  });
});
