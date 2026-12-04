import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Archive, ArchiveRestore, Megaphone, Pencil, Plus } from 'lucide-react';
import { formatScore } from '@griffy/contracts';
import {
  Badge,
  Button,
  Card,
  Checkbox,
  EmptyState,
  Field,
  HighlightsGrid,
  PageHeader,
  StatTile,
  TextArea,
  TextInput,
} from '@griffy/ui';
import { apiFetch, fieldError } from '../api';
import { ErrorMessage, Loading, Panel } from '../components';
import type { AdminPage } from '../navigation';
import { toPersonOf } from '../people';
import type { AdminDashboard, AdminStats, Announcement, Match } from '../types';
import { UsageCard } from './usage';

const dateOnly = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString('pt-BR');

/** Admin home (PROMPT 06): same numbers as the public home (one builder in the API), plus organizer notices. */
export function DashboardPage({ page }: { page: AdminPage }) {
  const dashboard = useQuery({
    queryKey: ['dashboard'],
    queryFn: () => apiFetch<AdminDashboard>('/api/dashboard'),
  });
  const stats = useQuery({ queryKey: ['stats'], queryFn: () => apiFetch<AdminStats>('/api/stats') });
  const seasonId = dashboard.data?.season?.id;
  const matches = useQuery({
    queryKey: ['matches', seasonId],
    enabled: !!seasonId,
    queryFn: () => apiFetch<Match[]>(`/api/seasons/${seasonId ?? ''}/matches`),
  });

  if (dashboard.isPending) return <Loading what="painel" />;

  const current = dashboard.data?.dashboard.currentSeason ?? null;
  const season = dashboard.data?.season ?? null;
  const block = stats.data?.stats.seasons.find((s) => s.seasonId === season?.id);
  const personOf = toPersonOf(dashboard.data?.people ?? stats.data?.people);
  const byId = new Map((matches.data ?? []).map((m) => [m.id, m]));

  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <ErrorMessage error={dashboard.error ?? stats.error} />
      {!season || !current ? (
        <EmptyState
          icon={page.icon}
          title={page.emptyTitle}
          description="Abra as inscrições de um campeonato para ver o resumo aqui."
        />
      ) : (
        <div className="flex flex-col gap-6">
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="font-display text-xl font-semibold">{season.name}</h2>
            {season.isDemo ? <Badge className="border-warning text-warning">Demonstração</Badge> : null}
          </div>
          <div className="grid gap-3 sm:grid-cols-3 lg:grid-cols-5">
            <StatTile label="Participantes" value={current.participants} />
            <StatTile
              label="Jogos"
              value={current.played}
              hint="Partidas com resultado oficial (WO incluído)."
            />
            <StatTile label="Pendentes" value={current.pending} hint="Partidas ainda sem resultado." />
            <StatTile label="Gols" value={current.goals} />
            <StatTile
              label="Média"
              value={current.averageGoals.toLocaleString('pt-BR')}
              hint="Gols por partida oficial."
            />
          </div>
          {block ? <HighlightsGrid highlights={block.highlights} personOf={personOf} /> : null}
          <div className="grid gap-4 lg:grid-cols-2">
            <MatchList title="Últimos resultados" ids={current.recentMatchIds} byId={byId} />
            <MatchList title="Próximos jogos" ids={current.upcomingMatchIds} byId={byId} />
          </div>
        </div>
      )}
      <Announcements />
      <div className="mt-6">
        <UsageCard />
      </div>
    </>
  );
}

function MatchList({ title, ids, byId }: { title: string; ids: string[]; byId: Map<string, Match> }) {
  return (
    <Card className="flex flex-col gap-2">
      <h3 className="text-sm font-semibold uppercase tracking-wider text-charcoal-300">{title}</h3>
      {ids.length === 0 ? (
        <p className="text-sm text-charcoal-400">Nenhum.</p>
      ) : (
        <ul className="flex flex-col divide-y divide-charcoal-800 text-sm">
          {ids.map((id) => {
            const m = byId.get(id);
            if (!m) return null;
            return (
              <li key={id} className="flex items-center justify-between gap-3 py-2">
                <span>
                  {m.home.name} <span className="text-charcoal-400">x</span> {m.away.name}
                </span>
                <span className="font-display font-bold text-gold-300">
                  {m.state === 'Scheduled'
                    ? m.deadline
                      ? `até ${dateOnly(m.deadline)}`
                      : `rodada ${String(m.round)}`
                    : formatScore({ ...m, homeId: m.home.participantId })}
                </span>
              </li>
            );
          })}
        </ul>
      )}
    </Card>
  );
}

