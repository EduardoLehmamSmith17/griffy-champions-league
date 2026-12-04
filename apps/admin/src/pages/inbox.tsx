import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, Check, Copy, Download, Link2, MessageCircle, X } from 'lucide-react';
import { identityKindLabels, positionLabels, type PlayerPosition } from '@griffy/contracts';
import {
  Badge,
  Button,
  Card,
  Checkbox,
  EmptyState,
  Field,
  Hint,
  PageHeader,
  Select,
  Tabs,
  TextInput,
} from '@griffy/ui';
import { apiFetch, apiObjectUrl } from '../api';
import { ErrorMessage, Loading, Panel } from '../components';
import type { AdminPage } from '../navigation';
import { useFlaggedTerms, useParticipants, useSeasons, useTeams } from '../queries';
import { flaggedTerm } from '../flagged';
import type {
  InboxItem,
  InboxStatus,
  Invite,
  InviteCreated,
  InviteKind,
  PullResult,
  Season,
  SubmissionKind,
} from '../types';
import { formatDateTime } from '../time';

type View = 'queue' | 'links';

const inboxKey = (status: InboxStatus) => ['inbox', status] as const;
const invitesKey = (seasonId: string) => ['invites', seasonId] as const;

const kindLabels: Record<SubmissionKind, string> = {
  PlayerRegistration: 'Inscrição de jogador',
  TeamCrest: 'Escudo do time',
  TeamProfile: 'Dados do time',
  CheckIn: 'Check-in',
  MatchResult: 'Resultado',
  PlayerInvite: 'Link de jogadores',
};

const inviteLabels: Record<InviteKind, string> = {
  Captain: 'Capitão',
  Player: 'Jogadores',
  Competitor: 'Participante',
};

const statusLabels: Record<InboxStatus, string> = {
  Pending: 'Pendentes',
  Approved: 'Aprovados',
  Rejected: 'Recusados',
};

/**
 * D15/D18 (ADR-007): signed links per team or participant and the approval queue. The queue comes from the inbox
 * Worker only when the organizer asks ("Buscar envios"); everything is validated again here and nothing is
 * published before approval (check-ins and results both sides agree on are applied by rule).
 */
export function InboxPage({ page }: { page: AdminPage }) {
  const [view, setView] = useState<View>('queue');
  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <Tabs
        label="Inscrições"
        active={view}
        onChange={setView}
        tabs={[
          { id: 'queue', label: 'Fila de aprovação' },
          { id: 'links', label: 'Links' },
        ]}
      />
      {view === 'queue' ? <QueueView /> : <LinksView page={page} />}
    </>
  );
}

