import { describe, expect, it } from 'vitest';
import {
  checkInSchema,
  inviteAllows,
  inviteClaimsSchema,
  matchResultSchema,
  playerInviteRequestSchema,
  playerRegistrationSchema,
  statusResponseSchema,
  submissionEnvelopeSchema,
  submissionSchema,
  teamProfileSchema,
  uploadPayloadSchema,
} from '../src';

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
  it('competitor links only check in and send results (M8)', () => {
    expect(inviteAllows.competitor).toEqual(['CheckIn', 'MatchResult']);
    expect(inviteAllows.captain).toEqual(
      expect.arrayContaining(['TeamProfile', 'CheckIn', 'MatchResult', 'PlayerInvite']),
    );
  });

  it('team profile accepts only plain names, short codes and hex colors (M7)', () => {
    const profile = {
      kind: 'TeamProfile',
      seasonId: valid.seasonId,
      teamId: valid.teamId,
      name: 'Time Novo',
      shortName: 'TNV',
      primaryColor: '#112233',
      secondaryColor: null,
    };
    expect(teamProfileSchema.safeParse(profile).success).toBe(true);
    expect(teamProfileSchema.safeParse({ ...profile, name: '<b>x</b>' }).success).toBe(false);
    expect(teamProfileSchema.safeParse({ ...profile, primaryColor: 'red;background:url(x)' }).success).toBe(
      false,
    );
    expect(teamProfileSchema.safeParse({ ...profile, shortName: 'tnv' }).success).toBe(false);
  });

  it('result and check-in carry the match; the sheet has at most 11 lines (M8)', () => {
    const scope = { seasonId: valid.seasonId, teamId: valid.teamId, matchId: valid.teamId };
    expect(checkInSchema.safeParse({ kind: 'CheckIn', ...scope }).success).toBe(true);
    const result = {
      kind: 'MatchResult',
      ...scope,
      homeGoals: 2,
      awayGoals: 1,
      shootoutWinnerId: null,
      sheet: null,
    };
    expect(matchResultSchema.safeParse(result).success).toBe(true);
    expect(matchResultSchema.safeParse({ ...result, homeGoals: -1 }).success).toBe(false);
    expect(matchResultSchema.safeParse({ ...result, homeGoals: 1.5 }).success).toBe(false);
    const line = { participantId: valid.teamId, goals: 1, assists: 0, goalkeeper: false };
    const sheet = (n: number) => ({
      lines: Array.from({ length: n }, () => line),
      ownGoalsFor: 0,
      manOfTheMatchId: null,
    });
    expect(matchResultSchema.safeParse({ ...result, sheet: sheet(11) }).success).toBe(true);
    expect(matchResultSchema.safeParse({ ...result, sheet: sheet(12) }).success).toBe(false);
  });

  it('JSON route never carries files and the upload route never carries registrations', () => {
    const checkIn = {
      kind: 'CheckIn',
      seasonId: valid.seasonId,
      teamId: valid.teamId,
      matchId: valid.teamId,
    };
    expect(submissionEnvelopeSchema.safeParse({ turnstileToken: 't', submission: checkIn }).success).toBe(
      true,
    );
    expect(
      submissionEnvelopeSchema.safeParse({
        turnstileToken: 't',
        submission: { kind: 'TeamCrest', seasonId: valid.seasonId, teamId: valid.teamId },
      }).success,
    ).toBe(false);
    expect(uploadPayloadSchema.safeParse(valid).success).toBe(false);
    expect(submissionEnvelopeSchema.safeParse({ submission: checkIn }).success).toBe(false); // Turnstile required
    expect(playerInviteRequestSchema.safeParse({ turnstileToken: 't', maxUses: 41 }).success).toBe(false);
  });

  it('status response exposes only receipt fields', () => {
    const receipt = {
      id: valid.seasonId,
      kind: 'PlayerRegistration',
      label: 'João',
      status: 'rejected',
      reason: 'Duplicado.',
      createdAt: 1,
    };
    expect(statusResponseSchema.safeParse({ receipts: [receipt], registrationClosesAt: null }).success).toBe(
      true,
    );
    expect(
      statusResponseSchema.safeParse({
        receipts: [{ ...receipt, gamertag: 'x' }],
        registrationClosesAt: null,
      }).success,
    ).toBe(false);
  });
});
