import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig, loadEnv, type Plugin } from 'vite';
import { buildHeadersFile, normalizeDataOrigin } from './security-headers.ts';

const localDataRoot = resolve(import.meta.dirname, '../../.data/public');

/** Development only: serves the locally published JSON (.data/public) at /data, like R2 does in production. */
function localPublishedData(): Plugin {
  return {
    name: 'griffy-local-published-data',
    apply: 'serve',
    configureServer(server) {
      server.middlewares.use('/data', (req, res, next) => {
        const key = decodeURIComponent((req.url ?? '/').split('?')[0] ?? '/').replace(/^\/+/, '');
        if (!/^[a-z0-9][a-z0-9._/-]*\.json$/.test(key) || key.includes('..')) {
          res.statusCode = 404;
          res.end();
          return;
        }
        const file = join(localDataRoot, key);
        if (!file.startsWith(localDataRoot) || !existsSync(file)) {
          next();
          return;
        }
        res.setHeader('Content-Type', 'application/json; charset=utf-8');
        res.setHeader('Cache-Control', 'no-cache');
        res.end(readFileSync(file));
      });
    },
  };
}

/** Build only: writes dist/_headers (Cloudflare Pages) with the CSP and security headers. */
function securityHeaders(dataOrigin: string | undefined): Plugin {
  let outDir = 'dist';
  return {
    name: 'griffy-security-headers',
    apply: 'build',
    configResolved(config) {
      outDir = resolve(config.root, config.build.outDir);
    },
    closeBundle() {
      writeFileSync(join(outDir, '_headers'), buildHeadersFile({ dataOrigin }));
    },
  };
}

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');
  const dataOrigin = normalizeDataOrigin(env.PUBLIC_DATA_ORIGIN);

  return {
    plugins: [react(), tailwindcss(), localPublishedData(), securityHeaders(dataOrigin)],
    define: {
      'import.meta.env.VITE_PUBLIC_DATA_URL': JSON.stringify(dataOrigin ?? '/data'),
    },
    build: {
      sourcemap: false,
      // No inline assets: keeps CSP strict (no data: scripts or styles).
      assetsInlineLimit: 0,
    },
  };
});