function QueueView() {
  const queryClient = useQueryClient();
  const [status, setStatus] = useState<InboxStatus>('Pending');
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [rejecting, setRejecting] = useState<string[] | null>(null);
  const [lastPull, setLastPull] = useState<PullResult | null>(null);
  const items = useQuery({
    queryKey: inboxKey(status),
    queryFn: () => apiFetch<InboxItem[]>(`/api/inbox?status=${status}`),
  });

  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: ['inbox'] }),
      queryClient.invalidateQueries({ queryKey: ['matches'] }),
      queryClient.invalidateQueries({ queryKey: ['roster'] }),
      queryClient.invalidateQueries({ queryKey: ['teams'] }),
      queryClient.invalidateQueries({ queryKey: ['participants'] }),
    ]);

  const pull = useMutation({
    mutationFn: () => apiFetch<PullResult>('/api/inbox/pull', { method: 'POST' }),
    onSuccess: async (result) => {
      setLastPull(result);
      await refresh();
    },
  });

  /** Batch = one call per item, in order: each one is validated again and a failure does not stop the rest. */
  const approve = useMutation({
    mutationFn: async (ids: string[]) => {
      const failures: string[] = [];
      for (const id of ids) {
        try {
          await apiFetch<InboxItem>(`/api/inbox/${id}/approve`, { method: 'POST' });
        } catch (error) {
          failures.push(error instanceof Error ? error.message : 'Falha ao aprovar.');
        }
      }
      if (failures.length > 0)
        throw new Error(`${String(failures.length)} envio(s) não aprovados: ${failures[0] ?? ''}`);
    },
    onSettled: async () => {
      setSelected(new Set());
      await refresh();
    },
  });

  const list = items.data ?? [];
  const pending = status === 'Pending';
  const allSelected = list.length > 0 && list.every((i) => selected.has(i.id));

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-end gap-3">
        <Button onClick={() => pull.mutate()} disabled={pull.isPending} data-testid="inbox-pull">
          <Download aria-hidden="true" className="size-4" /> Buscar envios
        </Button>
        <Hint label="">
          Traz o que chegou pelos links, valida tudo de novo nesta máquina e guarda como pendente. Check-in e
          placar igual dos dois lados entram sozinhos.
        </Hint>
        <Field label="Mostrar" htmlFor="inbox-status" className="min-w-40">
          <Select
            id="inbox-status"
            value={status}
            onChange={(e) => {
              setStatus(e.target.value as InboxStatus);
              setSelected(new Set());
            }}
          >
            {(Object.keys(statusLabels) as InboxStatus[]).map((s) => (
              <option key={s} value={s}>
                {statusLabels[s]}
              </option>
            ))}
          </Select>
        </Field>
      </div>
      {lastPull ? (
        <p role="status" className="text-sm text-charcoal-200" data-testid="inbox-pull-result">
          {lastPull.received} novo(s) pendente(s), {lastPull.applied} aplicado(s) sozinho(s),{' '}
          {lastPull.refused} recusado(s) na revalidação.
        </p>
      ) : null}
      <ErrorMessage error={pull.error ?? approve.error} />
      {items.isPending ? (
        <Loading what="fila" />
      ) : items.isError ? (
        <ErrorMessage error={items.error} />
      ) : list.length === 0 ? (
        <EmptyState
          title="Nada aqui"
          description="Use “Buscar envios” para trazer o que chegou pelos links."
        />
      ) : (
        <>
          {pending ? (
            <div className="flex flex-wrap items-center gap-3">
              <Checkbox
                id="inbox-all"
                label="Selecionar todos"
                checked={allSelected}
                onChange={(e) => setSelected(e.target.checked ? new Set(list.map((i) => i.id)) : new Set())}
              />
              <Button
                disabled={selected.size === 0 || approve.isPending}
                onClick={() => approve.mutate([...selected])}
                data-testid="inbox-approve-selected"
              >
                <Check aria-hidden="true" className="size-4" /> Aprovar ({selected.size})
              </Button>
              <Button
                variant="outline"
                disabled={selected.size === 0}
                onClick={() => setRejecting([...selected])}
                data-testid="inbox-reject-selected"
              >
                <X aria-hidden="true" className="size-4" /> Recusar ({selected.size})
              </Button>
            </div>
          ) : null}
          <ul className="flex flex-col gap-3" data-testid="inbox-list">
            {list.map((item) => (
              <li key={item.id}>
                <ItemCard
                  item={item}
                  selectable={pending}
                  selected={selected.has(item.id)}
                  onSelect={(on) =>
                    setSelected((current) => {
                      const next = new Set(current);
                      if (on) next.add(item.id);
                      else next.delete(item.id);
                      return next;
                    })
                  }
                  onApprove={() => approve.mutate([item.id])}
                  onReject={() => setRejecting([item.id])}
                />
              </li>
            ))}
          </ul>
        </>
      )}
      {rejecting ? (
        <RejectPanel
          ids={rejecting}
          onClose={() => setRejecting(null)}
          onDone={async () => {
            setRejecting(null);
            setSelected(new Set());
            await refresh();
          }}
        />
      ) : null}
    </div>
  );
}

