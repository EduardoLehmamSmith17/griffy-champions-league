import { z } from 'zod';
import { imagePathSchema } from './participants';

/**
 * Public manifest (root of the public site data).
 * Mirror of Griffy.Application.Publishing.PublicManifest (C#). Both sides are checked against
 * fixtures/manifest.example.json, so any change must update the C# record, this schema and the fixture.
 */
export const MANIFEST_SCHEMA_VERSION = 1;

export const publicFileRefSchema = z.strictObject({
  path: z.string().min(1),
  sha256: z.string().regex(/^[a-f0-9]{64}$/),
});

export const publicManifestSchema = z.strictObject({
  schemaVersion: z.literal(MANIFEST_SCHEMA_VERSION),
  generatedAt: z.iso.datetime({ offset: true }),
  league: z.strictObject({
    name: z.string().min(1).max(120),
    tagline: z.string().min(1).max(140).nullable(),
    /** League logo (site icon, header and arts); null shows the built-in emblem. */
    // Optional: a manifest published before the field existed stays valid (deploy before republish).
    logoPath: imagePathSchema.nullable().optional(),
    /** Instagram profile without @. */
    instagram: z
      .string()
      .regex(/^[A-Za-z0-9._]{1,30}$/)
      .nullable()
      .optional(),
    /** E8 (LGPD): public e-mail for data requests (privacy page). Optional for older manifests. */
    contactEmail: z.email().max(254).nullable().optional(),
  }),
  currentSeason: z.string().min(1).nullable(),
  /**
   * MVP 2 (ADR-007): address of the inbox Worker and Turnstile site key (both public), present only when the
   * organizer configured the public write channel. The CSP of the build must allow the same origin.
   */
  publicWrite: z
    .strictObject({
      // https, or http on loopback only for the local test mode (docs/setup-local.md, section 10).
      inboxUrl: z
        .url({ protocol: /^https?$/ })
        .max(200)
        .refine(
          (url) => url.startsWith('https://') || /^http:\/\/(localhost|127\.0\.0\.1)(:\d+)?\/?$/.test(url),
          'inboxUrl must be https (http only on loopback)',
        ),
      turnstileSiteKey: z.string().regex(/^[0-9A-Za-z_-]{10,100}$/),
    })
    .optional(),
  /**
   * ADR-010 feature flags (camelCase name -> on). Optional: a manifest without it means every new feature is off.
   * Unknown names are accepted so an older site keeps working when a newer API publishes a new flag.
   */
  features: z
    .record(z.string().regex(/^[a-z][A-Za-z0-9]{0,39}$/), z.boolean())
    .refine((flags) => Object.keys(flags).length <= 50, 'too many feature flags')
    .optional(),
  files: z.record(z.string(), publicFileRefSchema),
});

export type PublicManifest = z.infer<typeof publicManifestSchema>;

/** Feature flags the public site and the admin know (ADR-010). */
export type FeatureFlag = 'events';

/** True only when the manifest explicitly turns the feature on (absent manifest or flag = off). */
export function isFeatureOn(
  manifest: Pick<PublicManifest, 'features'> | null | undefined,
  flag: FeatureFlag,
): boolean {
  return manifest?.features?.[flag] === true;
}

export function parseManifest(data: unknown): PublicManifest {
  return publicManifestSchema.parse(data);
}
