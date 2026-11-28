import { useEffect, useMemo, useRef, useState, type PointerEvent } from 'react';
import { useMutation } from '@tanstack/react-query';
import { ScanText, Trash2 } from 'lucide-react';
import { Badge, Button, Card, EmptyState, Field, PageHeader, TextInput } from '@griffy/ui';
import { ErrorMessage } from '../components';
import type { AdminPage } from '../navigation';
import type { ScoreCandidate } from '../ocr/parse-score';
import { readScore, type CropRect } from '../ocr/score-reader';

export function CalendarPage({ page }: { page: AdminPage }) {
  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <div className="grid gap-6 xl:grid-cols-[1fr_28rem]">
        <EmptyState
          icon={page.icon}
          title={page.emptyTitle}
          description="Partidas e rodadas chegam no PROMPT 05. O leitor de placar ao lado já pode ser testado."
        />
        <ScoreReader />
      </div>
    </>
  );
}

/**
 * Score reader (beta): reads the result from a photo of the end-of-match screen with local OCR (nothing is uploaded).
 * It only suggests; the organizer confirms. In PROMPT 05 it becomes part of the result form of each match.
 */
export function ScoreReader() {
  const [file, setFile] = useState<File | null>(null);
  const [natural, setNatural] = useState<{ width: number; height: number } | null>(null);
  const [crop, setCrop] = useState<CropRect | null>(null);
  const [drag, setDrag] = useState<{ x: number; y: number } | null>(null);
  const [home, setHome] = useState('');
  const [away, setAway] = useState('');
  const image = useRef<HTMLImageElement>(null);

  const preview = useMemo(() => (file ? URL.createObjectURL(file) : null), [file]);
  useEffect(
    () => () => {
      if (preview) URL.revokeObjectURL(preview);
    },
    [preview],
  );

  const read = useMutation({
    mutationFn: () => readScore(file as File, crop ?? undefined),
    onSuccess: ({ candidates }) => {
      const best = candidates[0];
      if (best) {
        setHome(String(best.home));
        setAway(String(best.away));
      }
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
    <Card className="flex h-fit flex-col gap-4">
      <div className="flex items-center justify-between gap-2">
        <h2 className="font-display text-lg font-semibold">Leitor de placar por foto</h2>
        <Badge>beta</Badge>
      </div>
      <p className="text-sm text-charcoal-300">
        Envie a foto da tela de fim de jogo. A leitura acontece neste navegador (nada é enviado). Arraste
        sobre a imagem para marcar só a área do placar e melhorar a leitura. O resultado é uma sugestão:
        confira antes de usar.
      </p>
      <Field label="Foto do placar (PNG, JPEG ou WebP)" htmlFor="ocr-file">
        <input
          id="ocr-file"
          type="file"
          accept="image/png,image/jpeg,image/webp"
          className="text-sm text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-700 file:px-3 file:py-1.5 file:text-ivory"
          onChange={(e) => {
            setFile(e.target.files?.[0] ?? null);
            setCrop(null);
            read.reset();
            setHome('');
            setAway('');
          }}
        />
      </Field>

      {preview ? (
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
            alt="Foto enviada do placar"
            className="block w-full"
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
      ) : null}

      <div className="flex flex-wrap gap-2">
        <Button onClick={() => read.mutate()} disabled={!file || read.isPending}>
          <ScanText aria-hidden="true" className="size-4" />{' '}
          {read.isPending ? 'Lendo… (a 1ª vez demora mais)' : 'Ler placar'}
        </Button>
        {crop ? (
          <Button variant="ghost" onClick={() => setCrop(null)}>
            <Trash2 aria-hidden="true" className="size-4" /> Limpar área
          </Button>
        ) : null}
      </div>
      <ErrorMessage error={read.error} />

      {read.isSuccess ? (
        <div className="flex flex-col gap-3 rounded-lg bg-charcoal-900 p-3">
          {read.data.candidates.length === 0 ? (
            <p className="text-sm text-warning">
              Não identificamos um placar. Marque só a área do placar na imagem e tente de novo, ou digite
              manualmente.
            </p>
          ) : (
            <div className="flex flex-wrap gap-2" aria-label="Sugestões de placar">
              {read.data.candidates.map((c: ScoreCandidate) => (
                <Button
                  key={`${c.home}-${c.away}`}
                  variant="outline"
                  className="px-3 py-1"
                  onClick={() => {
                    setHome(String(c.home));
                    setAway(String(c.away));
                  }}
                >
                  {c.home} × {c.away} <span className="text-xs text-charcoal-400">({c.confidence}%)</span>
                </Button>
              ))}
            </div>
          )}
          <div className="grid grid-cols-2 gap-3">
            <Field label="Mandante (esquerda)" htmlFor="ocr-home">
              <TextInput
                id="ocr-home"
                inputMode="numeric"
                value={home}
                onChange={(e) => setHome(e.target.value)}
              />
            </Field>
            <Field label="Visitante (direita)" htmlFor="ocr-away">
              <TextInput
                id="ocr-away"
                inputMode="numeric"
                value={away}
                onChange={(e) => setAway(e.target.value)}
              />
            </Field>
          </div>
          <p className="text-xs text-charcoal-400">
            Confira com a imagem. No PROMPT 05 este placar confirmado vira o lançamento de resultado da
            partida.
          </p>
        </div>
      ) : null}
    </Card>
  );
}
