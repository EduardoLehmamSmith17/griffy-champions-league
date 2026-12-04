import { z } from 'zod';

/**
 * Public verifier of the Griffy draw, algorithm "griffy-draw/1" (ADR-003).
 * Mirror of Griffy.Domain.Draw.GriffyDraw (C#). Both are checked against test-vectors/draw/*.json,
 * so a draw computed by the API is reproduced bit for bit here, in the visitor's browser.
 *
 * Uses only the Web Crypto API (SHA-256 and HMAC-SHA256), available in browsers and Node.
 */
export const DRAW_ALGORITHM = 'griffy-draw/1';

const entrantSchema = z.object({ id: z.string(), name: z.string(), platform: z.string() });
const clubSchema = z.object({ id: z.string(), name: z.string(), starsTenths: z.number().int() });

export const drawInputsSchema = z.object({
  algorithm: z.string(),
  seasonId: z.string(),
  divisionId: z.string(),
  season: z.string(),
  division: z.string(),
  pools: z.array(
    z.object({
      platforms: z.array(z.string()),
      entrants: z.array(entrantSchema),
      groupSizes: z.array(z.number().int().positive()),
    }),
  ),
  clubs: z
    .object({
      guaranteed: z.array(clubSchema),
      cutoffBand: z.array(clubSchema),
      cutoffSlots: z.number().int().nonnegative(),
    })
    .nullable(),
});

export const drawResultSchema = z.object({
  groups: z.array(
    z.object({ name: z.string(), platforms: z.array(z.string()), participantIds: z.array(z.string()) }),
  ),
  clubs: z.array(z.object({ participantId: z.string(), clubId: z.string() })),
  steps: z.array(
    z.object({
      order: z.number().int(),
      kind: z.enum(['group', 'club']),
      participantId: z.string(),
      group: z.string().nullable(),
      clubId: z.string().nullable(),
    }),
  ),
});

export type DrawInputs = z.infer<typeof drawInputsSchema>;
export type DrawResult = z.infer<typeof drawResultSchema>;

const encoder = new TextEncoder();

function hexToBytes(hex: string): Uint8Array<ArrayBuffer> {
  if (!/^([0-9a-f]{2})+$/i.test(hex)) throw new Error('Invalid hex.');
  const bytes = new Uint8Array(hex.length / 2);
  for (let i = 0; i < bytes.length; i++) bytes[i] = parseInt(hex.slice(i * 2, i * 2 + 2), 16);
  return bytes;
}

function bytesToHex(bytes: ArrayBuffer | Uint8Array): string {
  return [...new Uint8Array(bytes)].map((b) => b.toString(16).padStart(2, '0')).join('');
}

export async function sha256Hex(data: Uint8Array<ArrayBuffer>): Promise<string> {
  return bytesToHex(await crypto.subtle.digest('SHA-256', data));
}

export const inputsHash = (canonical: string) => sha256Hex(encoder.encode(canonical));

export const commitmentOf = (seedHex: string) => sha256Hex(hexToBytes(seedHex));

/** HMAC-SHA256(key = seed, message = inputsHash || counter BE64) stream, read as uint32 BE. */
class DrawRng {
  private block = new Uint8Array(0);
  private position = 32;
  private counter = 0n;

  private constructor(
    private readonly key: CryptoKey,
    private readonly hash: Uint8Array,
  ) {}

  static async create(seedHex: string, inputsHashBytes: Uint8Array): Promise<DrawRng> {
    const key = await crypto.subtle.importKey(
      'raw',
      hexToBytes(seedHex),
      { name: 'HMAC', hash: 'SHA-256' },
      false,
      ['sign'],
    );
    return new DrawRng(key, inputsHashBytes);
  }

  private async nextUint32(): Promise<number> {
    if (this.position + 4 > 32) {
      const message = new Uint8Array(this.hash.length + 8);
      message.set(this.hash);
      new DataView(message.buffer).setBigUint64(this.hash.length, this.counter++, false);
      this.block = new Uint8Array(await crypto.subtle.sign('HMAC', this.key, message));
      this.position = 0;
    }

    const value = new DataView(this.block.buffer).getUint32(this.position, false);
    this.position += 4;
    return value;
  }

  /** Uniform integer in [0, n) by rejection sampling (no modulo bias). */
  async uniform(n: number): Promise<number> {
    const limit = Math.floor(4294967296 / n) * n;
    for (;;) {
      const x = await this.nextUint32();
      if (x < limit) return x % n;
    }
  }

  /** Fisher–Yates (Durstenfeld), from the last position down. */
  async shuffle<T>(items: readonly T[]): Promise<T[]> {
    const list = [...items];
    for (let i = list.length - 1; i > 0; i--) {
      const j = await this.uniform(i + 1);
      [list[i], list[j]] = [list[j] as T, list[i] as T];
    }
    return list;
  }
}

/** A, B, … Z, AA, AB … */
export function groupName(index: number): string {
  let name = '';
  let n = index + 1;
  while (n > 0) {
    n--;
    name = String.fromCharCode(65 + (n % 26)) + name;
    n = Math.floor(n / 26);
  }
  return name;
}

