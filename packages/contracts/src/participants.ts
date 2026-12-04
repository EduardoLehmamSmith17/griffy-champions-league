import { z } from 'zod';

/**
 * Public participant profiles (participants.json).
 * Mirror of Griffy.Application.Publishing.PublicParticipants (C#), checked against fixtures/participants.example.json.
 * Strict objects: any extra (possibly private) field makes the whole file invalid.
 */
export const PARTICIPANTS_SCHEMA_VERSION = 1;

/** Only hash-named images produced by the API are accepted, so published data can never point elsewhere. */
export const imagePathSchema = z.string().regex(/^images\/(participants|crests|brand)\/[a-f0-9]{64}\.webp$/);

export const clubBadgeSchema = z.strictObject({
  name: z.string().min(1).max(80),
  crestPath: imagePathSchema.nullable(),
  primaryColor: z.string().regex(/^#[0-9a-fA-F]{6}$/),
});

export const publicParticipantSchema = z.strictObject({
  id: z.uuid(),
  displayName: z.string().min(1).max(40),
  photoPath: imagePathSchema.nullable(),
  platforms: z.array(z.strictObject({ code: z.string().min(1).max(20), name: z.string().min(1).max(40) })),
  identities: z.array(
    z.strictObject({
      kind: z.enum(['Psn', 'XboxGamertag', 'EaId', 'Steam', 'Nintendo', 'Other']),
      value: z.string().min(1).max(64),
    }),
  ),
  /** Club the player is defending now (latest championship), shown next to the photo. */
  club: clubBadgeSchema.nullable(),
  /** Archived: hidden from the players list, kept for names in history and statistics. */
  archived: z.boolean(),
  /** D13: Ultimate Team per game version. Absent when the player has none. */
  ultimateTeams: z
    .array(
      z.strictObject({
        gameVersion: z.string().min(1).max(80),
        name: z.string().min(1).max(40),
        crestPath: imagePathSchema.nullable(),
      }),
    )
    .optional(),
});

export const publicParticipantsSchema = z.strictObject({
  schemaVersion: z.literal(PARTICIPANTS_SCHEMA_VERSION),
  generatedAt: z.iso.datetime({ offset: true }),
  participants: z.array(publicParticipantSchema),
});

export type PublicParticipant = z.infer<typeof publicParticipantSchema>;
export type PublicParticipants = z.infer<typeof publicParticipantsSchema>;

export function parseParticipants(data: unknown): PublicParticipants {
  return publicParticipantsSchema.parse(data);
}

export const identityKindLabels: Record<PublicParticipant['identities'][number]['kind'], string> = {
  Psn: 'PSN ID',
  XboxGamertag: 'Xbox Gamertag',
  EaId: 'EA ID',
  Steam: 'Steam',
  Nintendo: 'Nintendo',
  Other: 'Outro',
};
