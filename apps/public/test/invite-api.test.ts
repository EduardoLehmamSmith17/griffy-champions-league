import { describe, expect, it } from 'vitest';
import { checkInOpen, decodeInvite, tokenFromHash } from '../src/invite-api';

const claims = {
  kid: 'k1',
  inv: '0196f3a0-0000-7000-8000-0000000000f1',
  kind: 'captain',
  season: '0193a000-0000-7000-8000-0000000000c1',
  team: '0193a000-0000-7000-8000-0000000000e1',
  exp: 1_900_000_000,
};
const encode = (value: unknown) => Buffer.from(JSON.stringify(value)).toString('base64url');

describe('invite page helpers (M7/M8)', () => {
  it('decodes only well-formed v1 tokens with valid claims', () => {
    expect(decodeInvite(`v1.${encode(claims)}.sig`)).toEqual(claims);
    expect(tokenFromHash(`#v1.${encode(claims)}.sig`)).toBe(`v1.${encode(claims)}.sig`);
    expect(decodeInvite(`v2.${encode(claims)}.sig`)).toBeNull();
    expect(decodeInvite(`v1.${encode({ ...claims, admin: true })}.sig`)).toBeNull();
    expect(decodeInvite(`v1.${encode({ ...claims, kind: 'organizer' })}.sig`)).toBeNull();
    expect(decodeInvite('v1.<script>.sig')).toBeNull();
    expect(decodeInvite(`v1.${'A'.repeat(1100)}.sig`)).toBeNull();
  });

  it('check-in opens N minutes before kick-off and closes after the tolerance (D18)', () => {
    const kickOff = new Date('2026-12-10T22:00:00Z');
    const at = (minutes: number) => new Date(kickOff.getTime() + minutes * 60_000);
    expect(checkInOpen(kickOff, 60, 15, at(-61))).toBe(false);
    expect(checkInOpen(kickOff, 60, 15, at(-60))).toBe(true);
    expect(checkInOpen(kickOff, 60, 15, at(15))).toBe(true);
    expect(checkInOpen(kickOff, 60, 15, at(16))).toBe(false);
    expect(checkInOpen(kickOff, 0, 15, at(0))).toBe(false);
  });
});
