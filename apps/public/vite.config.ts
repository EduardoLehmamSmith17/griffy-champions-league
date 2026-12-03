import { writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig, loadEnv, type Plugin } from 'vite';
import { localPublishedData } from '../../tools/vite/local-published-data.ts';
import { openGraphPages } from '../../tools/vite/og-pages.ts';
import { vendorChunk } from '../../tools/vite/chunks.ts';
import { buildHeadersFile, normalizeDataOrigin, normalizeInboxOrigin } from './security-headers.ts';

/** Build only: writes dist/_headers (Cloudflare Pages) with the CSP and security headers. */
function securityHeaders(
  dataOrigin: string | undefined,
  inboxOrigin: string | undefined,
  preview: boolean,
): Plugin {
  let outDir = 'dist';
  return {
    name: 'griffy-security-headers',
    apply: 'build',
    configResolved(config) {
      outDir = resolve(config.root, config.build.outDir);
    },
    closeBundle() {
      writeFileSync(join(outDir, '_headers'), buildHeadersFile({ dataOrigin, inboxOrigin, preview }));
    },
  };
}

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');
  const dataOrigin = normalizeDataOrigin(env.PUBLIC_DATA_ORIGIN);
  // MVP 2: the inbox Worker (manifest.publicWrite.inboxUrl must have this same origin).
  const inboxOrigin = normalizeInboxOrigin(env.PUBLIC_INBOX_ORIGIN);

  return {
    plugins: [
      react(),
      tailwindcss(),
      localPublishedData(resolve(import.meta.dirname, '../..')),
      securityHeaders(dataOrigin, inboxOrigin, env.PUBLIC_PREVIEW === 'true'),
      openGraphPages(dataOrigin ?? '/data'),
    ],
    define: {
      'import.meta.env.VITE_PUBLIC_DATA_URL': JSON.stringify(dataOrigin ?? '/data'),
    },
    build: {
      sourcemap: false,
      // No inline assets: keeps CSP strict (no data: scripts or styles).
      assetsInlineLimit: 0,
      rolldownOptions: { output: { manualChunks: vendorChunk } },
    },
  };
});
