import { createContext, useContext, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Archive,
  ArchiveRestore,
  ArrowDown,
  ArrowUp,
  Copy,
  Lock,
  Plus,
  Save,
  ShieldCheck,
  Trash2,
} from 'lucide-react';
import {
  type SuccessKey,
  clubAllocationLabels,
  formatLabels,
  platformPolicyLabels,
  tieBreakerLabels,
  competitionCategoryLabels,
  modalityLabels,
} from '@griffy/contracts';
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
  TextArea,
  TextInput,
} from '@griffy/ui';
import { apiFetch, fieldError } from '../api';
import { ErrorMessage, Loading, Panel } from '../components';
import type { AdminPage } from '../navigation';
import { RosterTab } from './teams';
import {
  useClubs,
  useGameVersions,
  useParticipants,
  usePlatforms,
  useSeasons,
  useTeams,
  useTemplates,
  useUltimateTeams,
} from '../queries';
import {
  formatStars,
  seasonStatusLabels,
  starOptions,
  type ClubAllocationMode,
  type CompetitionFormat,
  type Division,
  type CompetitionCategory,
  type DivisionConfig,
  type Modality,
  type SquadRules,
  type ClubsRules,
  type EventType,
  type ScheduleSettings,
  defaultClubsRules,
  defaultSchedule,
  eventTypeLabels,
  type PlatformMerge,
  type PlatformPolicy,
  type Registration,
  type ScoringRules,
  type Season,
  type SeasonPreview,
  type TieBreaker,
} from '../types';

const allTieBreakers: TieBreaker[] = [
  'Points',
  'GoalDifference',
  'GoalsFor',
  'HeadToHead',
  'Wins',
  'PlayoffMatch',
];
const seasonKey = (id: string) => ['season', id] as const;
const previewKey = (id: string) => ['season-preview', id] as const;

export function SeasonsPage({ page }: { page: AdminPage }) {
  const seasons = useSeasons();
  const [selected, setSelected] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const [showArchived, setShowArchived] = useState(false);
  const [modalityFilter, setModalityFilter] = useState<Modality | ''>('');
  const modalitiesInUse = [...new Set((seasons.data ?? []).map((s) => s.modality))];
  const visible = (seasons.data ?? []).filter(
    (s) => (showArchived || !s.isArchived) && (!modalityFilter || s.modality === modalityFilter),
  );
  const archivedCount = (seasons.data ?? []).filter((s) => s.isArchived).length;
  const selectedSummary = seasons.data?.find((s) => s.id === selected);

  return (
    <>
      <PageHeader
        eyebrow="Administração"
        title={page.label}
        description={page.description}
        actions={
          <Button
            onClick={() => {
              setCreating(true);
              setSelected(null);
            }}
          >
            <Plus aria-hidden="true" className="size-4" /> Novo campeonato
          </Button>
        }
      />
      {creating ? (
        <div className="mb-6">
          <NewSeason
            onClose={() => setCreating(false)}
            onCreated={(id) => {
              setCreating(false);
              setSelected(id);
            }}
          />
        </div>
      ) : null}
      {seasons.isPending ? <Loading what="campeonatos" /> : null}
      {seasons.isError ? <ErrorMessage error={seasons.error} /> : null}
      {seasons.data && seasons.data.length === 0 && !creating ? (
        <EmptyState
          icon={page.icon}
          title={page.emptyTitle}
          description="Crie o primeiro campeonato do zero ou a partir de um modelo."
        />
      ) : null}
      <div className="mb-3 flex flex-wrap items-end gap-4">
        {modalitiesInUse.length > 1 ? (
          <Field label="Modalidade" htmlFor="seasons-modality">
            <Select
              id="seasons-modality"
              value={modalityFilter}
              onChange={(e) => setModalityFilter(e.target.value as Modality | '')}
            >
              <option value="">Todas</option>
              {modalitiesInUse.map((m) => (
                <option key={m} value={m}>
                  {modalityLabels[m]}
                </option>
              ))}
            </Select>
          </Field>
        ) : null}
        {archivedCount > 0 ? (
          <Checkbox
            id="show-archived"
            label={`Mostrar arquivados (${String(archivedCount)})`}
            checked={showArchived}
            onChange={(e) => setShowArchived(e.target.checked)}
          />
        ) : null}
      </div>
      {visible.length > 0 ? (
        <div className="mb-6 flex flex-wrap gap-2" role="list" aria-label="Campeonatos">
          {visible.map((s) => (
            <button
              key={s.id}
              type="button"
              role="listitem"
              onClick={() => {
                setSelected(s.id);
                setCreating(false);
              }}
              className={`rounded-lg border px-4 py-2 text-left text-sm transition-colors ${
                selected === s.id
                  ? 'border-gold-500 bg-charcoal-800'
                  : 'border-charcoal-700 bg-charcoal-850 hover:border-charcoal-600'
              }`}
            >
              <span className="block font-semibold">
                {s.name} · {s.edition}
              </span>
              <span className="block text-xs text-charcoal-400">
                {s.gameVersionName}
                {s.modality !== 'RealClubs' ? ` · ${modalityLabels[s.modality]}` : ''} ·{' '}
                {seasonStatusLabels[s.status]} · {s.registrations} inscritos
                {s.isDemo ? ' · demonstração' : ''}
                {s.isArchived ? ' · arquivado' : ''}
              </span>
            </button>
          ))}
        </div>
      ) : null}
      {selected ? (
        <SeasonEditor key={selected} id={selected} archived={selectedSummary?.isArchived ?? false} />
      ) : null}
    </>
  );
}