/** Organizer notices: one modal saves and closes; plain text only. */
function Announcements() {
  const queryClient = useQueryClient();
  const list = useQuery({
    queryKey: ['announcements'],
    queryFn: () => apiFetch<Announcement[]>('/api/announcements'),
  });
  const [editing, setEditing] = useState<Announcement | 'new' | null>(null);
  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: ['announcements'] }),
      queryClient.invalidateQueries({ queryKey: ['dashboard'] }),
    ]);
  const [showArchived, setShowArchived] = useState(false);
  // Soft delete: archived notices leave the panel and the site, never erased.
  const archive = useMutation({
    meta: { success: 'saved' },
    mutationFn: (a: Announcement) =>
      apiFetch<Announcement>(`/api/announcements/${a.id}/${a.isArchived ? 'restore' : 'archive'}`, {
        method: 'POST',
      }),
    onSuccess: refresh,
  });
  const visible = (list.data ?? []).filter((a) => showArchived || !a.isArchived);
  const archivedCount = (list.data ?? []).filter((a) => a.isArchived).length;

  return (
    <section className="mt-8 flex flex-col gap-3">
      <div className="flex items-center justify-between gap-3">
        <h2 className="flex items-center gap-2 font-display text-xl font-semibold">
          <Megaphone aria-hidden="true" className="size-5 text-gold-400" /> Avisos
        </h2>
        <Button onClick={() => setEditing('new')}>
          <Plus aria-hidden="true" className="size-4" /> Novo aviso
        </Button>
      </div>
      <ErrorMessage error={list.error ?? archive.error} />
      {archivedCount > 0 ? (
        <Checkbox
          id="show-archived-notices"
          label={`Mostrar arquivados (${String(archivedCount)})`}
          checked={showArchived}
          onChange={(e) => setShowArchived(e.target.checked)}
        />
      ) : null}
      {list.data && visible.length === 0 ? (
        <p className="text-sm text-charcoal-400">Nenhum aviso. Eles aparecem no início do site.</p>
      ) : null}
      <ul className="grid gap-3 md:grid-cols-2">
        {visible.map((a) => (
          <li key={a.id}>
            <Card className="flex h-full flex-col gap-2">
              <div className="flex items-start justify-between gap-2">
                <p className="font-semibold">{a.title}</p>
                <div className="flex gap-1">
                  {a.isDemo ? <Badge className="border-warning text-warning">Demo</Badge> : null}
                  <Badge className={a.isActive ? '' : 'border-charcoal-600 text-charcoal-400'}>
                    {a.isArchived ? 'Arquivado' : a.isActive ? 'No ar' : 'Vencido'}
                  </Badge>
                </div>
              </div>
              <p className="whitespace-pre-line text-sm text-charcoal-300">{a.body}</p>
              <div className="mt-auto flex items-center justify-between gap-2 text-xs text-charcoal-400">
                <span>{a.expiresOn ? `até ${dateOnly(a.expiresOn)}` : 'sem validade'}</span>
                <span className="flex gap-1">
                  <Button variant="ghost" onClick={() => setEditing(a)} aria-label={`Editar ${a.title}`}>
                    <Pencil aria-hidden="true" className="size-4" />
                  </Button>
                  <Button
                    variant="ghost"
                    onClick={() => archive.mutate(a)}
                    disabled={archive.isPending}
                    aria-label={`${a.isArchived ? 'Restaurar' : 'Arquivar'} ${a.title}`}
                  >
                    {a.isArchived ? (
                      <ArchiveRestore aria-hidden="true" className="size-4" />
                    ) : (
                      <Archive aria-hidden="true" className="size-4" />
                    )}
                  </Button>
                </span>
              </div>
            </Card>
          </li>
        ))}
      </ul>
      {editing ? (
        <AnnouncementForm
          announcement={editing === 'new' ? null : editing}
          onClose={() => setEditing(null)}
          onSaved={refresh}
        />
      ) : null}
    </section>
  );
}

function AnnouncementForm({
  announcement,
  onClose,
  onSaved,
}: {
  announcement: Announcement | null;
  onClose: () => void;
  onSaved: () => Promise<unknown>;
}) {
  const [title, setTitle] = useState(announcement?.title ?? '');
  const [body, setBody] = useState(announcement?.body ?? '');
  const [expiresOn, setExpiresOn] = useState(announcement?.expiresOn ?? '');
  const [isDemo, setIsDemo] = useState(announcement?.isDemo ?? false);
  const save = useMutation({
    meta: { success: announcement ? 'saved' : 'created' },
    mutationFn: () =>
      apiFetch<Announcement>(announcement ? `/api/announcements/${announcement.id}` : '/api/announcements', {
        method: announcement ? 'PUT' : 'POST',
        json: { title, body, expiresOn: expiresOn || null, isDemo },
      }),
    onSuccess: async () => {
      await onSaved();
      onClose();
    },
  });

  return (
    <Panel title={announcement ? 'Editar aviso' : 'Novo aviso'} onClose={onClose}>
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Field label="Título" htmlFor="a-title" error={fieldError(save.error, 'title')}>
          <TextInput
            id="a-title"
            required
            maxLength={80}
            value={title}
            onChange={(e) => setTitle(e.target.value)}
          />
        </Field>
        <Field label="Texto (sem formatação)" htmlFor="a-body" error={fieldError(save.error, 'body')}>
          <TextArea
            id="a-body"
            required
            maxLength={500}
            rows={4}
            value={body}
            onChange={(e) => setBody(e.target.value)}
          />
        </Field>
        <Field label="Mostrar até (opcional)" htmlFor="a-expires">
          <TextInput
            id="a-expires"
            type="date"
            value={expiresOn}
            onChange={(e) => setExpiresOn(e.target.value)}
          />
        </Field>
        <Checkbox
          id="a-demo"
          label="Demonstração (nunca publicado)"
          checked={isDemo}
          onChange={(e) => setIsDemo(e.target.checked)}
        />
        <ErrorMessage error={save.error} />
        <div className="flex justify-end gap-2">
          <Button variant="ghost" onClick={onClose}>
            Cancelar
          </Button>
          <Button type="submit" disabled={save.isPending}>
            {save.isPending ? 'Salvando…' : 'Salvar'}
          </Button>
        </div>
      </form>
    </Panel>
  );
}
