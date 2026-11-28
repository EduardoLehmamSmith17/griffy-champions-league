import { existsSync, readFileSync } from 'node:fs';
import type { IncomingMessage, ServerResponse } from 'node:http';
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';

/**
 * Serves the OCR engine (tesseract.js, Apache-2.0) from our own origin under /ocr/: worker, LSTM wasm cores and the
 * English digits model. tesseract.js would otherwise download them from a public CDN at run time (D3/D10: no runtime
 * third-party dependency, works offline, no data leaves the machine).
 */
const CORE_FILES = [
  'tesseract-core-lstm.wasm.js',
  'tesseract-core-simd-lstm.wasm.js',
  'tesseract-core-relaxedsimd-lstm.wasm.js',
];

interface DevServerLike {
  middlewares: {
    use(path: string, handler: (req: IncomingMessage, res: ServerResponse, next: () => void) => void): void;
  };
}

interface EmitContext {
  emitFile(file: { type: 'asset'; fileName: string; source: Uint8Array }): void;
}

function assetMap(appRoot: string): Map<string, string> {
  const require = createRequire(join(appRoot, 'package.json'));
  const tesseract = dirname(require.resolve('tesseract.js/package.json'));
  const core = dirname(require.resolve('tesseract.js-core/package.json'));
  const lang = dirname(require.resolve('@tesseract.js-data/eng/package.json'));
  const map = new Map<string, string>([
    ['worker.min.js', join(tesseract, 'dist', 'worker.min.js')],
    ['lang/eng.traineddata.gz', join(lang, '4.0.0_best_int', 'eng.traineddata.gz')],
  ]);
  for (const file of CORE_FILES) map.set(`core/${file}`, join(core, file));
  return map;
}

const contentType = (name: string) =>
  name.endsWith('.gz') ? 'application/gzip' : 'text/javascript; charset=utf-8';

export function ocrAssets(appRoot: string) {
  const assets = assetMap(appRoot);
  return {
    name: 'griffy-ocr-assets',
    configureServer(server: DevServerLike) {
      server.middlewares.use('/ocr', (req, res, next) => {
        const key = (req.url ?? '/').split('?')[0]?.replace(/^\/+/, '') ?? '';
        const file = assets.get(key);
        if (!file || !existsSync(file)) {
          next();
          return;
        }
        res.setHeader('Content-Type', contentType(key));
        res.setHeader('Cache-Control', 'public, max-age=86400');
        res.end(readFileSync(file));
      });
    },
    generateBundle(this: EmitContext) {
      for (const [key, file] of assets) {
        this.emitFile({ type: 'asset', fileName: `ocr/${key}`, source: readFileSync(file) });
      }
    },
  };
}
