import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  ChevronLeft,
  ChevronRight,
  Lock,
  Maximize,
  Music,
  Pause,
  Play,
  SkipForward,
  Volume2,
  VolumeX,
  X,
} from 'lucide-react';
import { formatStars } from '@griffy/contracts';
import { Avatar, Button, ClubCrest, Emblem, cn } from '@griffy/ui';
import { publicDataUrl } from '../api';
import type { DrawPresentation as Presentation } from '../types';
import { playFanfare, playReveal } from './sounds';

type Phase = 'shaking' | 'reveal';

const SHAKE_MS = 1400;

/**
 * Champions-style presentation (PRD §7, D6). The result was computed when the draw was prepared: this screen ONLY
 * reveals it. Each reveal: the pot with one ball per pending item shakes, a ball comes out and opens.
 * Keyboard: → / Space next · ← previous · P play/pause · S sound · F full screen · Esc close.
 */
export function DrawPresentation({
  data,
  onClose,
  onConfirm,
  confirming,
}: {
  data: Presentation;
  onClose: () => void;
  onConfirm?: (() => void) | undefined;
  confirming?: boolean;
}) {
  const [index, setIndex] = useState(-1); // -1 = opening screen
  const [phase, setPhase] = useState<Phase>('reveal');
  const [playing, setPlaying] = useState(false);
  const [sound, setSound] = useState(true);
  const [music, setMusic] = useState<string | null>(null);
  const root = useRef<HTMLDivElement>(null);
  const audio = useRef<HTMLAudioElement>(null);
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);
  const total = data.steps.length;
  const finished = index >= total;

  const entrants = useMemo(() => new Map(data.entrants.map((e) => [e.id, e])), [data.entrants]);
  const clubs = useMemo(() => new Map(data.clubs.map((c) => [c.id, c])), [data.clubs]);
  const clubOf = useMemo(
    () => new Map(data.steps.filter((s) => s.kind === 'club').map((s) => [s.participantId, s.clubId])),
    [data.steps],
  );
  const step = index >= 0 && index < total ? data.steps[index] : undefined;
  const revealedCount = phase === 'reveal' ? index + 1 : index;
  const revealed = data.steps.slice(0, Math.max(0, Math.min(revealedCount, total)));

  // Balls left in the pot for the current kind of reveal (groups first, then clubs).
  const ballsLeft = step
    ? data.steps.filter((s, i) => s.kind === step.kind && i >= index).length - (phase === 'reveal' ? 1 : 0)
    : 0;

  const goTo = useCallback(
    (target: number, animate: boolean) => {
      if (timer.current) clearTimeout(timer.current);
      setIndex(target);
      if (!animate || target < 0 || target >= total) {
        setPhase('reveal');
        if (target >= total && sound) playFanfare();
        return;
      }
      setPhase('shaking');
      timer.current = setTimeout(() => {
        setPhase('reveal');
        if (sound) playReveal();
      }, SHAKE_MS);
    },
    [sound, total],
  );

  const next = useCallback(() => {
    if (index >= total || phase === 'shaking') return;
    if (index < 0 && sound) playFanfare();
    goTo(index + 1, true);
  }, [goTo, index, phase, sound, total]);

  const previous = () => goTo(Math.max(index - 1, -1), false);

  useEffect(() => {
    if (!playing || finished || phase === 'shaking') return;
    const autoplay = setTimeout(next, index < 0 ? 1200 : 2600);
    return () => clearTimeout(autoplay);
  }, [playing, finished, index, phase, next]);

  useEffect(
    () => () => {
      if (timer.current) clearTimeout(timer.current);
    },
    [],
  );

  useEffect(() => {
    if (music) return () => URL.revokeObjectURL(music);
  }, [music]);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.target instanceof HTMLInputElement) return;
      if (event.key === 'ArrowRight' || event.key === ' ') {
        event.preventDefault();
        next();
      } else if (event.key === 'ArrowLeft') previous();
      else if (event.key.toLowerCase() === 'p') setPlaying((p) => !p);
      else if (event.key.toLowerCase() === 's') setSound((s) => !s);
      else if (event.key.toLowerCase() === 'f') void root.current?.requestFullscreen?.();
      else if (event.key === 'Escape' && !document.fullscreenElement) onClose();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  });

  const start = () => {
    if (music) void audio.current?.play();
    setPlaying(true);
    next();
  };

  const entrant = step ? entrants.get(step.participantId) : undefined;
  const club = step?.clubId ? clubs.get(step.clubId) : undefined;

  return (
    <div
      ref={root}
      role="dialog"
      aria-modal="true"
      aria-label="Modo apresentação do sorteio"
      className="fixed inset-0 z-50 flex flex-col overflow-hidden bg-[radial-gradient(ellipse_at_top,var(--color-charcoal-700),var(--color-charcoal-950)_70%)] text-ivory"
    >
      {music ? <audio ref={audio} src={music} loop /> : null}
      <div aria-hidden="true" className="pointer-events-none absolute inset-0">
        {Array.from({ length: 18 }, (_, i) => (
          <span
            key={i}
            className="animate-sparkle absolute size-1.5 rounded-full bg-gold-300"
            style={{
              left: `${(i * 53) % 100}%`,
              top: `${(i * 37) % 100}%`,
              animationDelay: `${(i % 6) * 0.35}s`,
            }}
          />
        ))}
      </div>

      <header className="relative flex items-center justify-between gap-4 px-6 py-4">
        <div className="flex items-center gap-3">
          <Emblem title="" form="mark" className="h-10" />
          <div className="leading-tight">
            <p className="font-display text-sm font-bold uppercase tracking-[0.25em] text-gold-300">
              Sorteio oficial
            </p>
            <p className="text-xs text-charcoal-300">
              {data.season} · {data.edition} · {data.draw.divisionName}
            </p>
          </div>
        </div>
        {data.draw.isTest ? (
          <span className="rounded-full border border-warning px-3 py-1 text-xs font-semibold uppercase tracking-wider text-warning">
            Modo teste — não oficial
          </span>
        ) : null}
        <Button variant="ghost" aria-label="Fechar apresentação" onClick={onClose}>
          <X aria-hidden="true" className="size-5" />
        </Button>
      </header>

      {/* Everything fits the screen (no vertical scroll on a projector or laptop): content shrinks on short screens. */}
      <main className="relative grid min-h-0 flex-1 gap-6 overflow-y-auto px-6 pb-4 lg:grid-cols-[1fr_auto] lg:overflow-hidden">
        <section
          className="draw-fit flex min-h-0 flex-col items-center justify-center text-center"
          aria-live="polite"
        >
          {index < 0 ? (
            <div className="animate-reveal flex flex-col items-center gap-6">
              <Emblem className="h-52 drop-shadow-[0_0_40px_rgba(201,164,92,0.35)]" />
              <div>
                <p className="text-sm uppercase tracking-[0.4em] text-gold-500">{data.gameVersion}</p>
                <h1 className="mt-2 font-display text-4xl font-bold tracking-tight sm:text-5xl">
                  {data.season}
                </h1>
                <p className="mt-2 text-lg text-charcoal-300">
                  {data.edition} · {data.draw.divisionName} · {data.entrants.length} participantes
                </p>
                <p className="mt-4 break-all font-mono text-xs text-charcoal-400">
                  Compromisso: {data.draw.commitment.slice(0, 32)}…
                </p>
              </div>
              <Pot balls={total} shaking={false} />
              <label className="flex cursor-pointer items-center gap-2 text-xs text-charcoal-300">
                <Music aria-hidden="true" className="size-4 text-gold-400" />
                Trilha sonora (opcional): escolher um arquivo de áudio deste computador
                <input
                  type="file"
                  accept="audio/*"
                  className="sr-only"
                  onChange={(e) => {
                    const file = e.target.files?.[0];
                    if (file) setMusic(URL.createObjectURL(file));
                  }}
                />
              </label>
              {music ? <p className="text-xs text-success">Trilha carregada. Toca ao iniciar.</p> : null}
            </div>
          ) : finished ? (
            <div className="animate-reveal flex w-full flex-col items-center gap-4">
              <Emblem className="h-32" />
              <h2 className="font-display text-4xl font-bold">Composição final</h2>
              <p className="text-charcoal-300">
                Sorteio concluído. A animação não muda o resultado calculado.
              </p>
              {onConfirm && data.draw.status === 'Committed' && !data.draw.isTest ? (
                <Button
                  className="animate-glow mt-2 px-6 py-3 text-base"
                  onClick={onConfirm}
                  disabled={confirming}
                >
                  <Lock aria-hidden="true" className="size-5" /> Confirmar sorteio oficial (revela a semente)
                </Button>
              ) : null}
              {onConfirm && data.draw.isTest && data.draw.status === 'Committed' ? (
                <Button variant="outline" className="mt-2" onClick={onConfirm} disabled={confirming}>
                  Encerrar teste
                </Button>
              ) : null}
            </div>
          ) : step && entrant ? (
            <div className="flex flex-col items-center gap-6">
              <p className="text-sm uppercase tracking-[0.35em] text-gold-500">
                {step.kind === 'group' ? 'Sorteio de grupos' : 'Sorteio de clubes'} · {step.order}/{total}
              </p>
              <Pot balls={ballsLeft} shaking={phase === 'shaking'} />
              {phase === 'reveal' ? (
                <div key={step.order} className="animate-ball-out flex flex-col items-center gap-4">
                  <div className="animate-glow flex items-center gap-4 rounded-full border-4 border-gold-500 bg-[radial-gradient(circle_at_30%_30%,var(--color-charcoal-600),var(--color-charcoal-950))] p-4">
                    <Avatar
                      name={entrant.name}
                      src={publicDataUrl(entrant.photoPath)}
                      className="size-28 text-3xl"
                    />
                    {step.kind === 'club' && club ? (
                      <ClubCrest
                        name={club.name}
                        shortName={club.shortName}
                        primaryColor={club.primaryColor}
                        secondaryColor={club.secondaryColor}
                        src={publicDataUrl(club.crestPath)}
                        className="size-28"
                      />
                    ) : null}
                  </div>
                  <div className="animate-reveal">
                    <h2 className="font-display text-5xl font-bold tracking-tight" data-testid="reveal-name">
                      {entrant.name}
                    </h2>
                    <p className="mt-1 text-charcoal-300">{entrant.platform}</p>
                    {step.kind === 'group' ? (
                      <p className="mt-4 font-display text-3xl font-semibold text-gold-300">
                        Grupo {step.group}
                      </p>
                    ) : club ? (
                      <p className="mt-4 font-display text-3xl font-semibold text-gold-300">
                        {club.name} <span className="text-xl">{formatStars(club.starsTenths)}★</span>
                      </p>
                    ) : null}
                  </div>
                </div>
              ) : (
                <p className="font-display text-2xl text-charcoal-300">Sorteando…</p>
              )}
            </div>
          ) : null}
        </section>

        <aside
          className={cn(
            'draw-fit grid min-h-0 content-center gap-3 lg:max-h-full lg:w-[24rem] lg:overflow-y-auto',
            data.groups.length > 4 ? 'lg:w-[46rem] lg:grid-cols-2' : '',
          )}
          aria-label="Composição"
        >
          {data.groups.map((group) => (
            <div key={group.name} className="rounded-lg border border-charcoal-700 bg-charcoal-900/80 p-3">
              <p className="font-display font-semibold text-gold-300">
                Grupo {group.name}{' '}
                <span className="text-xs text-charcoal-400">· {group.platforms.join(' + ')}</span>
              </p>
              <ul className="mt-2 space-y-1.5 text-sm">
                {group.participantIds.map((id, i) => {
                  const visible =
                    finished || revealed.some((s) => s.kind === 'group' && s.participantId === id);
                  const clubRevealed =
                    finished || revealed.some((s) => s.kind === 'club' && s.participantId === id);
                  const person = entrants.get(id);
                  const c = clubRevealed ? clubs.get(clubOf.get(id) ?? '') : undefined;
                  return (
                    <li
                      key={id}
                      className={cn('flex items-center gap-2', visible ? 'text-ivory' : 'text-charcoal-600')}
                    >
                      {visible && person ? (
                        <Avatar
                          name={person.name}
                          src={publicDataUrl(person.photoPath)}
                          className="size-7 text-[0.6rem]"
                        />
                      ) : (
                        <span className="size-7 rounded-full border border-dashed border-charcoal-600" />
                      )}
                      <span className="flex-1 truncate">{visible ? person?.name : `Posição ${i + 1}`}</span>
                      {c ? (
                        <ClubCrest
                          name={c.name}
                          shortName={c.shortName}
                          primaryColor={c.primaryColor}
                          secondaryColor={c.secondaryColor}
                          src={publicDataUrl(c.crestPath)}
                          className="size-7"
                        />
                      ) : null}
                    </li>
                  );
                })}
              </ul>
            </div>
          ))}
          {data.groups.length === 0 ? (
            <div className="rounded-lg border border-charcoal-700 bg-charcoal-900/80 p-3 text-sm">
              <p className="font-display font-semibold text-gold-300">Clubes</p>
              <ul className="mt-2 space-y-1.5">
                {revealed
                  .filter((s) => s.kind === 'club')
                  .map((s) => {
                    const person = entrants.get(s.participantId);
                    const c = s.clubId ? clubs.get(s.clubId) : undefined;
                    return (
                      <li key={s.participantId} className="flex items-center gap-2">
                        <Avatar
                          name={person?.name ?? '?'}
                          src={publicDataUrl(person?.photoPath)}
                          className="size-7 text-[0.6rem]"
                        />
                        <span className="flex-1 truncate">{person?.name}</span>
                        {c ? <span className="truncate text-xs text-charcoal-300">{c.name}</span> : null}
                      </li>
                    );
                  })}
              </ul>
            </div>
          ) : null}
        </aside>
      </main>

      <footer className="relative flex flex-wrap items-center justify-center gap-2 border-t border-charcoal-700 bg-charcoal-950/80 px-6 py-3">
        <Button variant="ghost" onClick={previous} aria-label="Voltar" disabled={index < 0}>
          <ChevronLeft aria-hidden="true" className="size-5" />
        </Button>
        {index < 0 ? (
          <Button onClick={start}>
            <Play aria-hidden="true" className="size-4" /> Iniciar
          </Button>
        ) : (
          <Button variant="outline" onClick={() => setPlaying((p) => !p)} disabled={finished}>
            {playing ? (
              <Pause aria-hidden="true" className="size-4" />
            ) : (
              <Play aria-hidden="true" className="size-4" />
            )}
            {playing ? 'Pausar' : 'Continuar'}
          </Button>
        )}
        <Button onClick={next} disabled={finished || phase === 'shaking'} aria-label="Revelar próximo">
          Revelar <ChevronRight aria-hidden="true" className="size-5" />
        </Button>
        <Button
          variant="ghost"
          onClick={() => goTo(total, false)}
          disabled={finished}
          aria-label="Pular para o fim"
        >
          <SkipForward aria-hidden="true" className="size-5" />
        </Button>
        <Button
          variant="ghost"
          onClick={() => setSound((s) => !s)}
          aria-label={sound ? 'Desligar efeitos' : 'Ligar efeitos'}
        >
          {sound ? (
            <Volume2 aria-hidden="true" className="size-5" />
          ) : (
            <VolumeX aria-hidden="true" className="size-5" />
          )}
        </Button>
        {music ? (
          <Button
            variant="ghost"
            aria-label="Tocar ou pausar trilha"
            onClick={() => (audio.current?.paused ? void audio.current.play() : audio.current?.pause())}
          >
            <Music aria-hidden="true" className="size-5" />
          </Button>
        ) : null}
        <Button
          variant="ghost"
          onClick={() => void root.current?.requestFullscreen?.()}
          aria-label="Tela cheia"
        >
          <Maximize aria-hidden="true" className="size-5" />
        </Button>
        <span className="ml-2 text-xs text-charcoal-400">
          {Math.max(0, Math.min(revealedCount, total))}/{total} revelados
        </span>
      </footer>
    </div>
  );
}