function ItemCard({
  item,
  selectable,
  selected,
  onSelect,
  onApprove,
  onReject,
}: {
  item: InboxItem;
  selectable: boolean;
  selected: boolean;
  onSelect: (on: boolean) => void;
  onApprove: () => void;
  onReject: () => void;
}) {
  const terms = useFlaggedTerms();
  const flagged = flaggedTerm(
    [text(item.payload.displayName), text(item.payload.name), text(item.payload.shortName)],
    terms.data ?? [],
  );
  return (
    <Card className="flex flex-col gap-3 p-4" data-testid="inbox-item">
      <div className="flex flex-wrap items-center gap-2">
        {selectable ? (
          <Checkbox
            id={`sel-${item.id}`}
            label=""
            aria-label={`Selecionar ${kindLabels[item.kind]} de ${item.team}`}
            checked={selected}
            onChange={(e) => onSelect(e.target.checked)}
          />
        ) : null}
        <Badge>{kindLabels[item.kind]}</Badge>
        <span className="font-medium">{item.team}</span>
        {item.match ? <span className="text-sm text-charcoal-300">· {item.match}</span> : null}
        <span className="ml-auto text-xs text-charcoal-400">enviado {formatDateTime(item.submittedAt)}</span>
      </div>
      <Details item={item} />
      {flagged ? (
        <p className="text-sm font-medium text-warning" data-testid="inbox-flagged">
          ⚠ Nome sinalizado: contém &quot;{flagged}&quot;. Confira antes de aprovar.
        </p>
      ) : null}
      {item.agreement ? <AgreementBadge agreement={item.agreement} /> : null}
      {item.warnings?.length ? (
        <ul className="flex flex-col gap-1 text-sm text-warning" data-testid="inbox-warnings">
          {item.warnings.map((w) => (
            <li key={w}>⚠ {w}</li>
          ))}
        </ul>
      ) : null}
      {item.hasImage ? <PrivateImage id={item.id} alt={kindLabels[item.kind]} /> : null}
      {item.reason ? (
        <p className="text-sm text-charcoal-300">
          {item.automatic ? 'Automático: ' : item.status === 'Rejected' ? 'Motivo: ' : ''}
          {item.reason}
        </p>
      ) : null}
      {selectable ? (
        <div className="flex gap-2">
          <Button onClick={onApprove}>
            <Check aria-hidden="true" className="size-4" /> Aprovar
          </Button>
          <Button variant="outline" onClick={onReject}>
            <X aria-hidden="true" className="size-4" /> Recusar
          </Button>
        </div>
      ) : null}
    </Card>
  );
}

function AgreementBadge({ agreement }: { agreement: NonNullable<InboxItem['agreement']> }) {
  const text =
    agreement === 'Agree'
      ? 'Conferem: o outro lado enviou o mesmo placar.'
      : agreement === 'Diverge'
        ? 'Divergem: o outro lado enviou outro placar. Confira os prints antes de aprovar.'
        : 'Só um lado enviou até agora.';
  return (
    <p
      className={agreement === 'Diverge' ? 'text-sm font-medium text-danger' : 'text-sm text-charcoal-200'}
      data-testid="inbox-agreement"
    >
      {text}
    </p>
  );
}

const text = (value: unknown) =>
  typeof value === 'string' || typeof value === 'number' ? String(value) : '';

/** Submitted data shown as plain text (never HTML). */
function Details({ item }: { item: InboxItem }) {
  const p = item.payload;
  const rows: [string, string][] = [];
  if (item.kind === 'PlayerRegistration') {
    rows.push(['Nome', text(p.displayName)]);
    rows.push([
      identityKindLabels[text(p.identityKind) as keyof typeof identityKindLabels] ?? 'Identificador',
      text(p.gamertag),
    ]);
    rows.push(['Plataforma', text(p.platform)]);
    rows.push(['Posição', positionLabels[text(p.position) as PlayerPosition] ?? text(p.position)]);
    rows.push(['Termos', text(p.termsVersion)]);
  } else if (item.kind === 'TeamProfile') {
    rows.push(['Nome', text(p.name)]);
    rows.push(['Sigla', text(p.shortName)]);
    rows.push(['Cores', [text(p.primaryColor), text(p.secondaryColor)].filter(Boolean).join(' / ')]);
  } else if (item.kind === 'MatchResult') {
    rows.push(['Placar', `${text(p.homeGoals)} x ${text(p.awayGoals)}`]);
    if (p.sheet) rows.push(['Súmula', 'enviada (aplicada quando os dois lados mandarem)']);
  }
  if (rows.length === 0) return null;
  return (
    <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
      {rows.map(([label, value]) => (
        <div key={label} className="contents">
          <dt className="text-charcoal-400">{label}</dt>
          <dd>{value}</dd>
        </div>
      ))}
    </dl>
  );
}

/** Private image already re-encoded by the API (never the file as sent). */
function PrivateImage({ id, alt }: { id: string; alt: string }) {
  const [url, setUrl] = useState<string | null>(null);
  useEffect(() => {
    let created: string | null = null;
    let active = true;
    void apiObjectUrl(`/api/inbox/${id}/image`)
      .then((u) => {
        created = u;
        if (active) setUrl(u);
        else URL.revokeObjectURL(u);
      })
      .catch(() => undefined);
    return () => {
      active = false;
      if (created) URL.revokeObjectURL(created);
    };
  }, [id]);
  return url ? (
    <img src={url} alt={alt} className="max-h-48 w-fit rounded border border-charcoal-700" />
  ) : null;
}

