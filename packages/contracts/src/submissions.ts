import { z } from 'zod';
import { playerPositionSchema } from './teams';

/**
 * Public write (MVP 2, ADR-007): what the public pages may send to the inbox Worker. Shared by the page, the
 * Worker (first validation) and mirrored in C# (Griffy.Application.Inbox.SubmissionPayloads, second validation in
 * the local API before anything is applied). Strict objects: unknown fields are refused. Texts are stored and shown
 * as text, never as HTML (D10).
 */

/** Letters (any language), digits, spaces and . ' _ - only: no markup, no SQL punctuation. */
const SAFE_TEXT = /^[\p{L}\p{M}\p{N} .'_-]+$/u;

const safeText = (min: number, max: number) =>
  z
    .string()
    .transform((value) => value.normalize('NFC').trim().replace(/ {2,}/g, ' '))
    .pipe(z.string().min(min).max(max).regex(SAFE_TEXT));

export const inviteKindSchema = z.enum(['captain', 'player', 'competitor']);
export type InviteKind = z.infer<typeof inviteKindSchema>;

export const submissionKindSchema = z.enum([
  'PlayerRegistration',
  'TeamCrest',
  'TeamProfile',
  'CheckIn',
  'MatchResult',
  'PlayerInvite',
]);
export type SubmissionKind = z.infer<typeof submissionKindSchema>;

/**
 * What each invite may send. Captain (Clubs): squad, team data and crest, players link, check-in and result.
 * Player: own registration. Competitor (1x1 and Ultimate Team participant): check-in and result.
 */
export const inviteAllows: Record<InviteKind, readonly SubmissionKind[]> = {
  captain: ['PlayerRegistration', 'TeamCrest', 'TeamProfile', 'CheckIn', 'MatchResult', 'PlayerInvite'],
  player: ['PlayerRegistration'],
  competitor: ['CheckIn', 'MatchResult'],
};

export const identityKindSchema = z.enum(['Psn', 'XboxGamertag', 'EaId', 'Steam', 'Nintendo', 'Other']);
export type IdentityKind = z.infer<typeof identityKindSchema>;

/** Version (date) of the registration terms the player accepts (LGPD); shown on the invite page. */
export const REGISTRATION_TERMS_VERSION = '2026-12-03';

/** D15 minimum data (LGPD): display name, game id, platform and position, with the accepted terms version. */
export const playerRegistrationSchema = z.strictObject({
  kind: z.literal('PlayerRegistration'),
  seasonId: z.uuid(),
  teamId: z.uuid(),
  displayName: safeText(2, 40),
  identityKind: identityKindSchema,
  gamertag: safeText(2, 40),
  platform: z.string().regex(/^[A-Z0-9_]{2,20}$/),
  position: playerPositionSchema,
  acceptedTerms: z.literal(true),
  termsVersion: z.string().regex(/^\d{4}-\d{2}-\d{2}$/),
});
export type PlayerRegistration = z.infer<typeof playerRegistrationSchema>;

/** The image itself goes as a file; only the scope travels as data. */
export const teamCrestSchema = z.strictObject({
  kind: z.literal('TeamCrest'),
  seasonId: z.uuid(),
  teamId: z.uuid(),
});

const color = z.string().regex(/^#[0-9A-F]{6}$/);

/** Captain completes the team data (name, short name and colors); applied only after approval. */
export const teamProfileSchema = z.strictObject({
  kind: z.literal('TeamProfile'),
  seasonId: z.uuid(),
  teamId: z.uuid(),
  name: safeText(2, 40),
  shortName: z.string().regex(/^[A-Z0-9]{2,5}$/),
  primaryColor: color,
  secondaryColor: color.nullable(),
});
export type TeamProfile = z.infer<typeof teamProfileSchema>;

/** D18: presence before a match (teamId is the competitor: team in Clubs, participant otherwise). */
export const checkInSchema = z.strictObject({
  kind: z.literal('CheckIn'),
  seasonId: z.uuid(),
  teamId: z.uuid(),
  matchId: z.uuid(),
});
export type CheckIn = z.infer<typeof checkInSchema>;

const goals = z.number().int().min(0).max(99);

/** D17: the sender's own players only; the two sides' sheets are merged on approval. */
export const sheetSubmissionSchema = z.strictObject({
  lines: z
    .array(
      z.strictObject({
        participantId: z.uuid(),
        goals: z.number().int().min(0).max(30),
        assists: z.number().int().min(0).max(30),
        goalkeeper: z.boolean(),
      }),
    )
    .min(1)
    .max(11),
  /** Own goals scored by the opponent in the sender's favour. */
  ownGoalsFor: z.number().int().min(0).max(30),
  manOfTheMatchId: z.uuid().nullable(),
});
export type SheetSubmission = z.infer<typeof sheetSubmissionSchema>;

/** Score sent by a side (with the print as a file). Applied only after approval or when both sides agree. */
export const matchResultSchema = z.strictObject({
  kind: z.literal('MatchResult'),
  seasonId: z.uuid(),
  teamId: z.uuid(),
  matchId: z.uuid(),
  homeGoals: goals,
  awayGoals: goals,
  shootoutWinnerId: z.uuid().nullable(),
  sheet: sheetSubmissionSchema.nullable(),
});
export type MatchResultSubmission = z.infer<typeof matchResultSchema>;

/** Written by the Worker when a captain creates the players link (never sent by a page). */
export const playerInviteSchema = z.strictObject({
  kind: z.literal('PlayerInvite'),
  seasonId: z.uuid(),
  teamId: z.uuid(),
  inviteId: z.uuid(),
  expiresAt: z.number().int().positive(),
  maxUses: z.number().int().min(1).max(100),
});

export const submissionSchema = z.discriminatedUnion('kind', [
  playerRegistrationSchema,
  teamCrestSchema,
  teamProfileSchema,
  checkInSchema,
  matchResultSchema,
]);
export type Submission = z.infer<typeof submissionSchema>;

/** JSON body of POST /v1/submissions (no file). */
export const submissionEnvelopeSchema = z.strictObject({
  turnstileToken: z.string().min(1).max(2048),
  submission: z.discriminatedUnion('kind', [playerRegistrationSchema, teamProfileSchema, checkInSchema]),
});

/** `payload` field of POST /v1/uploads (multipart with `turnstileToken`, `payload` and `file`). */
export const uploadPayloadSchema = z.discriminatedUnion('kind', [teamCrestSchema, matchResultSchema]);

/** Body of POST /v1/player-invites (captain only). */
export const playerInviteRequestSchema = z.strictObject({
  turnstileToken: z.string().min(1).max(2048),
  maxUses: z.number().int().min(1).max(40),
});

export const receiptStatusSchema = z.enum(['pending', 'approved', 'rejected']);
export type ReceiptStatus = z.infer<typeof receiptStatusSchema>;

/** What the sender sees about its own submissions (GET /v1/status with the invite). */
export const receiptSchema = z.strictObject({
  id: z.uuid(),
  kind: submissionKindSchema,
  label: z.string().min(1).max(80),
  status: receiptStatusSchema,
  reason: z.string().max(300).nullable(),
  createdAt: z.number().int().positive(),
});
export type Receipt = z.infer<typeof receiptSchema>;

export const statusResponseSchema = z.strictObject({
  receipts: z.array(receiptSchema).max(200),
  registrationClosesAt: z.number().int().positive().nullable(),
});
export type StatusResponse = z.infer<typeof statusResponseSchema>;

export const receiptStatusLabels: Record<ReceiptStatus, string> = {
  pending: 'Pendente',
  approved: 'Aprovado',
  rejected: 'Recusado',
};

/** Label kept by the Worker for a receipt (no personal data beyond the chosen display name). */
export function receiptLabel(submission: Submission): string {
  switch (submission.kind) {
    case 'PlayerRegistration':
      return submission.displayName;
    case 'TeamCrest':
      return 'Escudo do time';
    case 'TeamProfile':
      return 'Dados do time';
    case 'CheckIn':
      return 'Check-in';
    case 'MatchResult':
      return `Resultado ${String(submission.homeGoals)} x ${String(submission.awayGoals)}`;
  }
}

/** Signed invite claims (the token is `v1.<base64url claims>.<base64url HMAC-SHA256>`). */
export const inviteClaimsSchema = z.strictObject({
  kid: z.string().regex(/^[a-z0-9]{1,16}$/),
  inv: z.uuid(),
  kind: inviteKindSchema,
  season: z.uuid(),
  team: z.uuid(),
  exp: z.number().int().positive(),
});
export type InviteClaims = z.infer<typeof inviteClaimsSchema>;
