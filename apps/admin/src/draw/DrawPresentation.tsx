import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  ChevronLeft,
  ChevronRight,
  Lock,
  Maximize,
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

/**
 * Champions-style presentation (PRD §7, D6). The result was computed when the draw was prepared:
 * this screen ONLY reveals it, step by step. Pausing, going back or skipping never changes anything.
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
  const [playing, setPlaying] = useState(false);
  const [sound, setSound] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  const audio = useRef<AudioContext | null>(null);
  const total = data.steps.length;
  const finished = index >= total;

  const entrants = useMemo(() => new Map(data.entrants.map((e) => [e.id, e])), [data.entrants]);
  const clubs = useMemo(() => new Map(data.clubs.map((c) => [c.id, c])), [data.clubs]);
  const step = index >= 0 && index < total ? data.steps[index] : undefined;
  const revealed = data.steps.slice(0, Math.max(0, Math.min(index + 1, total)));

  const chime = useCallback(() => {
    if (!sound) return;
    audio.current ??= new AudioContext();
    const ctx = audio.current;
    [523.25, 783.99].forEach((frequency, i) => {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      osc.frequency.value = frequency;
      gain.gain.setValueAtTime(0.0001, ctx.currentTime + i * 0.12);
      gain.gain.exponentialRampToValueAtTime(0.15, ctx.currentTime + i * 0.12 + 0.02);
      gain.gain.exponentialRampToValueAtTime(0.0001, ctx.currentTime + i * 0.12 + 0.6);
      osc.connect(gain).connect(ctx.destination);
      osc.start(ctx.currentTime + i * 0.12);
      osc.stop(ctx.currentTime + i * 0.12 + 0.7);
    });
  }, [sound]);

  const next = useCallback(() => {
    setIndex((i) => {
      const n = Math.min(i + 1, total);
      if (n < total) chime();
      return n;
    });
  }, [chime, total]);
  const previous = () => setIndex((i) => Math.max(i - 1, -1));

  useEffect(() => {
    if (!playing || finished) return;
    const timer = setTimeout(next, index < 0 ? 1500 : 3200);
    return () => clearTimeout(timer);
  }, [playing, finished, index, next]);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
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
  }, [next, onClose]);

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
      {/* Sparkles in the background */}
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

      <main className="relative grid flex-1 gap-6 overflow-y-auto px-6 pb-4 lg:grid-cols-[1fr_24rem]">
        <section className="flex flex-col items-center justify-center text-center" aria-live="polite">
          {index < 0 ? (
            <div className="animate-reveal flex flex-col items-center gap-6">
              <Emblem className="h-56 drop-shadow-[0_0_40px_rgba(201,164,92,0.35)]" />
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
            </div>
          ) : finished ? (
            <div className="animate-reveal flex w-full flex-col items-center gap-4">
              <h2 className="font-display text-4xl font-bold">Composição final</h2>
              <p className="text-charcoal-300">
                Sorteio concluído. Nada do que foi exibido muda o resultado calculado.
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
            <div key={step.order} className="flex flex-col items-center gap-6">
              <div className="animate-orb-in animate-glow flex size-56 items-center justify-center rounded-full border-4 border-gold-500 bg-[radial-gradient(circle_at_30%_30%,var(--color-charcoal-600),var(--color-charcoal-950))]">
                {step.kind === 'club' && club ? (
                  <ClubCrest
                    name={club.name}
                    shortName={club.shortName}
                    primaryColor={club.primaryColor}
                    secondaryColor={club.secondaryColor}
                    src={publicDataUrl(club.crestPath)}
                    className="size-32"
                  />
                ) : (
                  <Avatar
                    name={entrant.name}
                    src={publicDataUrl(entrant.photoPath)}
                    className="size-36 text-4xl"
                  />
                )}
              </div>
              <div className="animate-reveal">
                <p className="text-sm uppercase tracking-[0.35em] text-gold-500">
                  {step.kind === 'group'
                    ? `Sorteio de grupos · ${step.order}/${total}`
                    : `Sorteio de clubes · ${step.order}/${total}`}
                </p>
                <h2 className="mt-2 font-display text-5xl font-bold tracking-tight" data-testid="reveal-name">
                  {entrant.name}
                </h2>
                <p className="mt-1 text-charcoal-300">{entrant.platform}</p>
                {step.kind === 'group' ? (
                  <p className="mt-4 font-display text-3xl font-semibold text-gold-300">Grupo {step.group}</p>
                ) : club ? (
                  <p className="mt-4 font-display text-3xl font-semibold text-gold-300">
                    {club.name} <span className="text-xl">{formatStars(club.starsTenths)}★</span>
                  </p>
                ) : null}
              </div>
            </div>
          ) : null}
        </section>

        <aside className="flex flex-col gap-3" aria-label="Composição">
          {data.groups.map((group) => {
            const shown = revealed
              .filter((s) => s.kind === 'group' && s.group === group.name)
              .map((s) => s.participantId);
            return (
              <div key={group.name} className="rounded-lg border border-charcoal-700 bg-charcoal-900/80 p-3">
                <p className="font-display font-semibold text-gold-300">
                  Grupo {group.name}{' '}
                  <span className="text-xs text-charcoal-400">· {group.platforms.join(' + ')}</span>
                </p>
                <ul className="mt-2 space-y-1 text-sm">
                  {group.participantIds.map((id, i) => {
                    const visible = finished || shown.includes(id);
                    const assigned = revealed.find((s) => s.kind === 'club' && s.participantId === id);
                    const c = assigned?.clubId ? clubs.get(assigned.clubId) : undefined;
                    return (
                      <li
                        key={id}
                        className={cn(
                          'flex justify-between gap-2',
                          visible ? 'text-ivory' : 'text-charcoal-600',
                        )}
                      >
                        <span>{visible ? entrants.get(id)?.name : `Pote ${i + 1}`}</span>
                        {visible && c ? (
                          <span className="truncate text-xs text-charcoal-300">{c.name}</span>
                        ) : null}
                      </li>
                    );
                  })}
                </ul>
              </div>
            );
          })}
          {data.groups.length === 0 ? (
            <div className="rounded-lg border border-charcoal-700 bg-charcoal-900/80 p-3 text-sm">
              <p className="font-display font-semibold text-gold-300">Clubes</p>
              <ul className="mt-2 space-y-1">
                {revealed
                  .filter((s) => s.kind === 'club')
                  .map((s) => (
                    <li key={s.participantId} className="flex justify-between gap-2">
                      <span>{entrants.get(s.participantId)?.name}</span>
                      <span className="text-xs text-charcoal-300">
                        {s.clubId ? clubs.get(s.clubId)?.name : ''}
                      </span>
                    </li>
                  ))}
              </ul>
            </div>
          ) : null}
        </aside>
      </main>

      <footer className="relative flex flex-wrap items-center justify-center gap-2 border-t border-charcoal-700 bg-charcoal-950/80 px-6 py-3">
        <Button variant="ghost" onClick={previous} aria-label="Voltar" disabled={index < 0}>
          <ChevronLeft aria-hidden="true" className="size-5" />
        </Button>
        <Button variant="outline" onClick={() => setPlaying((p) => !p)} disabled={finished}>
          {playing ? (
            <Pause aria-hidden="true" className="size-4" />
          ) : (
            <Play aria-hidden="true" className="size-4" />
          )}
          {playing ? 'Pausar' : index < 0 ? 'Iniciar' : 'Continuar'}
        </Button>
        <Button onClick={next} disabled={finished} aria-label="Avançar">
          Revelar <ChevronRight aria-hidden="true" className="size-5" />
        </Button>
        <Button
          variant="ghost"
          onClick={() => setIndex(total)}
          disabled={finished}
          aria-label="Pular para o fim"
        >
          <SkipForward aria-hidden="true" className="size-5" />
        </Button>
        <Button
          variant="ghost"
          onClick={() => setSound((s) => !s)}
          aria-label={sound ? 'Desligar som' : 'Ligar som'}
        >
          {sound ? (
            <Volume2 aria-hidden="true" className="size-5" />
          ) : (
            <VolumeX aria-hidden="true" className="size-5" />
          )}
        </Button>
        <Button
          variant="ghost"
          onClick={() => void root.current?.requestFullscreen?.()}
          aria-label="Tela cheia"
        >
          <Maximize aria-hidden="true" className="size-5" />
        </Button>
        <span className="ml-2 text-xs text-charcoal-400">
          {Math.max(0, Math.min(index + 1, total))}/{total} revelados
        </span>
      </footer>
    </div>
  );
}
