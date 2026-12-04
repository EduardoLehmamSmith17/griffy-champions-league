import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Archive, ArchiveRestore, Plus, Trash2 } from 'lucide-react';
import { positionLabels, roleLabels } from '@griffy/contracts';
import {
  Avatar,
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
import { apiFetch, fieldError, publicDataUrl, uploadFile } from '../api';
import { ErrorMessage, Loading, Panel } from '../components';
import type { AdminPage } from '../navigation';
import { formatDateTime } from '../time';
import {
  keys,
  useGameVersions,
  useParticipants,
  usePlatforms,
  useTeamMembers,
  useTeams,
  useUltimateTeams,
} from '../queries';
import { ClubsTab, ImportTab } from './catalog';
import type {
  MatchEligibility,
  PlayerPosition,
  RosterEntry,
  RosterRole,
  Season,
  Team,
  TeamHistory,
  TeamMember,
} from '../types';

const positions: PlayerPosition[] = ['Goalkeeper', 'Defender', 'Midfielder', 'Forward'];
const roles: RosterRole[] = ['Player', 'Captain', 'ViceCaptain'];

type Section = 'real' | 'ut' | 'pro';

const sections = [
  { id: 'real', label: 'Clubes reais' },
  { id: 'ut', label: 'Ultimate Team' },
  { id: 'pro', label: 'Pro Clubs' },
] as const;

/** Clubs and teams of the three modalities: catalog clubs, Ultimate Team teams and Pro Clubs teams. */
export function ClubsAndTeamsPage({ page }: { page: AdminPage }) {
  const [tab, setTab] = useState<Section>('real');
  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <Tabs label="Modalidades" tabs={sections} active={tab} onChange={setTab} />
      {tab === 'real' ? <RealClubs /> : null}
      {tab === 'ut' ? <UltimateTeamsList /> : null}
      {tab === 'pro' ? <ProClubsTeams emptyTitle={page.emptyTitle} icon={page.icon} /> : null}
    </>
  );
}

/** Catalog clubs with stars per game version, plus the CSV import. */
function RealClubs() {
  const [importing, setImporting] = useState(false);
  return (
    <div className="flex flex-col gap-6">
      <ClubsTab />
      <div>
        <Button variant="outline" onClick={() => setImporting((v) => !v)} aria-expanded={importing}>
          {importing ? 'Fechar importação' : 'Importar clubes (CSV)'}
        </Button>
      </div>
      {importing ? <ImportTab /> : null}
    </div>
  );
}

