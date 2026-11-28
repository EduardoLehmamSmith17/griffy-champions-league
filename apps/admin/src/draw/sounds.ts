/**
 * Original sound effects for the draw, synthesized with the Web Audio API (no audio files, no third-party music).
 * The UEFA Champions League anthem is copyrighted and is not bundled; the organizer may pick a local audio file
 * of their own in the presentation screen.
 */
let context: AudioContext | null = null;

function ctx(): AudioContext {
  context ??= new AudioContext();
  return context;
}

function tone(
  frequency: number,
  start: number,
  duration: number,
  volume = 0.12,
  type: OscillatorType = 'triangle',
) {
  const audio = ctx();
  const osc = audio.createOscillator();
  const gain = audio.createGain();
  osc.type = type;
  osc.frequency.value = frequency;
  const t = audio.currentTime + start;
  gain.gain.setValueAtTime(0.0001, t);
  gain.gain.exponentialRampToValueAtTime(volume, t + 0.03);
  gain.gain.exponentialRampToValueAtTime(0.0001, t + duration);
  osc.connect(gain).connect(audio.destination);
  osc.start(t);
  osc.stop(t + duration + 0.05);
}

/** Short ascending arpeggio when a ball opens. */
export function playReveal() {
  [523.25, 659.25, 783.99, 1046.5].forEach((f, i) => tone(f, i * 0.08, 0.6, 0.1));
}

/** Majestic original fanfare (D major) for the opening and the final composition. */
export function playFanfare() {
  const chords: [number, number[]][] = [
    [0, [293.66, 369.99, 440.0]],
    [0.45, [392.0, 493.88, 587.33]],
    [0.9, [440.0, 554.37, 659.25]],
    [1.5, [587.33, 739.99, 880.0]],
  ];
  for (const [at, notes] of chords) {
    for (const n of notes) tone(n, at, at === 1.5 ? 1.6 : 0.5, 0.07, 'sawtooth');
    tone(notes[0] ?? 293.66 / 2, at, at === 1.5 ? 1.6 : 0.5, 0.08, 'sine');
  }
}