function NewSeason({ onClose, onCreated }: { onClose: () => void; onCreated: (id: string) => void }) {
  const queryClient = useQueryClient();
  const versions = useGameVersions();
  const templates = useTemplates();
  const [name, setName] = useState('Griffy Champions League');
  const [edition, setEdition] = useState('');
  const [versionId, setVersionId] = useState('');
  const [templateId, setTemplateId] = useState('');
  const [modality, setModality] = useState<Modality>('RealClubs');
  const selectedVersion = versionId || versions.data?.[0]?.id || '';

  const create = useMutation({
    meta: { success: 'created' },
    mutationFn: () =>
      templateId
        ? apiFetch<Season>('/api/competition-templates/create-season', {
            method: 'POST',
            json: { templateId, name, edition, gameVersionId: selectedVersion },
          })
        : apiFetch<Season>('/api/seasons', {
            method: 'POST',
            json: { name, edition, gameVersionId: selectedVersion, isDemo: false, modality },
          }),
    onSuccess: async (season) => {
      await queryClient.invalidateQueries({ queryKey: ['seasons'] });
      onCreated(season.id);
    },
  });

  return (
    <Panel title="Novo campeonato" onClose={onClose}>
      <form
        className="grid gap-4 md:grid-cols-2"
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          create.mutate();
        }}
      >
        <Field label="Nome" htmlFor="ns-name" error={fieldError(create.error, 'name')}>
          <TextInput id="ns-name" value={name} onChange={(e) => setName(e.target.value)} />
        </Field>
        <Field
          label="Edição"
          htmlFor="ns-edition"
          hint="Ex.: Temporada 1"
          error={fieldError(create.error, 'edition')}
        >
          <TextInput id="ns-edition" value={edition} onChange={(e) => setEdition(e.target.value)} />
        </Field>
        <Field label="Versão do jogo" htmlFor="ns-version" error={fieldError(create.error, 'gameVersionId')}>
          <Select id="ns-version" value={selectedVersion} onChange={(e) => setVersionId(e.target.value)}>
            {versions.data?.map((v) => (
              <option key={v.id} value={v.id}>
                {v.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field
          label={
            <Hint label="Modalidade">
              Clubes reais: cada jogador recebe um clube do catálogo. Ultimate Team: cada jogador usa o
              próprio time do UT, sem sorteio de clubes. Clubs: times com elenco competem entre si.
            </Hint>
          }
          htmlFor="ns-modality"
          hint={templateId ? 'Vem do modelo escolhido.' : undefined}
        >
          <ModalitySelect id="ns-modality" value={modality} disabled={!!templateId} onChange={setModality} />
        </Field>
        <Field
          label="Começar de"
          htmlFor="ns-template"
          hint="Modelos trazem regras e divisões, nunca resultados."
        >
          <Select id="ns-template" value={templateId} onChange={(e) => setTemplateId(e.target.value)}>
            <option value="">Padrão da 1ª edição (grupos + mata-mata)</option>
            {templates.data
              ?.filter((t) => !t.isArchived)
              .map((t) => (
                <option key={t.id} value={t.id}>
                  Modelo: {t.name}
                </option>
              ))}
          </Select>
        </Field>
        <div className="md:col-span-2">
          <ErrorMessage error={create.error} />
        </div>
        <div className="md:col-span-2">
          <Button type="submit" disabled={create.isPending}>
            Criar rascunho
          </Button>
        </div>
      </form>
    </Panel>
  );
}

type EditorTab = 'config' | 'registrations' | 'roster' | 'validation' | 'templates';

type DivisionDraft = { id: string | null; name: string; config: DivisionConfig };

/** Everything editable in the season, kept across tabs until "Salvar campeonato". */
interface SeasonDraft {
  form: {
    name: string;
    edition: string;
    gameVersionId: string;
    description: string;
    startDate: string;
    endDate: string;
    isDemo: boolean;
    category: CompetitionCategory;
    modality: Modality;
    squadRules: SquadRules | null;
    eventType: EventType;
    schedule: ScheduleSettings;
    clubsRules: ClubsRules | null;
    keepActiveUntilFinished: boolean;
  };
  rules: ScoringRules;
  divisions: DivisionDraft[];
  registrations: Record<string, Record<string, Registration>>;
  merges: Record<string, PlatformMerge[]>;
}

function toDraft(season: Season): SeasonDraft {
  return {
    form: {
      name: season.name,
      edition: season.edition,
      gameVersionId: season.gameVersionId,
      description: season.description ?? '',
      startDate: season.startDate ?? '',
      endDate: season.endDate ?? '',
      isDemo: season.isDemo,
      category: season.category,
      modality: season.modality,
      squadRules: season.squadRules,
      eventType: season.eventType,
      schedule: season.schedule,
      clubsRules: season.clubsRules,
      keepActiveUntilFinished: season.keepActiveUntilFinished,
    },
    rules: season.rules,
    divisions: season.divisions.map((d) => ({ id: d.id, name: d.name, config: d.config })),
    registrations: Object.fromEntries(
      season.divisions.map((d) => [
        d.id,
        Object.fromEntries(d.registrations.map((r) => [r.participantId, r])),
      ]),
    ),
    merges: Object.fromEntries(season.divisions.map((d) => [d.id, d.platformMerges])),
  };
}

type Updater<T> = T | ((current: T) => T);
const apply = <T,>(value: Updater<T>, current: T): T =>
  typeof value === 'function' ? (value as (c: T) => T)(current) : value;

interface DraftContextValue {
  draft: SeasonDraft;
  update: (change: (draft: SeasonDraft) => SeasonDraft) => void;
  error: unknown;
  dirty: boolean;
}

const DraftContext = createContext<DraftContextValue | null>(null);

function useDraft(): DraftContextValue {
  const value = useContext(DraftContext);
  if (!value) throw new Error('useDraft outside SeasonEditor');
  return value;
}

function SeasonEditor({ id, archived }: { id: string; archived: boolean }) {
  const season = useQuery({ queryKey: seasonKey(id), queryFn: () => apiFetch<Season>(`/api/seasons/${id}`) });
  if (season.isPending) return <Loading what="campeonato" />;
  if (season.isError) return <ErrorMessage error={season.error} />;
  return <SeasonDraftEditor key={season.data.id} season={season.data} archived={archived} />;
}

function SeasonDraftEditor({ season: s, archived }: { season: Season; archived: boolean }) {
  const queryClient = useQueryClient();
  // Soft delete: any championship can be archived (hidden everywhere, numbers included), never erased.
  const archive = useMutation({
    meta: { success: archived ? 'restored' : 'archived' },
    mutationFn: () =>
      apiFetch<Season>(`/api/seasons/${s.id}/${archived ? 'restore' : 'archive'}`, { method: 'POST' }),
    onSuccess: () => {
      setConfirmArchive(false);
      return queryClient.invalidateQueries({ queryKey: ['seasons'] });
    },
  });
  const started = s.status !== 'Draft' && s.status !== 'Registration';
  const [confirmArchive, setConfirmArchive] = useState(false);
  const [tab, setTab] = useState<EditorTab>('config');
  const [draft, setDraft] = useState<SeasonDraft>(() => toDraft(s));
  const dirty = JSON.stringify(draft) !== JSON.stringify(toDraft(s));

  // Saves the whole draft (configuration, registrations, platform exceptions) in one go.
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: async () => {
      let updated = await apiFetch<Season>(`/api/seasons/${s.id}`, {
        method: 'PUT',
        json: {
          ...draft.form,
          description: draft.form.description || null,
          startDate: draft.form.startDate || null,
          endDate: draft.form.endDate || null,
          rules: draft.rules,
          divisions: draft.divisions,
        },
      });
      for (const division of updated.divisions) {
        const rows = draft.registrations[division.id];
        if (rows && JSON.stringify(Object.values(rows)) !== JSON.stringify(division.registrations)) {
          updated = await apiFetch<Season>(`/api/seasons/${s.id}/divisions/${division.id}/registrations`, {
            method: 'PUT',
            json: Object.values(rows),
          });
        }
        const merges = draft.merges[division.id];
        if (merges && JSON.stringify(merges) !== JSON.stringify(division.platformMerges)) {
          updated = await apiFetch<Season>(`/api/seasons/${s.id}/divisions/${division.id}/platform-merges`, {
            method: 'PUT',
            json: merges,
          });
        }
      }
      return updated;
    },
    onSuccess: async (updated) => {
      queryClient.setQueryData(seasonKey(s.id), updated);
      setDraft(toDraft(updated));
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['seasons'] }),
        queryClient.invalidateQueries({ queryKey: previewKey(s.id) }),
      ]);
    },
  });

  const editable = s.status === 'Draft' || s.status === 'Registration';
  const context: DraftContextValue = {
    draft,
    update: (change) => setDraft(change),
    error: save.error,
    dirty,
  };

  return (
    <DraftContext.Provider value={context}>
      <Card className="flex flex-col gap-2">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <h2 className="font-display text-xl font-semibold">
              {s.name} · {s.edition}
            </h2>
            <p className="text-sm text-charcoal-300">{seasonStatusLabels[s.status]}</p>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            {s.frozenConfigHash ? (
              <Badge className="gap-1">
                <Lock aria-hidden="true" className="size-3" /> Regras congeladas ·{' '}
                {s.frozenConfigHash.slice(0, 12)}
              </Badge>
            ) : null}
            {editable && dirty ? (
              <>
                <Badge className="border-warning text-warning">Alterações não salvas</Badge>
                <Button variant="ghost" onClick={() => setDraft(toDraft(s))} disabled={save.isPending}>
                  Descartar
                </Button>
              </>
            ) : null}
            <Button
              variant="ghost"
              onClick={() => (!archived && started ? setConfirmArchive(true) : archive.mutate())}
              disabled={archive.isPending}
              title={
                archived
                  ? 'Volta às listas, ao site e a todas as estatísticas'
                  : 'Some das listas, do site e das estatísticas; nada é apagado'
              }
            >
              {archived ? (
                <ArchiveRestore aria-hidden="true" className="size-4" />
              ) : (
                <Archive aria-hidden="true" className="size-4" />
              )}{' '}
              {archived ? 'Restaurar' : 'Arquivar'}
            </Button>
            {editable ? (
              <Button onClick={() => save.mutate()} disabled={!dirty || save.isPending}>
                <Save aria-hidden="true" className="size-4" />{' '}
                {save.isPending ? 'Salvando…' : 'Salvar campeonato'}
              </Button>
            ) : null}
          </div>
        </div>
        <ErrorMessage error={save.error ?? archive.error} />
        {confirmArchive ? (
          <div
            role="alert"
            className="flex flex-wrap items-center gap-3 rounded-lg border border-warning/50 bg-warning/10 px-3 py-2 text-sm text-warning"
          >
            <span className="flex-1">
              Este campeonato já tem jogos. Arquivar tira os números dele das estatísticas, rivalidades, Hall
              da Fama e perfis. Nada é apagado: restaurar traz tudo de volta.
            </span>
            <Button variant="ghost" onClick={() => setConfirmArchive(false)}>
              Cancelar
            </Button>
            <Button onClick={() => archive.mutate()} disabled={archive.isPending}>
              Arquivar mesmo assim
            </Button>
          </div>
        ) : null}
        {archived ? (
          <p className="rounded-lg border border-warning/50 bg-warning/10 px-3 py-2 text-sm text-warning">
            Arquivado: fica fora das listas, do site e de todas as estatísticas. Restaure para voltar.
          </p>
        ) : null}
        <Tabs
          label="Seções do campeonato"
          active={tab}
          onChange={setTab}
          tabs={[
            { id: 'config', label: 'Configuração' },
            { id: 'registrations', label: 'Inscrições' },
            ...(s.modality === 'Clubs' ? [{ id: 'roster' as const, label: 'Elencos' }] : []),
            { id: 'validation', label: 'Validação e status' },
            { id: 'templates', label: 'Modelos e clonagem' },
          ]}
        />
        {!editable ? (
          <p className="mb-2 rounded-lg border border-gold-700/60 bg-charcoal-900 px-3 py-2 text-sm text-gold-300">
            Campeonato congelado: regras, divisões e inscrições não podem mais ser alteradas.
          </p>
        ) : null}
        {tab === 'config' ? <ConfigTab editable={editable} /> : null}
        {tab === 'registrations' ? <RegistrationsTab season={s} editable={editable} /> : null}
        {tab === 'roster' && s.modality === 'Clubs' ? <RosterTab season={s} /> : null}
        {tab === 'validation' ? <ValidationTab season={s} editable={editable} /> : null}
        {tab === 'templates' ? <TemplatesTab season={s} /> : null}
      </Card>
    </DraftContext.Provider>
  );
}

function useSeasonMutation<T>(
  season: Season,
  fn: (input: T) => Promise<Season>,
  success: SuccessKey = 'saved',
) {
  const queryClient = useQueryClient();
  return useMutation({
    meta: { success },
    mutationFn: fn,
    onSuccess: async (updated) => {
      queryClient.setQueryData(seasonKey(season.id), updated);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['seasons'] }),
        queryClient.invalidateQueries({ queryKey: previewKey(season.id) }),
      ]);
    },
  });
}

// ---------------------------------------------------------------- Configuration