const ordinal = (a: string, b: string) => (a < b ? -1 : a > b ? 1 : 0);

/**
 * Distribution between the parallel competitions of an event, algorithm "griffy-distribution/1" (MVP 3, E3).
 * Mirror of Griffy.Domain.Draw.GriffyDistribution (C#), checked against test-vectors/distribution/*.json.
 * random: the first competition is drawn, each bucket is shuffled and dealt in turn (A, B, C, A…);
 * zigzag: snake by the published ranking (1st→A, 2nd→B … then back), with no random numbers.
 */
export const DISTRIBUTION_ALGORITHM = 'griffy-distribution/1';

export const distributionInputsSchema = z.object({
  algorithm: z.string(),
  eventId: z.string(),
  event: z.string(),
  mode: z.enum(['random', 'zigzag']),
  targets: z.array(z.object({ id: z.string(), name: z.string() })),
  buckets: z.array(z.object({ platforms: z.array(z.string()), entrants: z.array(entrantSchema) })),
});

export type DistributionInputs = z.infer<typeof distributionInputsSchema>;

/** Position k of the snake over n competitions: 0, 1 … n-1, n-1 … 1, 0, 0, 1 … */
export const snake = (k: number, n: number) => (Math.floor(k / n) % 2 === 0 ? k % n : n - 1 - (k % n));

export async function runDistribution(canonicalInputs: string, seedHex: string): Promise<DrawResult> {
  const inputs = distributionInputsSchema.parse(JSON.parse(canonicalInputs));
  if (inputs.algorithm !== DISTRIBUTION_ALGORITHM)
    throw new Error(`Algoritmo não suportado: ${inputs.algorithm}`);
  const n = inputs.targets.length;
  if (n < 2) throw new Error('A distribuição precisa de pelo menos duas competições.');

  const hash = new Uint8Array(await crypto.subtle.digest('SHA-256', encoder.encode(canonicalInputs)));
  const rng = await DrawRng.create(seedHex, hash);
  const random = inputs.mode === 'random';
  const members: string[][] = inputs.targets.map(() => []);
  const steps: DrawResult['steps'] = [];
  const start = random ? await rng.uniform(n) : 0;
  let k = 0;
  for (const bucket of inputs.buckets) {
    const ids = bucket.entrants.map((e) => e.id);
    const order = random ? await rng.shuffle(ids) : ids;
    for (const id of order) {
      const target = random ? (start + k) % n : snake(k, n);
      k++;
      members[target]?.push(id);
      steps.push({
        order: steps.length + 1,
        kind: 'group',
        participantId: id,
        group: inputs.targets[target]?.name ?? '',
        clubId: null,
      });
    }
  }

  const groups = inputs.targets.map((t, i) => ({
    name: t.name,
    platforms: [],
    participantIds: members[i] ?? [],
  }));
  return { groups, clubs: [], steps };
}

/**
 * New clubs for finalists in a club conflict, algorithm "griffy-clubs/1" (MVP 3, E4, D23).
 * Mirror of Griffy.Domain.Draw.GriffyClubDraw (C#), checked against test-vectors/clubs/*.json.
 * For each band of stars (in published order): shuffle the free clubs, shuffle the players, the i-th player gets the i-th club.
 */
export const CLUB_DRAW_ALGORITHM = 'griffy-clubs/1';

export const clubDrawInputsSchema = z.object({
  algorithm: z.string(),
  eventId: z.string(),
  event: z.string(),
  seasonId: z.string(),
  bands: z.array(
    z.object({
      starsTenths: z.number().int(),
      entrants: z.array(entrantSchema),
      clubs: z.array(clubSchema),
    }),
  ),
});

export type ClubDrawInputs = z.infer<typeof clubDrawInputsSchema>;

export async function runClubDraw(canonicalInputs: string, seedHex: string): Promise<DrawResult> {
  const inputs = clubDrawInputsSchema.parse(JSON.parse(canonicalInputs));
  if (inputs.algorithm !== CLUB_DRAW_ALGORITHM)
    throw new Error(`Algoritmo não suportado: ${inputs.algorithm}`);

  const hash = new Uint8Array(await crypto.subtle.digest('SHA-256', encoder.encode(canonicalInputs)));
  const rng = await DrawRng.create(seedHex, hash);
  const clubs: DrawResult['clubs'] = [];
  const steps: DrawResult['steps'] = [];
  for (const band of inputs.bands) {
    if (band.clubs.length < band.entrants.length) throw new Error('Clubes livres insuficientes na faixa.');
    const shuffledClubs = await rng.shuffle(band.clubs.map((c) => c.id));
    const shuffledEntrants = await rng.shuffle(band.entrants.map((e) => e.id));
    shuffledEntrants.forEach((participantId, i) => {
      const clubId = shuffledClubs[i] ?? '';
      clubs.push({ participantId, clubId });
      steps.push({ order: steps.length + 1, kind: 'club', participantId, group: null, clubId });
    });
  }

  return { groups: [], clubs, steps };
}

