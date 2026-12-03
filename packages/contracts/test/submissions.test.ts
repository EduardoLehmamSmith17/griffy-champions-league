import { describe, expect, it } from 'vitest';
import { inviteAllows, inviteClaimsSchema, playerRegistrationSchema, submissionSchema } from '../src';

const valid = {
  kind: 'PlayerRegistration',
  seasonId: '0193a000-0000-7000-8000-0000000000c1',
  teamId: '0193a000-0000-7000-8000-0000000000e1',
  displayName: '  João   da Silva ',
  identityKind: 'Psn',
  gamertag: 'joao_10',
  platform: 'PS5',
  position: 'Forward',
  acceptedTerms: true,
  termsVersion: '2026-12-01',
};

describe('public submissions (ADR-007)', () => {
  it('accepts the minimum registration and normalizes texts', () => {
    expect(playerRegistrationSchema.parse(valid).displayName).toBe('João da Silva');
  });

  it.each([
    ['displayName', '<script>alert(1)</script>'],
    ['displayName', "x'; DROP TABLE participants;--"],
    ['gamertag', '" OR 1=1 --'],
    ['platform', 'ps5'],
    ['position', 3],
    ['acceptedTerms', false],
    ['termsVersion', 'ontem'],
    ['seasonId', '1 OR 1=1'],
  ])('refuses %s = %s', (field, value) => {
    expect(playerRegistrationSchema.safeParse({ ...valid, [field]: value }).success).toBe(false);
  });

  it('refuses unknown fields and unknown kinds', () => {
    expect(playerRegistrationSchema.safeParse({ ...valid, isAdmin: true }).success).toBe(false);
    expect(submissionSchema.safeParse({ ...valid, kind: 'Result' }).success).toBe(false);
  });

  it('limits what each invite may send', () => {
    expect(inviteAllows.player).toEqual(['PlayerRegistration']);
    expect(inviteAllows.captain).toContain('TeamCrest');
  });

  it('validates invite claims strictly', () => {
    const claims = {
      kid: 't1',
      inv: valid.seasonId,
      kind: 'captain',
      season: valid.seasonId,
      team: valid.teamId,
      exp: 4102444800,
    };
    expect(inviteClaimsSchema.safeParse(claims).success).toBe(true);
    expect(inviteClaimsSchema.safeParse({ ...claims, kind: 'admin' }).success).toBe(false);
    expect(inviteClaimsSchema.safeParse({ ...claims, role: 'admin' }).success).toBe(false);
  });
});