/** D13: every Ultimate Team by game version. Teams are created and edited in the player's register. */
function UltimateTeamsList() {
  const teams = useUltimateTeams();
  const versions = useGameVersions();
  const participants = useParticipants();
  const [versionId, setVersionId] = useState('');
  if (teams.isPending || versions.isPending || participants.isPending) return <Loading what="times" />;
  if (teams.isError) return <ErrorMessage error={teams.error} />;
  if (versions.isError) return <ErrorMessage error={versions.error} />;
  const selected = versionId || versions.data[0]?.id || '';
  const names = new Map((participants.data ?? []).map((p) => [p.id, p.displayName]));
  const list = teams.data
    .filter((t) => t.gameVersionId === selected)
    .sort((a, b) => a.name.localeCompare(b.name, 'pt-BR'));
  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-end gap-3">
        <Field label="Versão" htmlFor="ut-list-version" className="min-w-48">
          <Select id="ut-list-version" value={selected} onChange={(e) => setVersionId(e.target.value)}>
            {versions.data.map((v) => (
              <option key={v.id} value={v.id}>
                {v.name}
              </option>
            ))}
          </Select>
        </Field>
        <p className="pb-2 text-sm text-charcoal-300">
          <Hint label={`${String(list.length)} times`}>
            Crie ou edite o time UT no cadastro do participante (Participantes › Editar). Só quem tem time na
            versão entra em campeonatos Ultimate Team.
          </Hint>
        </p>
      </div>
      {list.length === 0 ? (
        <EmptyState
          title="Nenhum time UT nesta versão"
          description="Cadastre o time no participante: versão, nome e escudo."
        />
      ) : (
        <div
          className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3"
          role="list"
          aria-label="Times Ultimate Team"
        >
          {list.map((team) => (
            <div
              key={team.id}
              role="listitem"
              className="flex items-center gap-3 rounded-lg border border-charcoal-700 bg-charcoal-850 p-3"
            >
              <Avatar name={team.name} src={publicDataUrl(team.crestPath)} className="size-12" />
              <span className="min-w-0">
                <span className="block truncate font-semibold">{team.name}</span>
                <span className="block truncate text-xs text-charcoal-400">
                  {names.get(team.participantId) ?? '?'}
                </span>
              </span>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

/** D14: Pro Clubs teams (name, short name, crest, platform) and their permanent squads. */
function ProClubsTeams({ emptyTitle, icon }: { emptyTitle: string; icon: AdminPage['icon'] }) {
  const teams = useTeams();
  const members = useTeamMembers();
  const [editing, setEditing] = useState<Team | 'new' | null>(null);
  const [showArchived, setShowArchived] = useState(false);
  const visible = (teams.data ?? []).filter((t) => showArchived || !t.isArchived);
  const archivedCount = (teams.data ?? []).filter((t) => t.isArchived).length;
  const squad = (teamId: string) => (members.data ?? []).filter((m) => m.teamId === teamId);
  const captain = (teamId: string) => squad(teamId).find((m) => m.role === 'Captain')?.name;

  return (
    <>
      <div className="mb-4">
        <Button onClick={() => setEditing('new')}>
          <Plus aria-hidden="true" className="size-4" /> Novo time
        </Button>
      </div>
      {editing ? (
        <div className="mb-6">
          <TeamForm
            key={editing === 'new' ? 'new' : editing.id}
            team={editing === 'new' ? null : editing}
            onClose={() => setEditing(null)}
          />
        </div>
      ) : null}
      {teams.isPending ? <Loading what="times" /> : null}
      {teams.isError ? <ErrorMessage error={teams.error} /> : null}
      {teams.data && teams.data.length === 0 && !editing ? (
        <EmptyState
          icon={icon}
          title={emptyTitle}
          description="Cadastre os times de Pro Clubs e ligue os jogadores no cadastro de cada participante."
        />
      ) : null}
      {archivedCount > 0 ? (
        <Checkbox
          id="teams-archived"
          className="mb-3"
          label={`Mostrar arquivados (${String(archivedCount)})`}
          checked={showArchived}
          onChange={(e) => setShowArchived(e.target.checked)}
        />
      ) : null}
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3" role="list" aria-label="Times de Pro Clubs">
        {visible.map((team) => (
          <button
            key={team.id}
            type="button"
            role="listitem"
            onClick={() => setEditing(team)}
            className="flex items-center gap-3 rounded-lg border border-charcoal-700 bg-charcoal-850 p-3 text-left hover:border-charcoal-600"
          >
            <Avatar name={team.name} src={publicDataUrl(team.crestPath)} className="size-12" />
            <span className="min-w-0">
              <span className="block truncate font-semibold">{team.name}</span>
              <span className="block truncate text-xs text-charcoal-400">
                {team.shortName} · {squad(team.id).length} no elenco
                {captain(team.id) ? ` · capitão ${captain(team.id) ?? ''}` : ''}
                {team.isDemo ? ' · demonstração' : ''}
                {team.isArchived ? ' · arquivado' : ''}
              </span>
            </span>
          </button>
        ))}
      </div>
    </>
  );
}

function TeamForm({ team, onClose }: { team: Team | null; onClose: () => void }) {
  const queryClient = useQueryClient();
  const platforms = usePlatforms();
  const active = (platforms.data ?? []).filter((p) => p.isActive);
  const [name, setName] = useState(team?.name ?? '');
  const [shortName, setShortName] = useState(team?.shortName ?? '');
  const [platformId, setPlatformId] = useState(team?.platformId ?? '');
  const [isDemo, setIsDemo] = useState(team?.isDemo ?? false);
  const [crest, setCrest] = useState<File | null>(null);
  const selectedPlatform = platformId || active[0]?.id || '';
  const refresh = () => queryClient.invalidateQueries({ queryKey: keys.teams });

  const save = useMutation({
    meta: { success: team ? 'saved' : 'created' },
    mutationFn: async () => {
      const json = {
        name,
        shortName,
        // No color fields on screen: existing colors are kept, new teams get the default.
        primaryColor: team?.primaryColor ?? null,
        secondaryColor: team?.secondaryColor ?? null,
        platformId: selectedPlatform,
        isDemo,
      };
      let saved = team
        ? await apiFetch<Team>(`/api/teams/${team.id}`, { method: 'PUT', json })
        : await apiFetch<Team>('/api/teams', { method: 'POST', json });
      if (crest) saved = await uploadFile<Team>(`/api/teams/${saved.id}/crest`, crest);
      return saved;
    },
    onSuccess: async () => {
      await refresh();
      onClose();
    },
  });
  const removeCrest = useMutation({
    meta: { success: 'saved' },
    mutationFn: () => apiFetch<Team>(`/api/teams/${team?.id ?? ''}/crest`, { method: 'DELETE' }),
    onSuccess: refresh,
  });
  const archive = useMutation({
    meta: { success: team?.isArchived ? 'restored' : 'archived' },
    mutationFn: () =>
      apiFetch<Team>(`/api/teams/${team?.id ?? ''}/${team?.isArchived ? 'restore' : 'archive'}`, {
        method: 'POST',
      }),
    onSuccess: async () => {
      await refresh();
      onClose();
    },
  });

  return (
    <Panel title={team ? team.name : 'Novo time'} onClose={onClose} size="lg">
      <form
        className="grid gap-4 md:grid-cols-3"
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Field label="Nome" htmlFor="team-name" error={fieldError(save.error, 'name')}>
          <TextInput id="team-name" maxLength={40} value={name} onChange={(e) => setName(e.target.value)} />
        </Field>
        <Field
          label={<Hint label="Sigla">2 a 5 letras ou números, em maiúsculas. Ex.: GFC.</Hint>}
          htmlFor="team-short"
          error={fieldError(save.error, 'shortName')}
        >
          <TextInput
            id="team-short"
            maxLength={5}
            value={shortName}
            onChange={(e) => setShortName(e.target.value.toUpperCase())}
          />
        </Field>
        <Field
          label={
            <Hint label="Plataforma">
              Onde o time joga. Não muda com o time inscrito num campeonato congelado em andamento.
            </Hint>
          }
          htmlFor="team-platform"
          error={fieldError(save.error, 'platformId')}
        >
          <Select id="team-platform" value={selectedPlatform} onChange={(e) => setPlatformId(e.target.value)}>
            {active.map((p) => (
              <option key={p.id} value={p.id}>
                {p.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field
          label={<Hint label="Escudo">PNG, JPEG ou WebP. É regravado no servidor (sem metadados).</Hint>}
          htmlFor="team-crest"
          className="md:col-span-2"
        >
          <div className="flex min-w-0 items-center gap-3">
            <Avatar name={name || '?'} src={publicDataUrl(team?.crestPath)} className="size-12 shrink-0" />
            <input
              id="team-crest"
              type="file"
              accept="image/png,image/jpeg,image/webp"
              className="min-w-0 flex-1 text-xs text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-700 file:px-3 file:py-1 file:text-ivory"
              onChange={(e) => setCrest(e.target.files?.[0] ?? null)}
            />
          </div>
          {/* No local preview: the crest is shown after the server re-encodes it (safe upload flow). */}
          {crest ? (
            <p className="text-xs text-charcoal-400">Escudo escolhido; aparece depois de salvar.</p>
          ) : null}
        </Field>
        <div className="flex items-end pb-2">
          <Checkbox
            id="team-demo"
            label="Time de demonstração (nunca publicado)"
            checked={isDemo}
            onChange={(e) => setIsDemo(e.target.checked)}
          />
        </div>
        <div className="md:col-span-3">
          <ErrorMessage error={save.error ?? removeCrest.error ?? archive.error} />
        </div>
        <div className="flex flex-wrap gap-2 md:col-span-3">
          <Button type="submit" disabled={save.isPending || !name.trim()}>
            {team ? 'Salvar' : 'Criar time'}
          </Button>
          {team?.crestPath ? (
            <Button variant="ghost" onClick={() => removeCrest.mutate()} disabled={removeCrest.isPending}>
              Tirar escudo
            </Button>
          ) : null}
          {team ? (
            <Button
              variant="ghost"
              onClick={() => archive.mutate()}
              disabled={archive.isPending}
              title={team.isArchived ? 'Volta a aparecer nas listas' : 'Some das listas; nada é apagado'}
            >
              {team.isArchived ? (
                <ArchiveRestore aria-hidden="true" className="size-4" />
              ) : (
                <Archive aria-hidden="true" className="size-4" />
              )}{' '}
              {team.isArchived ? 'Restaurar' : 'Arquivar'}
            </Button>
          ) : null}
        </div>
      </form>
      {team ? <TeamSquad team={team} /> : null}
    </Panel>
  );
}

/** Permanent squad of the team: players join in the register; captain and vice are chosen here. */
function TeamSquad({ team }: { team: Team }) {
  const queryClient = useQueryClient();
  const members = useTeamMembers();
  const squad = (members.data ?? []).filter((m) => m.teamId === team.id);
  const change = useMutation({
    meta: { success: 'saved' },
    mutationFn: (input: { member: TeamMember; position: PlayerPosition; role: RosterRole }) =>
      apiFetch<TeamMember[]>(`/api/teams/${team.id}/members/${input.member.id}`, {
        method: 'PUT',
        json: { position: input.position, role: input.role },
      }),
    onSuccess: (list) => queryClient.setQueryData(keys.teamMembers, list),
  });
  return (
    <section className="mt-6 flex flex-col gap-3" aria-label="Elenco do time">
      <h3 className="text-sm font-medium">
        <Hint label={`Elenco (${String(squad.length)})`}>
          Ligue o jogador ao time no cadastro do participante. Ao inscrever o time num campeonato, este elenco
          é copiado para ele; depois as mudanças seguem a janela de transferências.
        </Hint>
      </h3>
      <ErrorMessage error={change.error} />
      {squad.length === 0 ? (
        <p className="text-sm text-charcoal-400">Nenhum jogador ligado a este time.</p>
      ) : (
        <ul className="flex flex-col gap-2">
          {squad.map((member) => (
            <li
              key={member.id}
              className="grid items-center gap-2 rounded-lg bg-charcoal-900 p-2 sm:grid-cols-[1fr_10rem_10rem]"
            >
              <span className="flex items-center gap-2">
                <Avatar name={member.name} src={publicDataUrl(member.photoPath)} className="size-8" />
                {member.name}
              </span>
              <Select
                aria-label={`Posição de ${member.name}`}
                value={member.position}
                disabled={change.isPending}
                onChange={(e) =>
                  change.mutate({ member, position: e.target.value as PlayerPosition, role: member.role })
                }
              >
                {positions.map((p) => (
                  <option key={p} value={p}>
                    {positionLabels[p]}
                  </option>
                ))}
              </Select>
              <Select
                aria-label={`Função de ${member.name}`}
                value={member.role}
                disabled={change.isPending}
                onChange={(e) =>
                  change.mutate({ member, position: member.position, role: e.target.value as RosterRole })
                }
              >
                {roles.map((r) => (
                  <option key={r} value={r}>
                    {roleLabels[r]}
                  </option>
                ))}
              </Select>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

const rosterKey = (seasonId: string) => ['roster', seasonId] as const;

/**
 * D14: squads of a Clubs championship. Free before the freeze; afterwards they follow the transfer window and the
 * registration deadline decides who can play each match.
 */
export function RosterTab({ season }: { season: Season }) {
  const queryClient = useQueryClient();
  const teams = useTeams();
  const participants = useParticipants();
  const roster = useQuery({
    queryKey: rosterKey(season.id),
    queryFn: () => apiFetch<RosterEntry[]>(`/api/seasons/${season.id}/roster`),
  });
  const registered = season.divisions.flatMap((d) => d.registrations.map((r) => r.participantId));
  const seasonTeams = (teams.data ?? []).filter((t) => registered.includes(t.id));
  const [teamId, setTeamId] = useState('');
  const selected = seasonTeams.find((t) => t.id === teamId) ?? seasonTeams[0];
  const [playerId, setPlayerId] = useState('');
  const [position, setPosition] = useState<PlayerPosition>('Forward');
  const locked = season.status === 'Finished' || season.status === 'Archived';

  const set = (entries: RosterEntry[]) => queryClient.setQueryData(rosterKey(season.id), entries);
  const add = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<RosterEntry[]>(`/api/seasons/${season.id}/roster/${selected?.id ?? ''}`, {
        method: 'POST',
        json: { participantId: playerId, position },
      }),
    onSuccess: (entries) => {
      set(entries);
      setPlayerId('');
    },
  });
  const change = useMutation({
    meta: { success: 'saved' },
    mutationFn: (input: { entry: RosterEntry; position: PlayerPosition; role: RosterRole }) =>
      apiFetch<RosterEntry[]>(`/api/seasons/${season.id}/roster/entries/${input.entry.id}`, {
        method: 'PUT',
        json: { position: input.position, role: input.role },
      }),
    onSuccess: set,
  });
  const remove = useMutation({
    meta: { success: 'saved' },
    mutationFn: (entry: RosterEntry) =>
      apiFetch<RosterEntry[]>(`/api/seasons/${season.id}/roster/entries/${entry.id}`, { method: 'DELETE' }),
    onSuccess: set,
  });

  if (teams.isPending || roster.isPending || participants.isPending) return <Loading what="elencos" />;
  if (roster.isError) return <ErrorMessage error={roster.error} />;
  if (seasonTeams.length === 0 || !selected)
    return (
      <EmptyState
        title="Nenhum time inscrito"
        description="Inscreva os times na aba Inscrições e salve o campeonato."
      />
    );

  const entries = roster.data.filter((e) => e.teamId === selected.id);
  const activeEntries = entries.filter((e) => !e.leftAt);
  const busy = new Set(roster.data.filter((e) => !e.leftAt).map((e) => e.participantId));
  const free = (participants.data ?? []).filter(
    (p) => !busy.has(p.id) && !p.isArchived && (season.isDemo || !p.isDemo),
  );
  const rules = season.clubsRules;

  return (
    <div className="flex flex-col gap-4" data-testid="roster">
      <div className="flex flex-wrap items-end gap-3">
        <Field label="Time" htmlFor="roster-team" className="max-w-xs">
          <Select id="roster-team" value={selected.id} onChange={(e) => setTeamId(e.target.value)}>
            {seasonTeams.map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
          </Select>
        </Field>
        <p className="pb-2 text-sm text-charcoal-300">
          {activeEntries.length} no elenco
          {rules?.minRoster != null ? ` · mín. ${String(rules.minRoster)}` : ''}
          {rules?.maxRoster != null ? ` · máx. ${String(rules.maxRoster)}` : ''}
          {rules?.goalkeeperRequired ? ' · goleiro obrigatório' : ''}
        </p>
      </div>
      <ErrorMessage error={add.error ?? change.error ?? remove.error} />
      <div className="overflow-x-auto">
        <table className="w-full text-left text-sm">
          <thead className="text-xs uppercase tracking-wider text-charcoal-400">
            <tr>
              <th className="px-3 py-2">Jogador</th>
              <th className="px-3 py-2">Posição</th>
              <th className="px-3 py-2">Função</th>
              <th className="px-3 py-2">
                <Hint label="Entrada">Data em que entrou no elenco; vale para o prazo de inscrição.</Hint>
              </th>
              <th className="px-3 py-2">
                <span className="sr-only">Ações</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {entries.map((entry) => (
              <tr
                key={entry.id}
                className={`border-t border-charcoal-800 ${entry.leftAt ? 'opacity-60' : ''}`}
              >
                <td className="px-3 py-2">
                  <span className="flex items-center gap-2">
                    <Avatar name={entry.name} src={publicDataUrl(entry.photoPath)} className="size-7" />
                    {entry.name}
                    {entry.leftAt ? <Badge>saiu {formatDateTime(entry.leftAt)}</Badge> : null}
                  </span>
                </td>
                <td className="px-3 py-2">
                  <Select
                    aria-label={`Posição de ${entry.name}`}
                    disabled={locked || !!entry.leftAt || change.isPending}
                    value={entry.position}
                    onChange={(e) =>
                      change.mutate({ entry, position: e.target.value as PlayerPosition, role: entry.role })
                    }
                  >
                    {positions.map((p) => (
                      <option key={p} value={p}>
                        {positionLabels[p]}
                      </option>
                    ))}
                  </Select>
                </td>
                <td className="px-3 py-2">
                  <Select
                    aria-label={`Função de ${entry.name}`}
                    disabled={locked || !!entry.leftAt || change.isPending}
                    value={entry.role}
                    onChange={(e) =>
                      change.mutate({ entry, position: entry.position, role: e.target.value as RosterRole })
                    }
                  >
                    {roles.map((r) => (
                      <option key={r} value={r}>
                        {roleLabels[r]}
                      </option>
                    ))}
                  </Select>
                </td>
                <td className="px-3 py-2 text-charcoal-300">{formatDateTime(entry.joinedAt)}</td>
                <td className="px-3 py-2 text-right">
                  {!entry.leftAt && !locked ? (
                    <Button
                      variant="ghost"
                      aria-label={`Tirar ${entry.name} do elenco`}
                      title="Tira do elenco (fica no histórico)"
                      onClick={() => remove.mutate(entry)}
                      disabled={remove.isPending}
                    >
                      <Trash2 aria-hidden="true" className="size-4" />
                    </Button>
                  ) : null}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {!locked ? (
        <form
          className="flex flex-wrap items-end gap-3 rounded-lg bg-charcoal-900 p-3"
          noValidate
          onSubmit={(e) => {
            e.preventDefault();
            add.mutate();
          }}
        >
          <Field label="Jogador" htmlFor="roster-player" error={fieldError(add.error, 'participantId')}>
            <Select id="roster-player" value={playerId} onChange={(e) => setPlayerId(e.target.value)}>
              <option value="">— escolher —</option>
              {free.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.displayName}
                </option>
              ))}
            </Select>
          </Field>
          <Field label="Posição" htmlFor="roster-position">
            <Select
              id="roster-position"
              value={position}
              onChange={(e) => setPosition(e.target.value as PlayerPosition)}
            >
              {positions.map((p) => (
                <option key={p} value={p}>
                  {positionLabels[p]}
                </option>
              ))}
            </Select>
          </Field>
          <Button type="submit" disabled={!playerId || add.isPending}>
            <Plus aria-hidden="true" className="size-4" /> Adicionar ao elenco
          </Button>
        </form>
      ) : null}
      {season.status === 'InProgress' || season.status === 'Finished' ? (
        <Eligibility season={season} />
      ) : null}
    </div>
  );
}

/** D14/D16: who of each squad could play each match (registered by the deadline and still in the team). */
function Eligibility({ season }: { season: Season }) {
  const eligibility = useQuery({
    queryKey: ['roster-eligibility', season.id],
    queryFn: () => apiFetch<MatchEligibility[]>(`/api/seasons/${season.id}/roster/eligibility`),
  });
  const roster = useQuery({
    queryKey: rosterKey(season.id),
    queryFn: () => apiFetch<RosterEntry[]>(`/api/seasons/${season.id}/roster`),
  });
  if (eligibility.isPending || roster.isPending) return null;
  if (eligibility.isError) return <ErrorMessage error={eligibility.error} />;
  const names = new Map((roster.data ?? []).map((e) => [e.participantId, e.name]));
  const blocked = eligibility.data.filter((e) => e.notEligible.length > 0);
  return (
    <section className="rounded-lg border border-charcoal-700 p-3 text-sm" aria-label="Elegibilidade">
      <h3 className="mb-2 font-medium">
        <Hint label="Elegibilidade por partida">
          Quem entrou no elenco depois do prazo (antes da partida no evento longo, até o início no tiro curto)
          não joga aquela partida.
        </Hint>
      </h3>
      {blocked.length === 0 ? (
        <p className="text-charcoal-300">Todos os jogadores dos elencos podem jogar todas as partidas.</p>
      ) : (
        <ul className="flex flex-col gap-1 text-charcoal-200">
          {blocked.map((e) => (
            <li key={`${e.matchId}-${e.teamId}`}>
              Fora do prazo numa partida: {e.notEligible.map((id) => names.get(id) ?? '?').join(', ')}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

/** D14: the player's teams, championship by championship. */
export function TeamHistoryList({ participantId }: { participantId: string }) {
  const history = useQuery({
    queryKey: ['team-history', participantId],
    queryFn: () => apiFetch<TeamHistory[]>(`/api/participants/${participantId}/teams`),
  });
  if (!history.data || history.data.length === 0) return null;
  return (
    <Card className="mt-6 flex flex-col gap-2 p-3">
      <h3 className="text-sm font-medium">Times em Clubs</h3>
      <ul className="flex flex-col gap-1 text-sm text-charcoal-200">
        {history.data.map((h) => (
          <li key={`${h.seasonId}-${h.teamId}-${h.joinedAt}`}>
            {h.team} · {h.season}
            {h.role !== 'Player' ? ` · ${roleLabels[h.role]}` : ''}
            {h.leftAt ? ` · saiu em ${formatDateTime(h.leftAt)}` : ''}
          </li>
        ))}
      </ul>
    </Card>
  );
}
