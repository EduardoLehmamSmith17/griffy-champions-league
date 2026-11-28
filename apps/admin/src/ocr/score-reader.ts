import { extractScoreCandidates, type OcrWord, type ScoreCandidate } from './parse-score';

/** Region of the image to read, in image pixels. */
export interface CropRect {
  x: number;
  y: number;
  width: number;
  height: number;
}

/**
 * Prepares the photo for OCR: crop, upscale small regions, grayscale, contrast stretch and, when the scoreboard is
 * light text on a dark background (EA FC result screen), invert so digits become dark on light.
 */
export function preprocess(
  image: CanvasImageSource & { width: number; height: number },
  crop?: CropRect,
): HTMLCanvasElement {
  const area = crop ?? { x: 0, y: 0, width: image.width, height: image.height };
  const scale = Math.min(4, Math.max(1, 900 / Math.max(1, area.height)));
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(area.width * scale);
  canvas.height = Math.round(area.height * scale);
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  if (!ctx) throw new Error('Canvas indisponível neste navegador.');
  ctx.imageSmoothingQuality = 'high';
  ctx.drawImage(image, area.x, area.y, area.width, area.height, 0, 0, canvas.width, canvas.height);

  const pixels = ctx.getImageData(0, 0, canvas.width, canvas.height);
  const data = pixels.data;
  let min = 255;
  let max = 0;
  let sum = 0;
  for (let i = 0; i < data.length; i += 4) {
    const gray = 0.299 * (data[i] ?? 0) + 0.587 * (data[i + 1] ?? 0) + 0.114 * (data[i + 2] ?? 0);
    data[i] = gray;
    min = Math.min(min, gray);
    max = Math.max(max, gray);
    sum += gray;
  }
  const invert = sum / (data.length / 4) < 128;
  const range = Math.max(1, max - min);
  for (let i = 0; i < data.length; i += 4) {
    let value = (((data[i] ?? 0) - min) / range) * 255;
    if (invert) value = 255 - value;
    data[i] = data[i + 1] = data[i + 2] = value;
  }
  ctx.putImageData(pixels, 0, 0);
  return canvas;
}

/**
 * Reads the score from a photo of the result screen, entirely in this browser (local OCR, no upload anywhere).
 * Returns suggestions only; the organizer confirms the result.
 */
export async function readScore(
  file: File,
  crop?: CropRect,
): Promise<{ candidates: ScoreCandidate[]; text: string }> {
  const bitmap = await createImageBitmap(file);
  try {
    const canvas = preprocess(bitmap, crop);
    const { createWorker, OEM, PSM } = await import('tesseract.js');
    const worker = await createWorker('eng', OEM.LSTM_ONLY, {
      workerPath: '/ocr/worker.min.js',
      corePath: '/ocr/core',
      langPath: '/ocr/lang',
      gzip: true,
      workerBlobURL: false,
    });
    try {
      await worker.setParameters({
        tessedit_char_whitelist: '0123456789-:xX ',
        tessedit_pageseg_mode: PSM.SPARSE_TEXT,
      });
      const { data } = await worker.recognize(canvas, {}, { blocks: true, text: true });
      const words: OcrWord[] = (data.blocks ?? []).flatMap((b) =>
        b.paragraphs.flatMap((p) =>
          p.lines.flatMap((l) =>
            l.words.map((w) => ({ text: w.text, confidence: w.confidence, bbox: w.bbox })),
          ),
        ),
      );
      return { candidates: extractScoreCandidates(data.text, words), text: data.text };
    } finally {
      await worker.terminate();
    }
  } finally {
    bitmap.close();
  }
}
