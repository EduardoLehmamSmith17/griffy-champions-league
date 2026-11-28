import { useEffect, useMemo, useRef, useState, type PointerEvent } from 'react';
import { useMutation } from '@tanstack/react-query';
import { ScanText, Trash2 } from 'lucide-react';
import { Badge, Button } from '@griffy/ui';
import { ErrorMessage } from '../components';
import type { ScoreCandidate } from './parse-score';
import { readScore, type CropRect } from './score-reader';

/**
 * Score reader (beta) for a photo already chosen in the result form. Reads the score with local OCR (nothing is
 * uploaded by the reading itself), lets the organizer mark only the scoreboard area and suggests candidates.
 * It only suggests: the organizer confirms the score in the form.
 */
export function ScoreReader({
  file,
  onScore,
}: {
  file: File;
  onScore: (home: number, away: number) => void;
}) {
  const [natural, setNatural] = useState<{ width: number; height: number } | null>(null);
  const [crop, setCrop] = useState<CropRect | null>(null);
  const [drag, setDrag] = useState<{ x: number; y: number } | null>(null);
  const image = useRef<HTMLImageElement>(null);

  const preview = useMemo(() => URL.createObjectURL(file), [file]);
  useEffect(() => () => URL.revokeObjectURL(preview), [preview]);

  const read = useMutation({
    mutationFn: () => readScore(file, crop ?? undefined),
    onSuccess: ({ candidates }) => {
      const best = candidates[0];
      if (best) onScore(best.home, best.away);
    },
  });

  /** Pointer position in natural image pixels. */
  const point = (event: PointerEvent<HTMLDivElement>) => {
    const img = image.current;
    if (!img) return { x: 0, y: 0 };
    const rect = img.getBoundingClientRect();
    const sx = img.naturalWidth / rect.width;
    const sy = img.naturalHeight / rect.height;
    return {
      x: Math.max(0, Math.min(img.naturalWidth, (event.clientX - rect.left) * sx)),
      y: Math.max(0, Math.min(img.naturalHeight, (event.clientY - rect.top) * sy)),
    };
  };

  const overlay =
    crop && natural
      ? {
          left: `${(crop.x / natural.width) * 100}%`,
          top: `${(crop.y / natural.height) * 100}%`,
          width: `${(crop.width / natural.width) * 100}%`,
          height: `${(crop.height / natural.height) * 100}%`,
        }
      : null;

  return (
    <div className="flex flex-col gap-3 rounded-lg bg-charcoal-900 p-3">
      <div
        className="relative cursor-crosshair touch-none select-none overflow-hidden rounded-lg border border-charcoal-700"
        onPointerDown={(e) => {
          e.currentTarget.setPointerCapture(e.pointerId);
          setDrag(point(e));
          setCrop(null);
        }}
        onPointerMove={(e) => {
          if (!drag) return;
          const p = point(e);
          setCrop({
            x: Math.min(drag.x, p.x),
            y: Math.min(drag.y, p.y),
            width: Math.abs(p.x - drag.x),
            height: Math.abs(p.y - drag.y),
          });
        }}
        onPointerUp={() => {
          setDrag(null);
          setCrop((c) => (c && c.width > 8 && c.height > 8 ? c : null));
        }}
      >
        <img
          ref={image}
          src={preview}
          alt="Foto do placar"
          className="block max-h-72 w-full object-contain"
          draggable={false}
          onLoad={(e) =>
            setNatural({ width: e.currentTarget.naturalWidth, height: e.currentTarget.naturalHeight })
          }
        />
        {overlay ? (
          <div
            className="pointer-events-none absolute border-2 border-gold-400 bg-gold-400/10"
            style={overlay}
          />
        ) : null}
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <Button variant="outline" onClick={() => read.mutate()} disabled={read.isPending}>
          <ScanText aria-hidden="true" className="size-4" />{' '}
          {read.isPending ? 'Lendo… (a 1ª vez demora mais)' : 'Ler placar da foto'}
        </Button>
        {crop ? (
          <Button variant="ghost" onClick={() => setCrop(null)}>
            <Trash2 aria-hidden="true" className="size-4" /> Limpar área
          </Button>
        ) : null}
        <Badge>beta</Badge>
      </div>
      <p className="text-xs text-charcoal-400">
        Arraste sobre a imagem para marcar só o placar. A leitura é uma sugestão: confira antes de salvar.
      </p>
      <ErrorMessage error={read.error} />
      {read.isSuccess ? (
        read.data.candidates.length === 0 ? (
          <p className="text-sm text-warning">
            Não identificamos um placar. Marque só a área do placar e tente de novo, ou digite manualmente.
          </p>
        ) : (
          <div className="flex flex-wrap gap-2" aria-label="Sugestões de placar">
            {read.data.candidates.map((c: ScoreCandidate) => (
              <Button
                key={`${c.home}-${c.away}`}
                variant="ghost"
                className="px-3 py-1"
                onClick={() => onScore(c.home, c.away)}
              >
                {c.home} × {c.away} <span className="text-xs text-charcoal-400">({c.confidence}%)</span>
              </Button>
            ))}
          </div>
        )
      ) : null}
    </div>
  );
}