function ConfigTab({ editable }: { editable: boolean }) {
  const versions = useGameVersions();
  const { draft, update, error } = useDraft();
  const form = draft.form;
  const rules = draft.rules;
  const divisions = draft.divisions;
  const setForm = (value: SeasonDraft['form']) => update((d) => ({ ...d, form: value }));
  const setRules = (value: Updater<ScoringRules>) => update((d) => ({ ...d, rules: apply(value, d.rules) }));
  const setDivisions = (value: Updater<DivisionDraft[]>) =>
    update((d) => ({ ...d, divisions: apply(value, d.divisions) }));
  const save = { error };
  const moveTieBreaker = (index: number, delta: number) =>
    setRules((r) => {
      const list = [...r.tieBreakers];
      const target = index + delta;
      if (target < 1 || target >= list.length) return r;
      [list[index], list[target]] = [list[target] as TieBreaker, list[index] as TieBreaker];
      return { ...r, tieBreakers: list };
    });

  const unused = allTieBreakers.filter((t) => !rules.tieBreakers.includes(t));

  return (
    <div className="flex flex-col gap-6">
      <fieldset disabled={!editable} className="grid gap-4 md:grid-cols-3">
        <Field label="Nome" htmlFor="s-name" error={fieldError(save.error, 'name')}>
          <TextInput
            id="s-name"
            value={form.name}
            onChange={(e) => setForm({ ...form, name: e.target.value })}
          />
        </Field>
        <Field label="Edição" htmlFor="s-edition" error={fieldError(save.error, 'edition')}>
          <TextInput
            id="s-edition"
            value={form.edition}
            onChange={(e) => setForm({ ...form, edition: e.target.value })}
          />
        </Field>
        <Field label="Versão do jogo" htmlFor="s-version" error={fieldError(save.error, 'gameVersionId')}>
          <Select
            id="s-version"
            value={form.gameVersionId}
            onChange={(e) => setForm({ ...form, gameVersionId: e.target.value })}
          >
            {versions.data?.map((v) => (
              <option key={v.id} value={v.id}>
                {v.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Início" htmlFor="s-start">
          <TextInput
            id="s-start"
            type="date"
            value={form.startDate}
            onChange={(e) => setForm({ ...form, startDate: e.target.value })}
          />
        </Field>
        <Field label="Fim" htmlFor="s-end" error={fieldError(save.error, 'endDate')}>
          <TextInput
            id="s-end"
            type="date"
            value={form.endDate}
            onChange={(e) => setForm({ ...form, endDate: e.target.value })}
          />
        </Field>
        <Field
          label={
            <Hint label="Categoria">
              Principal e copa dão título (com o peso de cada divisão). Amistoso não dá título nem entra na
              carreira.
            </Hint>
          }
          htmlFor="s-category"
        >
          <Select
            id="s-category"
            value={form.category}
            onChange={(e) => setForm({ ...form, category: e.target.value as CompetitionCategory })}
          >
            {(['Main', 'Cup', 'Friendly'] as const).map((c) => (
              <option key={c} value={c}>
                {competitionCategoryLabels[c]}
              </option>
            ))}
          </Select>
        </Field>
        <Field
          label={
            <Hint label="Modalidade">
              Clubes reais: clubes do catálogo (sorteio ou organização). Ultimate Team: cada jogador usa o
              próprio time do UT; o sorteio define só grupos e confrontos. Clubs: times cadastrados em Times,
              com elenco montado na aba Elencos.
            </Hint>
          }
          htmlFor="s-modality"
          error={fieldError(save.error, 'modality')}
        >
          <ModalitySelect
            id="s-modality"
            value={form.modality}
            onChange={(modality) =>
              setForm({
                ...form,
                modality,
                squadRules: modality === 'UltimateTeam' ? form.squadRules : null,
                clubsRules: modality === 'Clubs' ? (form.clubsRules ?? defaultClubsRules) : null,
              })
            }
          />
        </Field>
        <Field
          label={
            <Hint label="Tipo de evento">
              Evento longo: partidas ao longo de dias, com prazo por rodada. Tiro curto: tudo num dia, com
              grade automática de horários no Calendário.
            </Hint>
          }
          htmlFor="s-event"
          error={fieldError(save.error, 'eventType')}
        >
          <Select
            id="s-event"
            value={form.eventType}
            onChange={(e) => setForm({ ...form, eventType: e.target.value as EventType })}
          >
            {(['MultiDay', 'ShortTournament'] as const).map((t) => (
              <option key={t} value={t}>
                {eventTypeLabels[t]}
              </option>
            ))}
          </Select>
        </Field>
        <div className="flex items-end pb-2">
          <Checkbox
            id="s-demo"
            label="Campeonato de demonstração (nunca publicado)"
            checked={form.isDemo}
            onChange={(e) => setForm({ ...form, isDemo: e.target.checked })}
          />
        </div>
        <div className="md:col-span-3">
          <Checkbox
            id="s-keep-active"
            label="Eliminado continua preso a este campeonato até o fim (padrão: eliminado já pode jogar outra competição da mesma modalidade)"
            checked={form.keepActiveUntilFinished}
            onChange={(e) => setForm({ ...form, keepActiveUntilFinished: e.target.checked })}
          />
        </div>
        <Field label="Descrição" htmlFor="s-desc" className="md:col-span-3">
          <TextArea
            id="s-desc"
            value={form.description}
            onChange={(e) => setForm({ ...form, description: e.target.value })}
          />
        </Field>
      </fieldset>

      <ScheduleForm
        editable={editable}
        value={form.schedule}
        eventType={form.eventType}
        clubs={form.modality === 'Clubs'}
        error={save.error}
        onChange={(schedule) => setForm({ ...form, schedule })}
      />

      {form.modality === 'Clubs' ? (
        <ClubsRulesForm
          editable={editable}
          value={form.clubsRules ?? defaultClubsRules}
          error={save.error}
          onChange={(clubsRules) => setForm({ ...form, clubsRules })}
        />
      ) : null}

      {form.modality === 'UltimateTeam' ? (
        <SquadRulesForm
          editable={editable}
          value={form.squadRules}
          error={save.error}
          onChange={(squadRules) => setForm({ ...form, squadRules })}
        />
      ) : null}

      <fieldset
        disabled={!editable}
        className="grid gap-4 rounded-lg border border-charcoal-700 p-4 lg:grid-cols-2"
      >
        <legend className="px-1 font-display font-semibold">Regras do motor</legend>
        <div className="grid grid-cols-3 gap-3">
          {(
            [
              ['pointsWin', 'Vitória'],
              ['pointsDraw', 'Empate'],
              ['pointsLoss', 'Derrota'],
            ] as const
          ).map(([key, label]) => (
            <Field key={key} label={label} htmlFor={`r-${key}`} error={fieldError(save.error, key)}>
              <TextInput
                id={`r-${key}`}
                inputMode="numeric"
                value={rules[key]}
                onChange={(e) => setRules({ ...rules, [key]: Number(e.target.value) || 0 })}
              />
            </Field>
          ))}
          <Field
            label={
              <Hint label="Gols WO (venc.)">
                Placar dado ao vencedor quando o adversário não comparece (WO). Padrão do regulamento: 1×0.
              </Hint>
            }
            htmlFor="r-wo-w"
            error={fieldError(save.error, 'walkover')}
          >
            <TextInput
              id="r-wo-w"
              inputMode="numeric"
              value={rules.walkoverWinnerGoals}
              onChange={(e) => setRules({ ...rules, walkoverWinnerGoals: Number(e.target.value) || 0 })}
            />
          </Field>
          <Field
            label={<Hint label="Gols WO (perd.)">Gols do lado que não compareceu. Normalmente 0.</Hint>}
            htmlFor="r-wo-l"
          >
            <TextInput
              id="r-wo-l"
              inputMode="numeric"
              value={rules.walkoverLoserGoals}
              onChange={(e) => setRules({ ...rules, walkoverLoserGoals: Number(e.target.value) || 0 })}
            />
          </Field>
        </div>
        <div>
          <p className="mb-2 text-sm font-medium">Critérios de desempate (nesta ordem)</p>
          <ol className="flex flex-col gap-1">
            {rules.tieBreakers.map((criterion, index) => (
              <li
                key={criterion}
                className="flex items-center justify-between rounded-lg bg-charcoal-900 px-3 py-1.5 text-sm"
              >
                <span>
                  {index + 1}. {tieBreakerLabels[criterion]}
                </span>
                {index > 0 ? (
                  <span className="flex gap-1">
                    <Button
                      variant="ghost"
                      className="px-1.5"
                      aria-label={`Subir ${tieBreakerLabels[criterion]}`}
                      onClick={() => moveTieBreaker(index, -1)}
                    >
                      <ArrowUp aria-hidden="true" className="size-4" />
                    </Button>
                    <Button
                      variant="ghost"
                      className="px-1.5"
                      aria-label={`Descer ${tieBreakerLabels[criterion]}`}
                      onClick={() => moveTieBreaker(index, 1)}
                    >
                      <ArrowDown aria-hidden="true" className="size-4" />
                    </Button>
                    <Button
                      variant="ghost"
                      className="px-1.5"
                      aria-label={`Remover ${tieBreakerLabels[criterion]}`}
                      onClick={() =>
                        setRules({ ...rules, tieBreakers: rules.tieBreakers.filter((t) => t !== criterion) })
                      }
                    >
                      <Trash2 aria-hidden="true" className="size-4" />
                    </Button>
                  </span>
                ) : null}
              </li>
            ))}
          </ol>
          {unused.length > 0 ? (
            <div className="mt-2 flex flex-wrap gap-1">
              {unused.map((criterion) => (
                <Button
                  key={criterion}
                  variant="outline"
                  className="px-2 py-1 text-xs"
                  onClick={() => setRules({ ...rules, tieBreakers: [...rules.tieBreakers, criterion] })}
                >
                  + {tieBreakerLabels[criterion]}
                </Button>
              ))}
            </div>
          ) : null}
          {fieldError(save.error, 'tieBreakers') ? (
            <p role="alert" className="mt-1 text-xs text-danger">
              {fieldError(save.error, 'tieBreakers')}
            </p>
          ) : null}
          <p className="mt-2 text-xs text-charcoal-400">
            Confronto direto com 3+ empatados usa mini-tabela só entre eles. Partida de desempate só pode ser
            o último critério.
          </p>
        </div>
      </fieldset>

      {divisions.map((division, index) => (
        <DivisionForm
          key={division.id ?? `new-${index}`}
          index={index}
          editable={editable}
          division={division}
          gameVersionId={form.gameVersionId}
          catalogClubs={form.modality === 'RealClubs'}
          error={save.error}
          canRemove={divisions.length > 1}
          onChange={(change) =>
            setDivisions((list) => list.map((d, i) => (i === index ? { ...d, ...change } : d)))
          }
          onRemove={() => setDivisions((list) => list.filter((_, i) => i !== index))}
        />
      ))}

      {editable ? (
        <div className="flex flex-wrap gap-2">
          <Button
            variant="outline"
            onClick={() =>
              setDivisions((list) => [
                ...list,
                {
                  id: null,
                  name: `Divisão ${list.length + 1}`,
                  config: { ...(list[0]?.config as DivisionConfig) },
                },
              ])
            }
          >
            <Plus aria-hidden="true" className="size-4" /> Adicionar divisão
          </Button>
        </div>
      ) : null}
    </div>
  );
}

/** D12: the three modalities (Clubs since M4, with teams and squads). */
function ModalitySelect({
  id,
  value,
  disabled,
  onChange,
}: {
  id: string;
  value: Modality;
  disabled?: boolean;
  onChange: (value: Modality) => void;
}) {
  return (
    <Select id={id} value={value} disabled={disabled} onChange={(e) => onChange(e.target.value as Modality)}>
      <option value="RealClubs">{modalityLabels.RealClubs}</option>
      <option value="UltimateTeam">{modalityLabels.UltimateTeam}</option>
      <option value="Clubs">{modalityLabels.Clubs}</option>
    </Select>
  );
}

const numberOrNull = (text: string) => (text.trim() ? Number(text) : null);

/** D16: tolerance before a pending walkover, grid limits and the squad registration deadline. */
function ScheduleForm({
  editable,
  value,
  eventType,
  clubs,
  error,
  onChange,
}: {
  editable: boolean;
  value: ScheduleSettings;
  eventType: EventType;
  clubs: boolean;
  error: unknown;
  onChange: (value: ScheduleSettings) => void;
}) {
  const set = (key: Exclude<keyof ScheduleSettings, 'competitorResults'>, text: string) =>
    onChange({ ...value, [key]: text.trim() ? Number(text) || 0 : defaultSchedule[key] });
  const errorOf = (key: string) => fieldError(error, `schedule.${key}`);
  return (
    <fieldset
      disabled={!editable}
      className="grid gap-4 rounded-lg border border-charcoal-700 p-4 md:grid-cols-4"
      data-testid="schedule-settings"
    >
      <legend className="px-1 font-display font-semibold">
        <Hint label="Horários e WO">
          Cada partida pode ter horário marcado. Passada a tolerância sem resultado, ela fica com WO pendente
          e a organização confirma em um clique.
        </Hint>
      </legend>
      <Field
        label={
          <Hint label="Tolerância (min)">
            Minutos depois do horário marcado até a partida poder virar WO. Padrão: 5.
          </Hint>
        }
        htmlFor="sc-tolerance"
        error={errorOf('toleranceMinutes')}
      >
        <TextInput
          id="sc-tolerance"
          inputMode="numeric"
          value={value.toleranceMinutes}
          onChange={(e) => set('toleranceMinutes', e.target.value)}
        />
      </Field>
      <Field
        label={
          <Hint label="Intervalo entre partidas (min)">
            Do início de uma partida ao início da próxima, com o jogo incluído. Usado na grade do tiro curto e
            no calendário. Padrão: 20.
          </Hint>
        }
        htmlFor="sc-match"
        error={errorOf('matchMinutes')}
      >
        <TextInput
          id="sc-match"
          inputMode="numeric"
          value={value.matchMinutes}
          onChange={(e) => set('matchMinutes', e.target.value)}
        />
      </Field>
      <div className="flex items-end gap-1 pb-2">
        <Checkbox
          id="sc-checkin"
          label="Check-in pelo link"
          checked={value.checkInMinutes > 0}
          onChange={(e) => onChange({ ...value, checkInMinutes: e.target.checked ? 60 : 0 })}
        />
        <Hint label="">
          Abre 60 min antes do horário pelo link do capitão ou do participante e fecha no horário mais a
          tolerância.
        </Hint>
      </div>
      <div className="flex items-end gap-1 pb-2">
        <Checkbox
          id="sc-results"
          label="Resultado pelo link"
          checked={value.competitorResults}
          onChange={(e) => onChange({ ...value, competitorResults: e.target.checked })}
        />
        <Hint label="">
          Capitães (Clubs) ou participantes enviam placar e print pelo próprio link. Placar igual dos dois
          lados vale na hora; divergência fica na fila para você decidir.
        </Hint>
      </div>
      {clubs && eventType === 'MultiDay' ? (
        <Field
          label={
            <Hint label="Prazo de inscrição (h)">
              Clubs: o jogador precisa estar no elenco até estas horas antes da partida. No tiro curto o prazo
              é o início do evento.
            </Hint>
          }
          htmlFor="sc-deadline"
          error={errorOf('rosterDeadlineHours')}
        >
          <TextInput
            id="sc-deadline"
            inputMode="numeric"
            value={value.rosterDeadlineHours}
            onChange={(e) => set('rosterDeadlineHours', e.target.value)}
          />
        </Field>
      ) : null}
    </fieldset>
  );
}

/** D14: squad parameters of a Clubs championship; empty limits mean no limit. */
function ClubsRulesForm({
  editable,
  value,
  error,
  onChange,
}: {
  editable: boolean;
  value: ClubsRules;
  error: unknown;
  onChange: (value: ClubsRules) => void;
}) {
  const set = (change: Partial<ClubsRules>) => onChange({ ...value, ...change });
  const errorOf = (key: string) => fieldError(error, `clubsRules.${key}`) ?? fieldError(error, 'clubsRules');
  return (
    <fieldset
      disabled={!editable}
      className="grid gap-4 rounded-lg border border-charcoal-700 p-4 md:grid-cols-3"
      data-testid="clubs-rules"
    >
      <legend className="px-1 font-display font-semibold">
        <Hint label="Elencos (Clubs)">
          Vazio = sem limite. O congelamento exige capitão em cada time e respeita mínimo, máximo e goleiro.
        </Hint>
      </legend>
      <Field label="Mínimo em campo" htmlFor="cr-field" error={errorOf('minOnField')}>
        <TextInput
          id="cr-field"
          inputMode="numeric"
          placeholder="Ex.: 5"
          value={value.minOnField ?? ''}
          onChange={(e) => set({ minOnField: numberOrNull(e.target.value) })}
        />
      </Field>
      <Field label="Elenco mínimo" htmlFor="cr-min" error={errorOf('minRoster')}>
        <TextInput
          id="cr-min"
          inputMode="numeric"
          value={value.minRoster ?? ''}
          onChange={(e) => set({ minRoster: numberOrNull(e.target.value) })}
        />
      </Field>
      <Field label="Elenco máximo" htmlFor="cr-max" error={errorOf('maxRoster')}>
        <TextInput
          id="cr-max"
          inputMode="numeric"
          value={value.maxRoster ?? ''}
          onChange={(e) => set({ maxRoster: numberOrNull(e.target.value) })}
        />
      </Field>
      <Field
        label={<Hint label="Janela: início">Depois do congelamento, elencos só mudam dentro da janela.</Hint>}
        htmlFor="cr-window-start"
        error={errorOf('transferWindow')}
      >
        <TextInput
          id="cr-window-start"
          type="date"
          value={value.transferWindowStart ?? ''}
          onChange={(e) => set({ transferWindowStart: e.target.value || null })}
        />
      </Field>
      <Field label="Janela: fim" htmlFor="cr-window-end">
        <TextInput
          id="cr-window-end"
          type="date"
          value={value.transferWindowEnd ?? ''}
          onChange={(e) => set({ transferWindowEnd: e.target.value || null })}
        />
      </Field>
      <div className="flex items-end pb-2">
        <Checkbox
          id="cr-gk"
          label="Goleiro obrigatório"
          checked={value.goalkeeperRequired}
          onChange={(e) => set({ goalkeeperRequired: e.target.checked })}
        />
      </div>
      <div className="flex items-end gap-1 pb-2">
        <Checkbox
          id="cr-individual"
          label="Estatísticas individuais"
          checked={value.individualStats}
          onChange={(e) => set({ individualStats: e.target.checked })}
        />
        <Hint label="">
          Súmula por partida (escalação, gols, assistências, gols contra e craque) com print. Gera artilharia,
          assistências, goleiro menos vazado e seleção do campeonato. Desligado por padrão.
        </Hint>
      </div>
    </fieldset>
  );
}
const textOrNull = (text: string) => (text.trim() ? text : null);

/** D13: optional squad restrictions; all empty means "elenco livre". Checked by the squad screenshots. */
function SquadRulesForm({
  editable,
  value,
  error,
  onChange,
}: {
  editable: boolean;
  value: SquadRules | null;
  error: unknown;
  onChange: (value: SquadRules | null) => void;
}) {
  const rules = value ?? {};
  // Only overall and rarity are offered (decided on 03/12/2026); older extra limits are cleared on edit.
  const set = (change: Partial<SquadRules>) =>
    onChange({
      maxSquadOverall: rules.maxSquadOverall ?? null,
      rarity: rules.rarity ?? null,
      ...change,
      maxPlayersAboveOverall: null,
      aboveOverall: null,
      league: null,
      nationality: null,
      freeText: null,
    });
  const fieldErrorOf = (key: string) =>
    fieldError(error, `squadRules.${key}`) ?? fieldError(error, 'squadRules');
  return (
    <fieldset
      disabled={!editable}
      className="grid gap-4 rounded-lg border border-charcoal-700 p-4 md:grid-cols-2"
      data-testid="squad-rules"
    >
      <legend className="px-1 font-display font-semibold">
        <Hint label="Restrições de elenco">
          Opcionais. Vazio = vale tudo. Aparecem no regulamento e são conferidas pelo print do elenco.
        </Hint>
      </legend>
      <Field label="Overall máx. do elenco" htmlFor="sq-max" error={fieldErrorOf('maxSquadOverall')}>
        <TextInput
          id="sq-max"
          inputMode="numeric"
          placeholder="Ex.: 85"
          value={rules.maxSquadOverall ?? ''}
          onChange={(e) => set({ maxSquadOverall: numberOrNull(e.target.value) })}
        />
      </Field>
      <Field label="Raridade" htmlFor="sq-rarity" error={fieldErrorOf('rarity')}>
        <TextInput
          id="sq-rarity"
          maxLength={120}
          placeholder="Vazio = todas"
          value={rules.rarity ?? ''}
          onChange={(e) => set({ rarity: textOrNull(e.target.value) })}
        />
      </Field>
    </fieldset>
  );
}

function DivisionForm({
  index,
  editable,
  division,
  gameVersionId,
  catalogClubs,
  error,
  canRemove,
  onChange,
  onRemove,
}: {
  index: number;
  editable: boolean;
  division: { name: string; config: DivisionConfig };
  gameVersionId: string;
  /** Only real clubs use the club catalog (D12); Ultimate Team hides every club setting. */
  catalogClubs: boolean;
  error: unknown;
  canRemove: boolean;
  onChange: (change: { name?: string; config?: DivisionConfig }) => void;
  onRemove: () => void;
}) {
  const c = division.config;
  const set = (change: Partial<DivisionConfig>) => onChange({ config: { ...c, ...change } });
  const prefix = `divisions[${index}]`;
  const hasGroups = c.format === 'Groups' || c.format === 'GroupsThenKnockout';
  const hasKnockout = c.format === 'Knockout' || c.format === 'GroupsThenKnockout';

  return (
    <fieldset
      disabled={!editable}
      className="grid gap-4 rounded-lg border border-charcoal-700 p-4 md:grid-cols-3"
    >
      <legend className="px-1 font-display font-semibold">Divisão {index + 1}</legend>
      <Field label="Nome" htmlFor={`d${index}-name`} error={fieldError(error, `${prefix}.name`)}>
        <TextInput
          id={`d${index}-name`}
          value={division.name}
          onChange={(e) => onChange({ name: e.target.value })}
        />
      </Field>
      <Field label="Formato" htmlFor={`d${index}-format`} error={fieldError(error, `${prefix}.format`)}>
        <Select
          id={`d${index}-format`}
          value={c.format}
          onChange={(e) => set({ format: e.target.value as CompetitionFormat })}
        >
          {Object.entries(formatLabels).map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </Select>
      </Field>
      <Field
        label={
          <Hint label="Plataforma (1ª fase)">
            Quem pode enfrentar quem na 1ª fase. Padrão: só a mesma plataforma (PS5 x PS5). Compatíveis:
            plataformas com crossplay no jogo. Livre: todos.
          </Hint>
        }
        htmlFor={`d${index}-policy`}
      >
        <Select
          id={`d${index}-policy`}
          value={c.firstStagePolicy}
          onChange={(e) => set({ firstStagePolicy: e.target.value as PlatformPolicy })}
        >
          {Object.entries(platformPolicyLabels).map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </Select>
      </Field>
      {c.format !== 'Knockout' ? (
        <Checkbox
          id={`d${index}-hna`}
          label="Turno e returno (cada dupla joga 2 vezes: uma em cada mando)"
          checked={c.homeAndAway}
          onChange={(e) => set({ homeAndAway: e.target.checked })}
        />
      ) : null}
      {hasGroups ? (
        <Field
          label={
            <Hint label="Jogadores/grupo">
              Tamanho desejado de cada grupo. O sistema equilibra os grupos (diferença máxima de 1 jogador).
            </Hint>
          }
          htmlFor={`d${index}-size`}
          error={fieldError(error, `${prefix}.targetGroupSize`)}
        >
          <TextInput
            id={`d${index}-size`}
            inputMode="numeric"
            value={c.targetGroupSize}
            onChange={(e) => set({ targetGroupSize: Number(e.target.value) || 0 })}
          />
        </Field>
      ) : null}
      {c.format === 'GroupsThenKnockout' ? (
        <Field
          label={
            <Hint label="Classificam/grupo">
              Quantos de cada grupo avançam ao mata-mata. Se o total não fechar 2, 4, 8…, as melhores
              campanhas avançam direto (BYE).
            </Hint>
          }
          htmlFor={`d${index}-qual`}
          error={fieldError(error, `${prefix}.qualifiersPerGroup`)}
        >
          <TextInput
            id={`d${index}-qual`}
            inputMode="numeric"
            value={c.qualifiersPerGroup}
            onChange={(e) => set({ qualifiersPerGroup: Number(e.target.value) || 0 })}
          />
        </Field>
      ) : null}
      {hasKnockout ? (
        <div className="flex flex-col gap-2 md:col-span-3">
          <p className="text-sm font-medium">Mata-mata</p>
          <div className="flex flex-wrap gap-4">
            <Checkbox
              id={`d${index}-ko2`}
              label="Fases em ida e volta"
              checked={c.knockout.twoLeggedRounds}
              onChange={(e) => set({ knockout: { ...c.knockout, twoLeggedRounds: e.target.checked } })}
            />
            <Checkbox
              id={`d${index}-kof`}
              label="Final em jogo único"
              checked={c.knockout.singleLegFinal}
              onChange={(e) => set({ knockout: { ...c.knockout, singleLegFinal: e.target.checked } })}
            />
            <Checkbox
              id={`d${index}-ko3`}
              label="Disputa de 3º lugar"
              checked={c.knockout.thirdPlaceMatch}
              onChange={(e) => set({ knockout: { ...c.knockout, thirdPlaceMatch: e.target.checked } })}
            />
          </div>
          <p className="text-xs text-charcoal-400">
            Empate no agregado/final: prorrogação e pênaltis na partida decisiva. Número de classificados que
            não fecha potência de 2: BYE para as melhores campanhas (aproveitamento).
          </p>
        </div>
      ) : null}
      {catalogClubs ? (
        <>
          <Field
            label={
              <Hint label="Clubes">
                Como cada jogador recebe o clube: sorteio pelo pool de estrelas (começa nos 5★ e desce de 0,5
                em 0,5) ou escolha da organização (aparece como “definido pela organização”).
              </Hint>
            }
            htmlFor={`d${index}-clubs`}
            error={fieldError(error, `${prefix}.clubAllocation`)}
          >
            <Select
              id={`d${index}-clubs`}
              value={c.clubAllocation}
              onChange={(e) => set({ clubAllocation: e.target.value as ClubAllocationMode })}
            >
              {Object.entries(clubAllocationLabels).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </Select>
          </Field>
          <Field
            label={
              <Hint label="Estrelas mín.">
                Clubes abaixo desta avaliação nunca entram no pool do sorteio.
              </Hint>
            }
            htmlFor={`d${index}-stars`}
          >
            <Select
              id={`d${index}-stars`}
              value={c.minimumStarsTenths}
              onChange={(e) => set({ minimumStarsTenths: Number(e.target.value) })}
            >
              <option value={0}>Sem mínimo</option>
              {starOptions.map((value) => (
                <option key={value} value={value}>
                  {formatStars(value)} ★
                </option>
              ))}
            </Select>
          </Field>
          <Field
            label={
              <Hint label="Estrelas máx.">
                Teto da faixa desta chave (pool escalonado do evento, ex.: chave B até 4,5★). Clubes acima
                nunca entram.
              </Hint>
            }
            htmlFor={`d${index}-max-stars`}
          >
            <Select
              id={`d${index}-max-stars`}
              value={c.maximumStarsTenths ?? 0}
              onChange={(e) => set({ maximumStarsTenths: Number(e.target.value) || null })}
            >
              <option value={0}>Sem teto</option>
              {starOptions.map((value) => (
                <option key={value} value={value}>
                  {formatStars(value)} ★
                </option>
              ))}
            </Select>
          </Field>
        </>
      ) : null}
      <Field
        label={<Hint label="Prazo/rodada">Dias que os jogadores têm para jogar cada rodada.</Hint>}
        htmlFor={`d${index}-deadline`}
        error={fieldError(error, `${prefix}.roundDeadlineDays`)}
      >
        <TextInput
          id={`d${index}-deadline`}
          inputMode="numeric"
          value={c.roundDeadlineDays ?? ''}
          onChange={(e) => set({ roundDeadlineDays: e.target.value ? Number(e.target.value) : null })}
        />
      </Field>
      <Field
        label={
          <Hint label="Peso do título">
            Importância do título no Hall da Fama (1 a 5 estrelas). Automático: divisão 1 = 5, divisão 2 =
            4...
          </Hint>
        }
        htmlFor={`d${index}-weight`}
        error={fieldError(error, `${prefix}.titleWeight`)}
      >
        <Select
          id={`d${index}-weight`}
          value={c.titleWeight ?? ''}
          onChange={(e) => set({ titleWeight: e.target.value ? Number(e.target.value) : null })}
        >
          <option value="">Automático</option>
          {[5, 4, 3, 2, 1].map((w) => (
            <option key={w} value={w}>
              {'★'.repeat(w)}
            </option>
          ))}
        </Select>
      </Field>
      <Field
        label={
          <Hint label="Inscrição (R$)">
            Valor que cada jogador paga. Premiação: campeão 50%, vice 30% e administração 20% do total. Vazio
            = sem premiação.
          </Hint>
        }
        htmlFor={`d${index}-fee`}
        error={fieldError(error, `${prefix}.entryFee`)}
      >
        <TextInput
          id={`d${index}-fee`}
          type="number"
          min={0}
          step="0.01"
          inputMode="decimal"
          placeholder="Ex.: 10"
          value={c.entryFeeCents != null ? c.entryFeeCents / 100 : ''}
          onChange={(e) =>
            set({ entryFeeCents: e.target.value ? Math.round(Number(e.target.value) * 100) : null })
          }
          data-testid="entry-fee"
        />
      </Field>
      {catalogClubs ? (
        <Checkbox
          id={`d${index}-unique`}
          label="Clube não se repete na divisão"
          checked={c.uniqueClubPerDivision}
          onChange={(e) => set({ uniqueClubPerDivision: e.target.checked })}
        />
      ) : null}
      {catalogClubs && c.clubAllocation === 'DrawFromStarPool' ? (
        <ClubPoolPicker
          config={c}
          gameVersionId={gameVersionId}
          error={fieldError(error, `${prefix}.clubPool`)}
          onChange={(clubPool) => set({ clubPool })}
        />
      ) : null}
      {canRemove && editable ? (
        <div className="md:col-span-3">
          <Button variant="ghost" onClick={onRemove}>
            <Trash2 aria-hidden="true" className="size-4" /> Remover divisão
          </Button>
        </div>
      ) : null}
    </fieldset>
  );
}

/**
 * Clubs that enter the draw (requested on 02/12/2026): only clubs of the game version with the minimum stars are
 * listed; all start selected. Keeping everything selected stores "all" (new clubs added later also enter).
 */
function ClubPoolPicker({
  config,
  gameVersionId,
  error,
  onChange,
}: {
  config: DivisionConfig;
  gameVersionId: string;
  error: string | undefined;
  onChange: (clubPool: string[] | null) => void;
}) {
  const clubs = useClubs();
  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState('');
  const options = useMemo(
    () =>
      (clubs.data ?? [])
        .filter((club) => club.isActive)
        .flatMap((club) =>
          club.editions
            .filter(
              (e) =>
                e.gameVersionId === gameVersionId &&
                e.isActive &&
                e.starsTenths >= config.minimumStarsTenths &&
                e.starsTenths <= (config.maximumStarsTenths ?? 50),
            )
            .map((e) => ({ id: e.id, name: club.name, stars: e.starsTenths })),
        )
        .sort((a, b) => b.stars - a.stars || a.name.localeCompare(b.name, 'pt-BR')),
    [clubs.data, gameVersionId, config.minimumStarsTenths, config.maximumStarsTenths],
  );
  const selected = new Set(config.clubPool ?? options.map((o) => o.id));
  const count = options.filter((o) => selected.has(o.id)).length;
  const term = normalize(search);
  const shown = term ? options.filter((o) => normalize(o.name).includes(term)) : options;
  const allShown = shown.length > 0 && shown.every((o) => selected.has(o.id));
  const commit = (next: Set<string>) =>
    onChange(
      options.every((o) => next.has(o.id)) ? null : options.filter((o) => next.has(o.id)).map((o) => o.id),
    );
  const toggle = (ids: string[], checked: boolean) => {
    const next = new Set(selected);
    for (const id of ids) {
      if (checked) next.add(id);
      else next.delete(id);
    }
    commit(next);
  };

  return (
    <div className="flex flex-col gap-3 rounded-lg border border-charcoal-700 p-3 md:col-span-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-sm">
          <span className="font-medium">Clubes do sorteio:</span>{' '}
          <span className="text-charcoal-300" data-testid="club-pool-count">
            {count} de {options.length}
            {config.minimumStarsTenths > 0 ? ` (a partir de ${formatStars(config.minimumStarsTenths)}★)` : ''}
          </span>
        </p>
        <Button variant="outline" onClick={() => setOpen((o) => !o)} aria-expanded={open}>
          {open ? 'Fechar lista' : 'Escolher clubes'}
        </Button>
      </div>
      {error ? (
        <p role="alert" className="text-xs text-danger">
          {error}
        </p>
      ) : null}
      {open ? (
        <>
          <div className="flex flex-wrap items-center gap-3">
            <TextInput
              type="search"
              aria-label="Pesquisar clube"
              placeholder="Pesquisar clube"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="max-w-xs"
            />
            <Checkbox
              id={`pool-all-${gameVersionId}`}
              label={allShown ? 'Desmarcar todos' : 'Selecionar todos'}
              checked={allShown}
              onChange={(e) =>
                toggle(
                  shown.map((o) => o.id),
                  e.target.checked,
                )
              }
              data-testid="club-pool-all"
            />
          </div>
          {options.length === 0 ? (
            <p className="text-sm text-charcoal-400">
              Nenhum clube ativo com essas estrelas nesta versão. Cadastre em Clubes e times › Clubes reais.
            </p>
          ) : (
            <ul className="grid max-h-80 gap-1 overflow-y-auto sm:grid-cols-2 lg:grid-cols-3">
              {shown.map((o) => (
                <li key={o.id}>
                  <label className="flex min-w-0 cursor-pointer items-center gap-2 rounded px-2 py-1 text-sm hover:bg-charcoal-800">
                    <input
                      type="checkbox"
                      className="size-4 shrink-0 accent-[var(--color-gold-500)]"
                      checked={selected.has(o.id)}
                      onChange={(e) => toggle([o.id], e.target.checked)}
                    />
                    <span className="min-w-0 flex-1 truncate" title={o.name}>
                      {o.name}
                    </span>
                    <span className="shrink-0 text-xs text-gold-300">{formatStars(o.stars)}★</span>
                  </label>
                </li>
              ))}
            </ul>
          )}
        </>
      ) : null}
    </div>
  );
}

// ---------------------------------------------------------------- Registrations

function RegistrationsTab({ season, editable }: { season: Season; editable: boolean }) {
  const [divisionId, setDivisionId] = useState(season.divisions[0]?.id ?? '');
  const division = season.divisions.find((d) => d.id === divisionId) ?? season.divisions[0];
  if (!division) return null;

  return (
    <div className="flex flex-col gap-4">
      {season.divisions.length > 1 ? (
        <Field label="Divisão" htmlFor="reg-division" className="max-w-xs">
          <Select id="reg-division" value={division.id} onChange={(e) => setDivisionId(e.target.value)}>
            {season.divisions.map((d) => (
              <option key={d.id} value={d.id}>
                {d.name}
              </option>
            ))}
          </Select>
        </Field>
      ) : null}
      <DivisionRegistrations key={division.id} season={season} division={division} editable={editable} />
    </div>
  );
}

function DivisionRegistrations(props: { season: Season; division: Division; editable: boolean }) {
  const { draft } = useDraft();
  return draft.form.modality === 'Clubs' ? (
    <TeamRegistrations {...props} />
  ) : (
    <PlayerRegistrations {...props} />
  );
}

/** D14: in Clubs the teams register (platform of the team); squads are built in the Elencos tab. */
function TeamRegistrations({
  season,
  division,
  editable,
}: {
  season: Season;
  division: Division;
  editable: boolean;
}) {
  const teams = useTeams();
  const platforms = usePlatforms();
  const { draft, update } = useDraft();
  const rows = draft.registrations[division.id] ?? {};
  const takenElsewhere = new Set(
    season.divisions
      .filter((d) => d.id !== division.id)
      .flatMap((d) => d.registrations.map((r) => r.participantId)),
  );
  const setRows = (value: Updater<Record<string, Registration>>) =>
    update((d) => ({
      ...d,
      registrations: { ...d.registrations, [division.id]: apply(value, d.registrations[division.id] ?? {}) },
    }));
  if (teams.isPending) return <Loading what="times" />;
  if (teams.isError) return <ErrorMessage error={teams.error} />;
  const candidates = teams.data.filter(
    (t) => (season.isDemo || !t.isDemo) && !takenElsewhere.has(t.id) && (!t.isArchived || !!rows[t.id]),
  );
  const platformName = (id: string) => platforms.data?.find((p) => p.id === id)?.name ?? '';
  return (
    <div className="flex flex-col gap-3" data-testid="team-registrations">
      <p className="text-sm text-charcoal-300">
        {Object.keys(rows).length} times inscritos. Os elencos são montados na aba Elencos depois de salvar.
      </p>
      {candidates.length === 0 ? (
        <EmptyState title="Nenhum time disponível" description="Cadastre os times na página Times." />
      ) : (
        <ul className="grid gap-2 sm:grid-cols-2">
          {candidates.map((t) => (
            <li key={t.id} className="rounded-lg bg-charcoal-900 px-3 py-2">
              <Checkbox
                id={`reg-team-${t.id}`}
                label={`${t.name} (${t.shortName}) · ${platformName(t.platformId)}`}
                disabled={!editable}
                checked={!!rows[t.id]}
                onChange={(e) =>
                  setRows((current) =>
                    e.target.checked
                      ? {
                          ...current,
                          [t.id]: { participantId: t.id, platformId: t.platformId, clubEditionId: null },
                        }
                      : Object.fromEntries(Object.entries(current).filter(([key]) => key !== t.id)),
                  )
                }
              />
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function PlayerRegistrations({
  season,
  division,
  editable,
}: {
  season: Season;
  division: Division;
  editable: boolean;
}) {
  const participants = useParticipants();
  const platforms = usePlatforms();
  const clubs = useClubs();
  const ultimateTeams = useUltimateTeams();
  const takenElsewhere = new Set(
    season.divisions
      .filter((d) => d.id !== division.id)
      .flatMap((d) => d.registrations.map((r) => r.participantId)),
  );
  const { draft, update } = useDraft();
  const rows = draft.registrations[division.id] ?? {};
  const setRows = (value: Updater<Record<string, Registration>>) =>
    update((d) => ({
      ...d,
      registrations: { ...d.registrations, [division.id]: apply(value, d.registrations[division.id] ?? {}) },
    }));
  const manual = draft.form.modality === 'RealClubs' && division.config.clubAllocation === 'Manual';
  const [search, setSearch] = useState('');
  const updateRow = (participantId: string, change: Partial<Registration>) =>
    setRows((current) => {
      const row = current[participantId];
      return row ? { ...current, [participantId]: { ...row, ...change } } : current;
    });

  const clubOptions = useMemo(
    () =>
      (clubs.data ?? [])
        .flatMap((club) =>
          club.editions
            .filter((e) => e.gameVersionId === season.gameVersionId && e.isActive)
            .map((e) => ({
              id: e.id,
              label: `${club.name} (${formatStars(e.starsTenths)}★)`,
              stars: e.starsTenths,
            })),
        )
        .sort((a, b) => b.stars - a.stars || a.label.localeCompare(b.label, 'pt-BR')),
    [clubs.data, season.gameVersionId],
  );

  if (participants.isPending || platforms.isPending) return <Loading what="participantes" />;
  if (participants.isError) return <ErrorMessage error={participants.error} />;

  // Ultimate Team: only players with a UT team for this game version (already registered ones stay visible).
  const ultimate = draft.form.modality === 'UltimateTeam';
  const withUltimateTeam = new Set(
    (ultimateTeams.data ?? [])
      .filter((t) => t.gameVersionId === season.gameVersionId)
      .map((t) => t.participantId),
  );
  const candidates = participants.data.filter(
    (p) =>
      (season.isDemo || !p.isDemo) &&
      !takenElsewhere.has(p.id) &&
      (!p.isArchived || !!rows[p.id]) &&
      (!ultimate || withUltimateTeam.has(p.id) || !!rows[p.id]),
  );
  const activePlatforms = platforms.data?.filter((p) => p.isActive) ?? [];
  // The player's own platforms (profile); everyone else's list only when the profile has none.
  const platformsOf = (p: { platformIds: string[] }) => {
    const own = activePlatforms.filter((a) => p.platformIds.includes(a.id));
    return own.length > 0 ? own : activePlatforms;
  };
  const defaultPlatformOf = (p: { platformIds: string[] }) => platformsOf(p)[0]?.id ?? '';
  const term = normalize(search);
  const shown = term ? candidates.filter((p) => normalize(p.displayName).includes(term)) : candidates;
  const allShownChecked = shown.length > 0 && shown.every((p) => rows[p.id]);
  // One checkbox selects or clears everyone in the current list (respecting the search).
  const toggleAll = (checked: boolean) =>
    setRows((current) => {
      if (!checked) {
        const removed = new Set(shown.map((p) => p.id));
        return Object.fromEntries(Object.entries(current).filter(([id]) => !removed.has(id)));
      }
      const next = { ...current };
      for (const p of shown) {
        next[p.id] ??= { participantId: p.id, platformId: defaultPlatformOf(p), clubEditionId: null };
      }
      return next;
    });

  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm text-charcoal-300">
        {Object.keys(rows).length} inscritos. A plataforma define quem enfrenta quem na 1ª fase e vem do
        cadastro do jogador.
        {ultimate ? ' Só aparece quem tem time UT nesta versão.' : ''}
      </p>
      {candidates.length > 0 ? (
        <TextInput
          type="search"
          aria-label="Pesquisar participante"
          placeholder="Pesquisar participante"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          className="max-w-sm"
          data-testid="registration-search"
        />
      ) : null}
      {candidates.length === 0 ? (
        <EmptyState
          title="Nenhum participante disponível"
          description={
            ultimate
              ? 'No Ultimate Team só aparece quem tem time UT nesta versão. Cadastre em Participantes › Editar.'
              : 'Cadastre participantes primeiro.'
          }
        />
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase tracking-wider text-charcoal-400">
              <tr>
                <th className="px-3 py-2">
                  <input
                    type="checkbox"
                    aria-label={allShownChecked ? 'Desmarcar todos' : 'Selecionar todos'}
                    title={allShownChecked ? 'Desmarcar todos' : 'Selecionar todos'}
                    className="size-4 accent-[var(--color-gold-500)]"
                    disabled={!editable || shown.length === 0}
                    checked={allShownChecked}
                    onChange={(e) => toggleAll(e.target.checked)}
                    data-testid="registration-all"
                  />
                </th>
                <th className="px-3 py-2">Participante</th>
                <th className="px-3 py-2">Plataforma da edição</th>
                {manual ? <th className="px-3 py-2">Clube (definido pela organização)</th> : null}
              </tr>
            </thead>
            <tbody>
              {shown.map((p) => {
                const row = rows[p.id];
                const defaultPlatform = defaultPlatformOf(p);
                const options = platformsOf(p);
                return (
                  <tr key={p.id} className="border-t border-charcoal-800">
                    <td className="px-3 py-2">
                      <input
                        type="checkbox"
                        aria-label={`Inscrever ${p.displayName}`}
                        className="size-4 accent-[var(--color-gold-500)]"
                        disabled={!editable}
                        checked={!!row}
                        onChange={(e) =>
                          setRows((current) =>
                            e.target.checked
                              ? {
                                  ...current,
                                  [p.id]: {
                                    participantId: p.id,
                                    platformId: defaultPlatform,
                                    clubEditionId: null,
                                  },
                                }
                              : Object.fromEntries(Object.entries(current).filter(([key]) => key !== p.id)),
                          )
                        }
                      />
                    </td>
                    <td className="px-3 py-2">{p.displayName}</td>
                    <td className="px-3 py-2">
                      <Select
                        aria-label={`Plataforma de ${p.displayName}`}
                        disabled={!editable || !row || options.length === 1}
                        title={options.length === 1 ? 'Única plataforma do cadastro do jogador' : undefined}
                        value={row?.platformId ?? defaultPlatform}
                        onChange={(e) => updateRow(p.id, { platformId: e.target.value })}
                      >
                        {options.map((pl) => (
                          <option key={pl.id} value={pl.id}>
                            {pl.name}
                          </option>
                        ))}
                      </Select>
                    </td>
                    {manual ? (
                      <td className="px-3 py-2">
                        <Select
                          aria-label={`Clube de ${p.displayName}`}
                          disabled={!editable || !row}
                          value={row?.clubEditionId ?? ''}
                          onChange={(e) => updateRow(p.id, { clubEditionId: e.target.value || null })}
                        >
                          <option value="">— escolher —</option>
                          {clubOptions.map((club) => (
                            <option key={club.id} value={club.id}>
                              {club.label}
                            </option>
                          ))}
                        </Select>
                      </td>
                    ) : null}
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

// ---------------------------------------------------------------- Validation and lifecycle

function ValidationTab({ season, editable }: { season: Season; editable: boolean }) {
  const preview = useQuery({
    queryKey: previewKey(season.id),
    queryFn: () => apiFetch<SeasonPreview>(`/api/seasons/${season.id}/preview`),
  });
  const action = (path: string) => () =>
    apiFetch<Season>(`/api/seasons/${season.id}/${path}`, { method: 'POST' });
  const open = useSeasonMutation(season, action('open-registration'));
  const back = useSeasonMutation(season, action('back-to-draft'));
  const freeze = useSeasonMutation(season, action('freeze'), 'seasonFrozen');
  const [confirmFreeze, setConfirmFreeze] = useState(false);
  const { dirty } = useDraft();
  const platforms = usePlatforms();
  const platformLabel = (code: string) => platforms.data?.find((p) => p.code === code)?.name ?? code;

  return (
    <div className="flex flex-col gap-6">
      {dirty ? (
        <p
          role="status"
          className="rounded-lg border border-warning/50 bg-warning/10 px-3 py-2 text-sm text-warning"
        >
          Há alterações não salvas. Clique em “Salvar campeonato” para validar com os dados novos e liberar as
          ações de status.
        </p>
      ) : null}
      {preview.isPending ? <Loading what="validação" /> : null}
      <ErrorMessage error={preview.error} />
      {preview.data?.divisions.map((d) => (
        <div key={d.divisionId} className="rounded-lg border border-charcoal-700 p-4">
          <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
            <h3 className="font-display font-semibold">{d.name}</h3>
            {d.issues.length === 0 ? (
              <Badge className="border-success text-success">
                <ShieldCheck aria-hidden="true" className="mr-1 size-3" /> Viável
              </Badge>
            ) : (
              <Badge className="border-danger text-danger">{d.issues.length} pendência(s)</Badge>
            )}
          </div>
          <div className="grid gap-3 text-sm md:grid-cols-4">
            <Stat
              label="Inscritos"
              value={`${d.entrants}`}
              detail={d.platforms.map((p) => `${platformLabel(p.platform)}: ${p.entrants}`).join(' · ')}
            />
            <Stat
              label="Grupos"
              value={`${d.pools.reduce((n, p) => n + p.groupSizes.length, 0)}`}
              detail={d.pools
                .map((p) => `${p.platforms.map(platformLabel).join(' + ')}: ${p.groupSizes.join('/')}`)
                .join(' · ')}
            />
            <Stat
              label="Jogos da 1ª fase"
              value={`${d.groupStageMatches}`}
              detail={groupMatchesDetail(d, season)}
            />
            <Stat
              label="Mata-mata"
              value={`${d.knockoutQualifiers} classificados`}
              detail={`${d.knockoutMatches} jogos${d.byes > 0 ? ` · ${d.byes} BYE` : ''}`}
            />
            <Stat
              label="Total de jogos"
              value={`${d.groupStageMatches + d.knockoutMatches}`}
              detail={`${d.groupStageMatches} da 1ª fase + ${d.knockoutMatches} do mata-mata`}
            />
            {d.prize ? (
              <Stat
                label="Premiação"
                value={money(d.prize.totalCents)}
                detail={`Campeão ${money(d.prize.championCents)} · Vice ${money(d.prize.runnerUpCents)} · Administração ${money(d.prize.administrationCents)}`}
              />
            ) : null}
            {d.clubPool ? (
              <Stat
                label="Pool de clubes"
                value={`${d.clubPool.guaranteed + d.clubPool.cutoffSlots} clubes`}
                detail={
                  d.clubPool.cutoffStarsTenths
                    ? `${d.clubPool.guaranteed} garantidos + ${d.clubPool.cutoffSlots} sorteados entre ${d.clubPool.cutoffBandSize} de ${formatStars(d.clubPool.cutoffStarsTenths)}★`
                    : 'Faixas completas, sem corte'
                }
              />
            ) : null}
          </div>
          {d.issues.length > 0 ? (
            <ul className="mt-3 list-disc space-y-1 pl-5 text-sm text-danger" aria-label="Pendências">
              {d.issues.map((issue) => (
                <li key={issue}>{issue}</li>
              ))}
            </ul>
          ) : null}
          <MergeEditor season={season} divisionId={d.divisionId} editable={editable} />
        </div>
      ))}

      <div className="flex flex-col gap-3 rounded-lg border border-charcoal-700 p-4">
        <h3 className="font-display font-semibold">Status</h3>
        <ErrorMessage error={open.error ?? back.error ?? freeze.error} />
        <div className="flex flex-wrap gap-2">
          {season.status === 'Draft' ? (
            <Button
              variant="outline"
              onClick={() => open.mutate(undefined)}
              disabled={dirty || open.isPending}
              title="Mostra o campeonato no site como “inscrições abertas”. Depois você congela as regras."
            >
              Abrir inscrições (publica no site)
            </Button>
          ) : null}
          {season.status === 'Registration' ? (
            <Button
              variant="outline"
              onClick={() => back.mutate(undefined)}
              disabled={dirty || back.isPending}
            >
              Voltar ao rascunho
            </Button>
          ) : null}
          {season.status === 'Draft' || season.status === 'Registration' ? (
            confirmFreeze ? (
              <>
                <Button variant="danger" onClick={() => freeze.mutate(undefined)} disabled={freeze.isPending}>
                  <Lock aria-hidden="true" className="size-4" /> Confirmar: congelar regras
                </Button>
                <Button variant="ghost" onClick={() => setConfirmFreeze(false)}>
                  Cancelar
                </Button>
              </>
            ) : (
              <Button
                onClick={() => setConfirmFreeze(true)}
                disabled={dirty || !preview.data?.canFreeze}
                data-testid="freeze"
                title="Fecha as inscrições e libera o sorteio."
              >
                <Lock aria-hidden="true" className="size-4" />
                {season.status === 'Draft'
                  ? 'Congelar regras e ir para o sorteio'
                  : 'Fechar inscrições e congelar regras'}
              </Button>
            )
          ) : null}
        </div>
        <p className="text-xs text-charcoal-400">
          Congelar publica as regras com um identificador de versão. Depois disso, mudanças só com motivo
          registrado. Com as regras congeladas, o sorteio fica liberado na tela Sorteio.
        </p>
      </div>
    </div>
  );
}

const brl = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
const money = (cents: number) => brl.format(cents / 100);

/** "Grupo de 4: 12 jogos" — each pair plays once (or twice with home and away). */
function groupMatchesDetail(d: SeasonPreview['divisions'][number], season: Season): string | undefined {
  const config = season.divisions.find((x) => x.id === d.divisionId)?.config;
  const sizes = d.pools.flatMap((p) => p.groupSizes);
  if (!config || sizes.length === 0 || config.format === 'Knockout') return undefined;
  const legs = config.homeAndAway ? 2 : 1;
  if (config.format === 'League') return `Todos contra todos${legs === 2 ? ' (ida e volta)' : ''}`;
  const counts = new Map<number, number>();
  for (const size of sizes) counts.set(size, (counts.get(size) ?? 0) + 1);
  return [...counts]
    .map(([size, n]) => {
      const games = ((size * (size - 1)) / 2) * legs;
      return `${n > 1 ? `${n} grupos` : '1 grupo'} de ${size} × ${games} jogos${legs === 2 ? ' (ida e volta)' : ''}`;
    })
    .join(' · ');
}

function Stat({ label, value, detail }: { label: string; value: string; detail?: string | undefined }) {
  return (
    <div className="rounded-lg bg-charcoal-900 p-3">
      <p className="text-xs uppercase tracking-wider text-charcoal-400">{label}</p>
      <p className="mt-1 font-display text-lg font-semibold">{value}</p>
      {detail ? <p className="mt-1 text-xs text-charcoal-300">{detail}</p> : null}
    </div>
  );
}

function MergeEditor({
  season,
  divisionId,
  editable,
}: {
  season: Season;
  divisionId: string;
  editable: boolean;
}) {
  const platforms = usePlatforms();
  const versions = useGameVersions();
  const division = season.divisions.find((d) => d.id === divisionId);
  const { draft, update, error } = useDraft();
  const merges = draft.merges[divisionId] ?? division?.platformMerges ?? [];
  const setMerges = (value: Updater<PlatformMerge[]>) =>
    update((d) => ({
      ...d,
      merges: { ...d.merges, [divisionId]: apply(value, d.merges[divisionId] ?? []) },
    }));
  const save = { error };
  const crossplay = versions.data?.find((v) => v.id === season.gameVersionId)?.compatibilityGroups ?? [];
  const eligible = (platforms.data ?? []).filter((p) => crossplay.some((g) => g.platformIds.includes(p.id)));

  return (
    <div className="mt-4 flex flex-col gap-3 border-t border-charcoal-700 pt-4">
      <p className="text-sm font-medium">Exceções de plataforma</p>
      <p className="text-xs text-charcoal-400">
        Une plataformas do mesmo grupo de crossplay na 1ª fase quando uma delas não tem jogadores suficientes.
        O motivo aparece no site público.
      </p>
      {merges.map((merge, index) => (
        <div key={index} className="flex flex-col gap-2 rounded-lg bg-charcoal-900 p-3">
          <div className="flex flex-wrap gap-3">
            {eligible.map((p) => (
              <Checkbox
                key={p.id}
                id={`m-${divisionId}-${index}-${p.id}`}
                label={p.name}
                disabled={!editable}
                checked={merge.platformIds.includes(p.id)}
                onChange={(e) =>
                  setMerges((list) =>
                    list.map((m, i) =>
                      i === index
                        ? {
                            ...m,
                            platformIds: e.target.checked
                              ? [...m.platformIds, p.id]
                              : m.platformIds.filter((id) => id !== p.id),
                          }
                        : m,
                    ),
                  )
                }
              />
            ))}
          </div>
          <Field
            label="Motivo público"
            htmlFor={`m-${divisionId}-${index}-reason`}
            error={fieldError(save.error, `platformMerges[${index}].publicReason`)}
          >
            <TextInput
              id={`m-${divisionId}-${index}-reason`}
              disabled={!editable}
              value={merge.publicReason}
              onChange={(e) =>
                setMerges((list) =>
                  list.map((m, i) => (i === index ? { ...m, publicReason: e.target.value } : m)),
                )
              }
            />
          </Field>
          {editable ? (
            <Button
              variant="ghost"
              className="self-start"
              onClick={() => setMerges((list) => list.filter((_, i) => i !== index))}
            >
              <Trash2 aria-hidden="true" className="size-4" /> Remover exceção
            </Button>
          ) : null}
        </div>
      ))}
      <ErrorMessage error={save.error} />
      {editable ? (
        <div className="flex gap-2">
          <Button
            variant="outline"
            onClick={() => setMerges((list) => [...list, { platformIds: [], publicReason: '' }])}
          >
            <Plus aria-hidden="true" className="size-4" /> Nova exceção
          </Button>
        </div>
      ) : null}
    </div>
  );
}

// ---------------------------------------------------------------- Templates and cloning

function TemplatesTab({ season }: { season: Season }) {
  const queryClient = useQueryClient();
  const templates = useTemplates();
  const archiveTemplate = useMutation({
    meta: { success: 'saved' },
    mutationFn: (t: { id: string; isArchived: boolean }) =>
      apiFetch(`/api/competition-templates/${t.id}/${t.isArchived ? 'restore' : 'archive'}`, {
        method: 'POST',
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['competition-templates'] }),
  });
  const [templateName, setTemplateName] = useState(`${season.name} — modelo`);
  const [cloneEdition, setCloneEdition] = useState('');
  const [includeRegistrations, setIncludeRegistrations] = useState(false);

  const saveTemplate = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch(`/api/seasons/${season.id}/save-as-template`, {
        method: 'POST',
        json: { name: templateName },
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['competition-templates'] }),
  });
  const clone = useMutation({
    meta: { success: 'created' },
    mutationFn: () =>
      apiFetch<Season>(`/api/seasons/${season.id}/clone`, {
        method: 'POST',
        json: { name: season.name, edition: cloneEdition, gameVersionId: null, includeRegistrations },
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['seasons'] }),
  });

  return (
    <div className="grid gap-6 md:grid-cols-2">
      <div className="flex flex-col gap-3 rounded-lg border border-charcoal-700 p-4">
        <h3 className="font-display font-semibold">Salvar como modelo</h3>
        <p className="text-xs text-charcoal-400">
          Guarda regras e divisões. Nunca guarda inscritos, clubes ou resultados.
        </p>
        <Field label="Nome do modelo" htmlFor="t-name" error={fieldError(saveTemplate.error, 'name')}>
          <TextInput id="t-name" value={templateName} onChange={(e) => setTemplateName(e.target.value)} />
        </Field>
        <ErrorMessage error={saveTemplate.error} />
        {saveTemplate.isSuccess ? <p className="text-sm text-success">Modelo salvo.</p> : null}
        <Button variant="outline" onClick={() => saveTemplate.mutate()} disabled={saveTemplate.isPending}>
          <Save aria-hidden="true" className="size-4" /> Salvar modelo
        </Button>
      </div>
      <div className="flex flex-col gap-3 rounded-lg border border-charcoal-700 p-4">
        <h3 className="font-display font-semibold">Clonar para nova edição</h3>
        <p className="text-xs text-charcoal-400">
          Copia regras e estrutura. Clubes, sorteios, resultados e estatísticas nunca são copiados.
        </p>
        <Field
          label="Nova edição"
          htmlFor="c-edition"
          hint="Ex.: Temporada 2"
          error={fieldError(clone.error, 'edition')}
        >
          <TextInput id="c-edition" value={cloneEdition} onChange={(e) => setCloneEdition(e.target.value)} />
        </Field>
        <Checkbox
          id="c-regs"
          label="Copiar também os inscritos (sem clubes)"
          checked={includeRegistrations}
          onChange={(e) => setIncludeRegistrations(e.target.checked)}
        />
        <ErrorMessage error={clone.error} />
        {clone.isSuccess ? (
          <p className="text-sm text-success">
            Criado: {clone.data.name} · {clone.data.edition} (rascunho).
          </p>
        ) : null}
        <Button variant="outline" onClick={() => clone.mutate()} disabled={clone.isPending}>
          <Copy aria-hidden="true" className="size-4" /> Clonar
        </Button>
      </div>
      {templates.data && templates.data.length > 0 ? (
        <div className="flex flex-col gap-2 rounded-lg border border-charcoal-700 p-4 md:col-span-2">
          <h3 className="font-display font-semibold">Modelos salvos</h3>
          <ul className="flex flex-col divide-y divide-charcoal-800 text-sm">
            {templates.data.map((t) => (
              <li key={t.id} className="flex items-center justify-between gap-3 py-2">
                <span className={t.isArchived ? 'text-charcoal-400' : ''}>
                  {t.name}
                  {t.isArchived ? ' (arquivado)' : ''}
                </span>
                <Button
                  variant="ghost"
                  onClick={() => archiveTemplate.mutate(t)}
                  disabled={archiveTemplate.isPending}
                >
                  {t.isArchived ? 'Restaurar' : 'Arquivar'}
                </Button>
              </li>
            ))}
          </ul>
          <ErrorMessage error={archiveTemplate.error} />
        </div>
      ) : null}
    </div>
  );
}

/** Case- and accent-insensitive search text. */
function normalize(value: string) {
  return value.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim();
}