function RejectPanel({
  ids,
  onClose,
  onDone,
}: {
  ids: string[];
  onClose: () => void;
  onDone: () => Promise<void>;
}) {
  const [reason, setReason] = useState('');
  const reject = useMutation({
    mutationFn: async () => {
      for (const id of ids) {
        await apiFetch<InboxItem>(`/api/inbox/${id}/reject`, { method: 'POST', json: { reason } });
      }
    },
    onSuccess: onDone,
  });
  return (
    <Panel title={`Recusar ${String(ids.length)} envio(s)`} onClose={onClose}>
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          reject.mutate();
        }}
      >
        <Field
          label={
            <Hint label="Motivo">Quem enviou vê este texto pelo próprio link. De 3 a 300 caracteres.</Hint>
          }
          htmlFor="reject-reason"
        >
          <TextInput
            id="reject-reason"
            value={reason}
            maxLength={300}
            onChange={(e) => setReason(e.target.value)}
            required
          />
        </Field>
        <ErrorMessage error={reject.error} />
        <Button type="submit" variant="danger" disabled={reject.isPending || reason.trim().length < 3}>
          Recusar
        </Button>
      </form>
    </Panel>
  );
}

function LinksView({ page }: { page: AdminPage }) {
  const seasons = useSeasons();
  const [seasonId, setSeasonId] = useState('');
  const open = (seasons.data ?? []).filter((s) => !s.isArchived && s.status !== 'Finished');
  const selected = seasonId || open[0]?.id || '';

  if (seasons.isPending) return <Loading what="campeonatos" />;
  if (seasons.isError) return <ErrorMessage error={seasons.error} />;
  if (open.length === 0)
    return (
      <EmptyState
        icon={page.icon}
        title="Nenhum campeonato em andamento"
        description="Links são por campeonato."
      />
    );

  return (
    <div className="flex flex-col gap-4">
      <Field label="Campeonato" htmlFor="links-season" className="max-w-md">
        <Select id="links-season" value={selected} onChange={(e) => setSeasonId(e.target.value)}>
          {open.map((s) => (
            <option key={s.id} value={s.id}>
              {s.name}
            </option>
          ))}
        </Select>
      </Field>
      {selected ? <SeasonLinks seasonId={selected} /> : null}
    </div>
  );
}

