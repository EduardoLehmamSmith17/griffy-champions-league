/**
 * Turns OCR output of a match result screen into score suggestions. Pure and deterministic (unit-tested).
 * The organizer always confirms: the OCR only suggests (PRD §13 — automation never decides results).
 */
export interface OcrWord {
  text: string;
  confidence: number;
  bbox: { x0: number; y0: number; x1: number; y1: number };
}

export interface ScoreCandidate {
  home: number;
  away: number;
  /** 0–100: OCR confidence weighted by how prominent (tall) the digits are on the screen. */
  confidence: number;
  source: 'pattern' | 'digits';
}

const MAX_GOALS = 30;
// Not part of a longer chain like a date (2026-11-28) or a time (12:30:45).
const SCORE_PATTERN = /(?<![\d:-])(\d{1,2})\s*[-–—:xX×]\s*(\d{1,2})(?![\d:-])/g;

const valid = (n: number) => Number.isInteger(n) && n >= 0 && n <= MAX_GOALS;
const height = (w: OcrWord) => w.bbox.y1 - w.bbox.y0;
const centerY = (w: OcrWord) => (w.bbox.y0 + w.bbox.y1) / 2;

/** Common OCR confusions on scoreboards. */
export function normalizeDigits(text: string): string {
  return text.replace(/[Oo]/g, '0').replace(/[Il|]/g, '1').replace(/[Ss]/g, '5').replace(/B/g, '8');
}

export function extractScoreCandidates(text: string, words: OcrWord[]): ScoreCandidate[] {
  const candidates: ScoreCandidate[] = [];
  const tallest = Math.max(1, ...words.map(height));

  // 1. Explicit "2 - 1" / "2:1" patterns in the recognized lines.
  for (const line of normalizeDigits(text).split('\n')) {
    for (const match of line.matchAll(SCORE_PATTERN)) {
      const home = Number(match[1]);
      const away = Number(match[2]);
      if (!valid(home) || !valid(away)) continue;
      const related = words.filter((w) => line.includes(w.text.trim()) && /\d/.test(w.text));
      const prominence = related.length > 0 ? Math.max(...related.map(height)) / tallest : 0.5;
      const ocr = related.length > 0 ? related.reduce((s, w) => s + w.confidence, 0) / related.length : 60;
      candidates.push({
        home,
        away,
        confidence: Math.round(ocr * (0.5 + prominence / 2)),
        source: 'pattern',
      });
    }
  }

  // 2. The two biggest standalone numbers on the same line (the big score of the result screen), left = home.
  const digits = words
    .map((w) => ({ ...w, text: normalizeDigits(w.text).replace(/[^\d]/g, '') }))
    .filter((w) => w.text.length > 0 && w.text.length <= 2 && valid(Number(w.text)))
    .sort((a, b) => height(b) - height(a));
  for (let i = 0; i < digits.length && i < 6; i++) {
    for (let j = i + 1; j < digits.length && j < 6; j++) {
      const a = digits[i];
      const b = digits[j];
      if (!a || !b) continue;
      const sameLine = Math.abs(centerY(a) - centerY(b)) < Math.max(height(a), height(b)) / 2;
      const similarSize = Math.min(height(a), height(b)) / Math.max(height(a), height(b)) > 0.6;
      if (!sameLine || !similarSize) continue;
      const [left, right] = a.bbox.x0 <= b.bbox.x0 ? [a, b] : [b, a];
      const prominence = Math.max(height(a), height(b)) / tallest;
      candidates.push({
        home: Number(left.text),
        away: Number(right.text),
        confidence: Math.round(((a.confidence + b.confidence) / 2) * (0.5 + prominence / 2)),
        source: 'digits',
      });
    }
  }

  // Best first; same score suggested twice keeps the highest confidence.
  const best = new Map<string, ScoreCandidate>();
  for (const c of candidates.sort((x, y) => y.confidence - x.confidence)) {
    const key = `${c.home}-${c.away}`;
    if (!best.has(key)) best.set(key, c);
  }
  return [...best.values()].slice(0, 5);
}
