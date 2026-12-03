import { z } from 'zod';
import { imagePathSchema } from './participants';

/**
 * D14 Clubs teams (teams.json). Mirror of Griffy.Application.Publishing.PublicTeams (C#). Only teams registered in a
 * published championship appear; the file exists only when there is one.
 */
export const TEAMS_SCHEMA_VERSION = 1;

export const playerPositionSchema = z.enum(['Goalkeeper', 'Defender', 'Midfielder', 'Forward']);
export const rosterRoleSchema = z.enum(['Player', 'Captain', 'ViceCaptain']);
export type PlayerPosition = z.infer<typeof playerPositionSchema>;
export type RosterRole = z.infer<typeof rosterRoleSchema>;

const color = z.string().regex(/^#[0-9A-F]{6}$/);

export const publicTeamSchema = z.strictObject({
  id: z.uuid(),
  name: z.string().min(2).max(40),
  shortName: z.string().regex(/^[A-Z0-9]{2,5}$/),
  primaryColor: color,
  secondaryColor: color.nullable(),
  platform: z.strictObject({ code: z.string().min(1).max(20), name: z.string().min(1).max(40) }),
  crestPath: imagePathSchema.nullable(),
  seasons: z.array(
    z.strictObject({
      seasonId: z.uuid(),
      roster: z.array(
        z.strictObject({
          participantId: z.uuid(),
          position: playerPositionSchema,
          role: rosterRoleSchema,
        }),
      ),
    }),
  ),
});

export const publicTeamsSchema = z.strictObject({
  schemaVersion: z.literal(TEAMS_SCHEMA_VERSION),
  generatedAt: z.iso.datetime({ offset: true }),
  teams: z.array(publicTeamSchema),
});

export type PublicTeam = z.infer<typeof publicTeamSchema>;
export type PublicTeams = z.infer<typeof publicTeamsSchema>;

export function parseTeams(data: unknown): PublicTeams {
  return publicTeamsSchema.parse(data);
}

export const positionLabels: Record<PlayerPosition, string> = {
  Goalkeeper: 'Goleiro',
  Defender: 'Defensor',
  Midfielder: 'Meio-campo',
  Forward: 'Atacante',
};

export const roleLabels: Record<RosterRole, string> = {
  Player: 'Jogador',
  Captain: 'Capitão',
  ViceCaptain: 'Vice-capitão',
};
