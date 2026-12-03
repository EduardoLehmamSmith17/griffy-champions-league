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

export const inviteKindSchema = z.enum(['captain', 'player']);
export type InviteKind = z.infer<typeof inviteKindSchema>;

export const submissionKindSchema = z.enum(['PlayerRegistration', 'TeamCrest']);
export type SubmissionKind = z.infer<typeof submissionKindSchema>;

/** What each invite may send (captain: squad and crest; player: own registration). */
export const inviteAllows: Record<InviteKind, readonly SubmissionKind[]> = {
  captain: ['PlayerRegistration', 'TeamCrest'],
  player: ['PlayerRegistration'],
};

export const identityKindSchema = z.enum(['Psn', 'XboxGamertag', 'EaId', 'Steam', 'Nintendo', 'Other']);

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

export const submissionSchema = z.discriminatedUnion('kind', [playerRegistrationSchema, teamCrestSchema]);
export type Submission = z.infer<typeof submissionSchema>;

/** JSON body of POST /v1/submissions. */
export const submissionEnvelopeSchema = z.strictObject({
  turnstileToken: z.string().min(1).max(2048),
  submission: playerRegistrationSchema,
});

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