/** Glass pot with one ball per pending item; shakes before each reveal. */
function Pot({ balls, shaking }: { balls: number; shaking: boolean }) {
  const shown = Math.min(Math.max(balls, 0), 32);
  return (
    <div className={cn('relative h-40 w-48', shaking ? 'animate-pot-wobble' : '')} aria-hidden="true">
      <svg viewBox="0 0 192 160" className="absolute inset-0 size-full">
        <defs>
          <linearGradient id="pot-glass" x1="0" x2="1">
            <stop offset="0" stopColor="rgba(230,207,154,0.10)" />
            <stop offset="0.5" stopColor="rgba(230,207,154,0.25)" />
            <stop offset="1" stopColor="rgba(230,207,154,0.08)" />
          </linearGradient>
        </defs>
        <path
          d="M30 28 Q96 10 162 28 L150 132 Q96 156 42 132 Z"
          fill="url(#pot-glass)"
          stroke="var(--color-gold-500)"
          strokeWidth="3"
        />
        <ellipse cx="96" cy="28" rx="66" ry="10" fill="none" stroke="var(--color-gold-300)" strokeWidth="2" />
      </svg>
      {Array.from({ length: shown }, (_, i) => {
        const row = Math.floor(i / 6);
        const col = i % 6;
        return (
          <span
            key={i}
            className={cn(
              'absolute size-6 rounded-full border border-gold-300 bg-[radial-gradient(circle_at_30%_30%,#fff,var(--color-gold-300)_45%,var(--color-gold-600))] shadow',
              shaking ? 'animate-shake' : '',
            )}
            style={{
              left: `${42 + col * 18 + (row % 2) * 9}px`,
              bottom: `${22 + row * 18}px`,
              animationDelay: `${(i % 5) * 0.06}s`,
            }}
          />
        );
      })}
    </div>
  );
}
