import { useMemo, useState } from 'react';
import { CircleCheck, CircleX, ShieldCheck } from 'lucide-react';
import {
  CLUB_DRAW_ALGORITHM,
  clubDrawInputsSchema,
  DISTRIBUTION_ALGORITHM,
  distributionInputsSchema,
  drawInputsSchema,
  drawStatusLabels,
  inputNames,
  verifyDraw,
  type DrawVerification,
  type PublicDraw,
} from '@griffy/contracts';
import { Badge, Button, Card, EmptyState, PageHeader } from '@griffy/ui';
import { useTransparency } from './data';
import type { PublicPage } from './navigation';
import { CorrectionsHistory } from './results-page';

const dateFormatter = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Sao_Paulo',
});

export function TransparencyPage({ page }: { page: PublicPage }) {
  const transparency = useTransparency();

  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      <Card className="mb-6 text-sm text-charcoal-300">
        <h2 className="mb-2 font-display text-lg font-semibold text-ivory">
          Como garantimos que o sorteio é limpo
        </h2>
        <ol className="list-decimal space-y-1 pl-5">
          <li>
            Antes do sorteio publicamos as <strong>entradas</strong> (jogadores, potes, restrições e clubes) e
            o <strong>compromisso</strong>: o hash SHA-256 de uma semente secreta.
          </li>
          <li>
            O resultado é calculado pela semente com um algoritmo público. A animação só revela o que já foi
            calculado.
          </li>
          <li>
            Depois do sorteio revelamos a semente. Qualquer pessoa confere aqui, no próprio navegador, que ela
            bate com o compromisso e que reproduz exatamente o mesmo resultado.
          </li>
        </ol>
      </Card>
      {transparency.isPending ? (
        <p role="status" className="text-sm text-charcoal-300">
          Carregando sorteios…
        </p>
      ) : !transparency.data || transparency.data.draws.length === 0 ? (
        <EmptyState
          icon={page.icon}
          title={page.emptyTitle}
          description="Os sorteios oficiais aparecem aqui desde o compromisso."
        />
      ) : (
        <div className="flex flex-col gap-4">
          {transparency.data.draws.map((draw) => (
            <DrawCard key={draw.id} draw={draw} />
          ))}
        </div>
      )}
      <div className="mt-6">
        <CorrectionsHistory />
      </div>
    </>
  );
}