function SeasonLinks({ seasonId }: { seasonId: string }) {
  const queryClient = useQueryClient();
  const season = useQuery({
    queryKey: ['season', seasonId],
    queryFn: () => apiFetch<Season>(`/api/seasons/${seasonId}`),
  });
  const invites = useQuery({
    queryKey: invitesKey(seasonId),
    queryFn: () => apiFetch<Invite[]>(`/api/invites?seasonId=${seasonId}`),
  });
  const teams = useTeams();
  const participants = useParticipants();
  const [created, setCreated] = useState<InviteCreated | null>(null);
  const [days, setDays] = useState('7');

  const clubs = season.data?.modality === 'Clubs';
  const competitors = useMemo(() => {
    const ids = new Set(
      season.data?.divisions.flatMap((d) => d.registrations.map((r) => r.participantId)) ?? [],
    );
    const named = clubs
      ? (teams.data ?? []).map((t) => ({ id: t.id, name: t.name }))
      : (participants.data ?? []).map((p) => ({ id: p.id, name: p.displayName }));
    return named.filter((n) => ids.has(n.id)).sort((a, b) => a.name.localeCompare(b.name, 'pt-BR'));
  }, [season.data, teams.data, participants.data, clubs]);

  const create = useMutation({
    mutationFn: (teamId: string) =>
      apiFetch<InviteCreated>('/api/invites', {
        method: 'POST',
        json: {
          seasonId,
          teamId,
          kind: (clubs ? 'Captain' : 'Competitor') satisfies InviteKind,
          validityHours: Math.min(Math.max(Number(days) || 7, 1), 30) * 24,
          maxUses: clubs ? 60 : 40,
        },
      }),
    onSuccess: async (result) => {
      setCreated(result);
      await queryClient.invalidateQueries({ queryKey: invitesKey(seasonId) });
    },
  });
  const revoke = useMutation({
    mutationFn: (id: string) => apiFetch<Invite>(`/api/invites/${id}/revoke`, { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: invitesKey(seasonId) }),
  });

  if (season.isPending || invites.isPending) return <Loading what="links" />;
  if (season.isError) return <ErrorMessage error={season.error} />;
  if (invites.isError) return <ErrorMessage error={invites.error} />;

  const usesSchedule = season.data.schedule.checkInMinutes > 0 || season.data.schedule.competitorResults;
  return (
    <div className="flex flex-col gap-4">
      <p className="text-sm text-charcoal-300">
        {clubs
          ? 'Link do capitão: completa dados e escudo do time, cadastra jogadores, gera o link de jogadores e (se ligados) faz check-in e envia resultado.'
          : usesSchedule
            ? 'Link do participante: check-in e envio de resultado das próprias partidas.'
            : 'Ligue o check-in ou o resultado pelo link na agenda do campeonato para usar links de participante.'}
      </p>
      <Field
        label={<Hint label="Validade (dias)">De 1 a 30 dias. Revogar vale na hora.</Hint>}
        htmlFor="links-days"
        className="max-w-40"
      >
        <TextInput
          id="links-days"
          inputMode="numeric"
          value={days}
          onChange={(e) => setDays(e.target.value)}
        />
      </Field>
      <ErrorMessage error={create.error ?? revoke.error} />
      <ul className="flex flex-col gap-3" data-testid="links-list">
        {competitors.map((c) => {
          const mine = (invites.data ?? []).filter((i) => i.teamId === c.id);
          return (
            <li key={c.id}>
              <Card className="flex flex-col gap-2 p-4">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="font-medium">{c.name}</span>
                  <Button
                    className="ml-auto"
                    variant="outline"
                    disabled={create.isPending || (!clubs && !usesSchedule)}
                    onClick={() => create.mutate(c.id)}
                  >
                    <Link2 aria-hidden="true" className="size-4" />{' '}
                    {clubs ? 'Gerar link do capitão' : 'Gerar link'}
                  </Button>
                </div>
                {mine.length > 0 ? (
                  <ul className="flex flex-col gap-1 text-sm">
                    {mine.map((i) => (
                      <li key={i.id} className="flex flex-wrap items-center gap-2" data-testid="invite-row">
                        <Badge>{inviteLabels[i.kind]}</Badge>
                        <span className={i.active ? 'text-success' : 'text-charcoal-400'}>
                          {i.revokedAt ? 'Revogado' : i.active ? 'Ativo' : 'Vencido'}
                        </span>
                        <span className="text-charcoal-400">até {formatDateTime(i.expiresAt)}</span>
                        <span className="text-charcoal-400">· {i.received} envio(s)</span>
                        {i.active ? (
                          <Button
                            variant="ghost"
                            className="ml-auto"
                            onClick={() => revoke.mutate(i.id)}
                            aria-label={`Revogar link ${inviteLabels[i.kind]} de ${c.name}`}
                          >
                            <Ban aria-hidden="true" className="size-4" /> Revogar
                          </Button>
                        ) : null}
                      </li>
                    ))}
                  </ul>
                ) : null}
              </Card>
            </li>
          );
        })}
      </ul>
      {created ? <CreatedPanel created={created} onClose={() => setCreated(null)} /> : null}
    </div>
  );
}

/** The link is shown only now: it is not stored anywhere (the token travels in the URL fragment). */
function CreatedPanel({ created, onClose }: { created: InviteCreated; onClose: () => void }) {
  const [copied, setCopied] = useState(false);
  const message = `Seu link para o campeonato (${created.invite.team}): ${created.link}`;
  return (
    <Panel title="Link criado" onClose={onClose}>
      <div className="flex flex-col gap-3">
        <p className="text-sm text-charcoal-300">
          Copie agora: por segurança o link não fica guardado. Se perder, revogue e gere outro.
        </p>
        <TextInput readOnly value={created.link} aria-label="Link do convite" data-testid="invite-link" />
        <div className="flex flex-wrap gap-2">
          <Button
            onClick={() =>
              void navigator.clipboard.writeText(created.link).then(() => {
                setCopied(true);
              })
            }
          >
            <Copy aria-hidden="true" className="size-4" /> {copied ? 'Copiado' : 'Copiar'}
          </Button>
          <a
            className="inline-flex items-center gap-2 rounded-lg border border-charcoal-600 px-3 py-2 text-sm hover:border-gold-500"
            href={`https://wa.me/?text=${encodeURIComponent(message)}`}
            target="_blank"
            rel="noopener noreferrer"
          >
            <MessageCircle aria-hidden="true" className="size-4" /> WhatsApp
          </a>
        </div>
      </div>
    </Panel>
  );
}
