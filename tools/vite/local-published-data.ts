import { existsSync, readFileSync } from 'node:fs';
import type { IncomingMessage, ServerResponse } from 'node:http';
import { join, resolve, sep } from 'node:path';

/**
 * Development only: serves the locally published data (.data/public) at /data, as R2 does in production.
 * Shared by apps/admin and apps/public. Only hash-named images and lowercase JSON keys are served.
 */
const ALLOWED_KEY =
  /^([a-z0-9][a-z0-9._-]*\.json|images\/(participants|crests|brand)\/[a-f0-9]{64}\.webp|og\/[a-z-]+\.png)$/;

const contentTypes: Record<string, string> = {
  json: 'application/json; charset=utf-8',
  webp: 'image/webp',
  png: 'image/png',
};

type Next = () => void;

interface DevServerLike {
  middlewares: {
    use(path: string, handler: (req: IncomingMessage, res: ServerResponse, next: Next) => void): void;
  };
}

export function localPublishedData(repoRoot: string) {
  const dataRoot = resolve(repoRoot, '.data/public');
  return {
    name: 'griffy-local-published-data',
    apply: 'serve' as const,
    configureServer(server: DevServerLike) {
      server.middlewares.use('/data', (req, res, next) => {
        const key = decodeURIComponent((req.url ?? '/').split('?')[0] ?? '/').replace(/^\/+/, '');
        if (!ALLOWED_KEY.test(key)) {
          res.statusCode = 404;
          res.end();
          return;
        }

        const file = join(dataRoot, key);
        if (!file.startsWith(dataRoot + sep) || !existsSync(file)) {
          next();
          return;
        }

        const extension = key.split('.').pop() ?? '';
        res.setHeader('Content-Type', contentTypes[extension] ?? 'application/octet-stream');
        res.setHeader('X-Content-Type-Options', 'nosniff');
        res.setHeader('Cache-Control', 'no-cache');
        res.end(readFileSync(file));
      });
    },
  };
}