/** Names of everyone in the published inputs of a draw or a distribution (players and clubs). */
export function inputNames(canonicalInputs: string): Map<string, string> {
  const map = new Map<string, string>();
  let raw: unknown;
  try {
    raw = JSON.parse(canonicalInputs);
  } catch {
    return map;
  }

  const draw = drawInputsSchema.safeParse(raw);
  if (draw.success) {
    for (const pool of draw.data.pools) for (const e of pool.entrants) map.set(e.id, e.name);
    for (const c of [...(draw.data.clubs?.guaranteed ?? []), ...(draw.data.clubs?.cutoffBand ?? [])])
      map.set(c.id, c.name);
    return map;
  }

  const distribution = distributionInputsSchema.safeParse(raw);
  if (distribution.success) {
    for (const bucket of distribution.data.buckets) for (const e of bucket.entrants) map.set(e.id, e.name);
    return map;
  }

  const clubDraw = clubDrawInputsSchema.safeParse(raw);
  if (clubDraw.success)
    for (const band of clubDraw.data.bands) {
      for (const e of band.entrants) map.set(e.id, e.name);
      for (const c of band.clubs) map.set(c.id, c.name);
    }
  return map;
}

/** Recomputes the draw exactly as the API did. */
export async function runDraw(canonicalInputs: string, seedHex: string): Promise<DrawResult> {
  const inputs = drawInputsSchema.parse(JSON.parse(canonicalInputs));
  if (inputs.algorithm !== DRAW_ALGORITHM) throw new Error(`Algoritmo não suportado: ${inputs.algorithm}`);

  const hash = new Uint8Array(await crypto.subtle.digest('SHA-256', encoder.encode(canonicalInputs)));
  const rng = await DrawRng.create(seedHex, hash);
  const groups: DrawResult['groups'] = [];
  const steps: DrawResult['steps'] = [];
  let letter = 0;

  for (const pool of inputs.pools) {
    // Formats without groups only draw clubs: their pools carry no group sizes.
    if (pool.groupSizes.length === 0) continue;
    const order = await rng.shuffle(pool.entrants.map((e) => e.id));
    let offset = 0;
    for (const size of pool.groupSizes) {
      const name = groupName(letter++);
      const members = order.slice(offset, offset + size);
      offset += size;
      groups.push({ name, platforms: pool.platforms, participantIds: members });
      for (const id of members)
        steps.push({ order: steps.length + 1, kind: 'group', participantId: id, group: name, clubId: null });
    }
  }

  const clubs: DrawResult['clubs'] = [];
  if (inputs.clubs) {
    const entrants = inputs.pools.flatMap((p) => p.entrants.map((e) => e.id)).sort(ordinal);
    const cutoff = (await rng.shuffle(inputs.clubs.cutoffBand.map((c) => c.id))).slice(
      0,
      inputs.clubs.cutoffSlots,
    );
    const finalPool = [...inputs.clubs.guaranteed.map((c) => c.id), ...cutoff].sort(ordinal);
    const shuffledClubs = await rng.shuffle(finalPool);
    const shuffledEntrants = await rng.shuffle(entrants);
    shuffledEntrants.forEach((participantId, i) => {
      const clubId = shuffledClubs[i] ?? '';
      clubs.push({ participantId, clubId });
      steps.push({ order: steps.length + 1, kind: 'club', participantId, group: null, clubId });
    });
  }

  return { groups, clubs, steps };
}

export interface DrawVerification {
  inputsHashMatches: boolean;
  commitmentMatches: boolean;
  resultMatches: boolean;
  recomputed: DrawResult | null;
}

/**
 * Full public check: the inputs published before the draw hash to the published value, the revealed seed hashes to
 * the commitment published before the draw, and running the algorithm reproduces the published result.
 */
export async function verifyDraw(draw: {
  inputsCanonical: string;
  inputsHash: string;
  commitment: string;
  seed: string;
  result: DrawResult;
}): Promise<DrawVerification> {
  const inputsHashMatches = (await inputsHash(draw.inputsCanonical)) === draw.inputsHash;
  const commitmentMatches = (await commitmentOf(draw.seed)) === draw.commitment;
  let recomputed: DrawResult | null;
  try {
    const algorithm = (JSON.parse(draw.inputsCanonical) as { algorithm?: unknown }).algorithm;
    recomputed =
      algorithm === DISTRIBUTION_ALGORITHM
        ? await runDistribution(draw.inputsCanonical, draw.seed)
        : algorithm === CLUB_DRAW_ALGORITHM
          ? await runClubDraw(draw.inputsCanonical, draw.seed)
          : await runDraw(draw.inputsCanonical, draw.seed);
  } catch {
    recomputed = null;
  }

  const comparable = (r: DrawResult) => JSON.stringify({ groups: r.groups, clubs: r.clubs });
  const resultMatches = recomputed !== null && comparable(recomputed) === comparable(draw.result);
  return { inputsHashMatches, commitmentMatches, resultMatches, recomputed };
}
