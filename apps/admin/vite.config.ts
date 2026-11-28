import { resolve } from 'node:path';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';
import { localPublishedData } from '../../tools/vite/local-published-data.ts';
import { vendorChunk } from '../../tools/vite/chunks.ts';
import { localDevToken } from '../../tools/vite/local-token.ts';
import { ocrAssets } from '../../tools/vite/ocr-assets.ts';

// Local admin only. Bound to localhost; the origin must match Api:AdminOrigin (CORS).
// Published images are read from /data in development (local folder) or from VITE_PUBLIC_DATA_URL (R2).
export default defineConfig({
  plugins: [
    react(),
    tailwindcss(),
    localPublishedData(resolve(import.meta.dirname, '../..')),
    ocrAssets(import.meta.dirname),
    localDevToken(),
  ],
  server: { host: 'localhost', port: 5173, strictPort: true },
  preview: { host: 'localhost', port: 5173, strictPort: true },
  build: { sourcemap: false, rolldownOptions: { output: { manualChunks: vendorChunk } } },
});