function DrawCard({ draw }: { draw: PublicDraw }) {
  const [verification, setVerification] = useState<DrawVerification | null>(null);
  const [checking, setChecking] = useState(false);
  const isDistribution = draw.algorithm === DISTRIBUTION_ALGORITHM;
  const inputs = useMemo(
    () => drawInputsSchema.safeParse(JSON.parse(draw.inputsCanonical)),
    [draw.inputsCanonical],
  );
  const distribution = useMemo(
    () => distributionInputsSchema.safeParse(JSON.parse(draw.inputsCanonical)),
    [draw.inputsCanonical],
  );
  const clubDraw = useMemo(
    () =>
      draw.algorithm === CLUB_DRAW_ALGORITHM
        ? clubDrawInputsSchema.safeParse(JSON.parse(draw.inputsCanonical))
        : null,
    [draw.algorithm, draw.inputsCanonical],
  );
  const names = useMemo(() => inputNames(draw.inputsCanonical), [draw.inputsCanonical]);

  async function verify() {
    if (!draw.seed || !draw.result) return;
    setChecking(true);
    try {
      setVerification(await verifyDraw({ ...draw, seed: draw.seed, result: draw.result }));
    } finally {
      setChecking(false);
    }
  }

  return (
    <Card className="flex flex-col gap-4" data-testid="draw-card">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="font-display text-lg font-semibold">
            {draw.season} · {draw.division}
          </h2>
          <p className="text-xs text-charcoal-400">
            Compromisso publicado em {dateFormatter.format(new Date(draw.createdAt))} · algoritmo{' '}
            {draw.algorithm}
          </p>
        </div>
        <Badge>{drawStatusLabels[draw.status]}</Badge>
      </div>

      <details className="rounded-lg bg-charcoal-900 p-3 text-sm">
        <summary className="cursor-pointer font-medium">Dados técnicos da verificação</summary>
        <p className="mt-2 text-xs text-charcoal-400">
          Códigos matemáticos (hashes) que provam o sorteio. Não identificam ninguém; servem para qualquer
          pessoa conferir.
        </p>
        <dl className="mt-2 grid gap-2 text-xs">
          <Hash label="Compromisso (SHA-256 da semente)" value={draw.commitment} />
          <Hash label="Hash das entradas" value={draw.inputsHash} />
          {draw.seed ? <Hash label="Semente revelada" value={draw.seed} testId="draw-seed" /> : null}
        </dl>
      </details>

      {inputs.success ? (
        <details className="rounded-lg bg-charcoal-900 p-3 text-sm">
          <summary className="cursor-pointer font-medium">Entradas publicadas antes do sorteio</summary>
          <div className="mt-3 grid gap-3 md:grid-cols-2">
            {inputs.data.pools.map((pool) => (
              <div key={pool.platforms.join('+')}>
                <p className="text-xs uppercase tracking-wider text-charcoal-400">
                  Pote {pool.platforms.join(' + ')}{' '}
                  {pool.groupSizes.length > 0 ? `· grupos de ${pool.groupSizes.join('/')}` : ''}
                </p>
                <p className="mt-1 text-charcoal-300">{pool.entrants.map((e) => e.name).join(', ')}</p>
              </div>
            ))}
            {inputs.data.clubs ? (
              <div className="md:col-span-2">
                <p className="text-xs uppercase tracking-wider text-charcoal-400">Clubes elegíveis</p>
                <p className="mt-1 text-charcoal-300">
                  Garantidos: {inputs.data.clubs.guaranteed.map((c) => c.name).join(', ') || '—'}
                </p>
                {inputs.data.clubs.cutoffSlots > 0 ? (
                  <p className="mt-1 text-charcoal-300">
                    Faixa de corte ({inputs.data.clubs.cutoffSlots} sorteados entre):{' '}
                    {inputs.data.clubs.cutoffBand.map((c) => c.name).join(', ')}
                  </p>
                ) : null}
              </div>
            ) : null}
          </div>
        </details>
      ) : null}

      {isDistribution && distribution.success ? (
        <details className="rounded-lg bg-charcoal-900 p-3 text-sm">
          <summary className="cursor-pointer font-medium">Entradas publicadas antes da distribuição</summary>
          <p className="mt-2 text-xs text-charcoal-400">
            {distribution.data.mode === 'zigzag'
              ? 'Zigue-zague pela ordem publicada (1º → primeira chave, 2º → segunda… e volta).'
              : 'Sorteio: cada lista é embaralhada e distribuída em rodízio entre as chaves.'}{' '}
            Chaves: {distribution.data.targets.map((t) => t.name).join(', ')}.
          </p>
          <div className="mt-3 grid gap-3 md:grid-cols-2">
            {distribution.data.buckets.map((bucket) => (
              <div key={bucket.platforms.join('+')}>
                <p className="text-xs uppercase tracking-wider text-charcoal-400">
                  {bucket.platforms.join(' + ')}
                </p>
                <p className="mt-1 text-charcoal-300">{bucket.entrants.map((e) => e.name).join(', ')}</p>
              </div>
            ))}
          </div>
        </details>
      ) : null}

      {clubDraw?.success ? (
        <details className="rounded-lg bg-charcoal-900 p-3 text-sm">
          <summary className="cursor-pointer font-medium">
            Entradas publicadas antes do sorteio de clubes
          </summary>
          <p className="mt-2 text-xs text-charcoal-400">
            Finalistas com clube repetido recebem um clube novo de mesmas estrelas, sorteado entre os livres.
          </p>
          <div className="mt-3 grid gap-3 md:grid-cols-2">
            {clubDraw.data.bands.map((band) => (
              <div key={band.starsTenths}>
                <p className="text-xs uppercase tracking-wider text-charcoal-400">
                  {(band.starsTenths / 10).toLocaleString('pt-BR')} estrelas
                </p>
                <p className="mt-1 text-charcoal-300">
                  Finalistas: {band.entrants.map((e) => e.name).join(', ')}
                </p>
                <p className="mt-1 text-charcoal-300">
                  Clubes livres: {band.clubs.map((c) => c.name).join(', ')}
                </p>
              </div>
            ))}
          </div>
        </details>
      ) : null}

      {draw.status === 'Cancelled' && draw.cancelReason ? (
        <p className="rounded-lg border border-warning/50 bg-warning/10 p-3 text-sm text-warning">
          Cancelado em {draw.cancelledAt ? dateFormatter.format(new Date(draw.cancelledAt)) : '—'}:{' '}
          {draw.cancelReason}
        </p>
      ) : null}

      {draw.result ? (
        <div className="grid gap-3 md:grid-cols-2">
          {draw.result.groups.map((group) => (
            <div key={group.name} className="rounded-lg bg-charcoal-900 p-3 text-sm">
              <p className="font-display font-semibold text-gold-300">
                {isDistribution ? group.name : `Grupo ${group.name}`}
              </p>
              <ul className="mt-1 space-y-0.5 text-charcoal-300">
                {group.participantIds.map((id) => (
                  <li key={id}>{names.get(id) ?? id}</li>
                ))}
              </ul>
            </div>
          ))}
          {draw.result.clubs.length > 0 ? (
            <div className="rounded-lg bg-charcoal-900 p-3 text-sm md:col-span-2">
              <p className="font-display font-semibold text-gold-300">Clubes</p>
              <ul className="mt-1 grid gap-x-6 gap-y-0.5 text-charcoal-300 sm:grid-cols-2">
                {draw.result.clubs.map((c) => (
                  <li key={c.participantId}>
                    {names.get(c.participantId) ?? c.participantId} → {names.get(c.clubId) ?? c.clubId}
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
        </div>
      ) : null}

      {draw.seed && draw.result ? (
        <div className="flex flex-col gap-3">
          <Button variant="outline" className="self-start" onClick={() => void verify()} disabled={checking}>
            <ShieldCheck aria-hidden="true" className="size-4" />{' '}
            {checking ? 'Verificando…' : 'Verificar no meu navegador'}
          </Button>
          {verification ? (
            <ul
              className="space-y-1 text-sm"
              aria-label="Resultado da verificação"
              data-testid="verification"
            >
              <Check
                ok={verification.commitmentMatches}
                label="A semente revelada bate com o compromisso publicado antes"
              />
              <Check
                ok={verification.inputsHashMatches}
                label="As entradas não foram alteradas depois de publicadas"
              />
              <Check
                ok={verification.resultMatches}
                label="O algoritmo reproduz exatamente o resultado publicado"
              />
            </ul>
          ) : null}
        </div>
      ) : null}
    </Card>
  );
}

function Hash({ label, value, testId }: { label: string; value: string; testId?: string }) {
  return (
    <div>
      <dt className="text-charcoal-400">{label}</dt>
      <dd className="break-all font-mono text-gold-300" data-testid={testId}>
        {value}
      </dd>
    </div>
  );
}

function Check({ ok, label }: { ok: boolean; label: string }) {
  const Icon = ok ? CircleCheck : CircleX;
  return (
    <li className={`flex items-center gap-2 ${ok ? 'text-success' : 'text-danger'}`}>
      <Icon aria-hidden="true" className="size-4 shrink-0" /> {label}
      <span className="sr-only">{ok ? 'confere' : 'não confere'}</span>
    </li>
  );
}
