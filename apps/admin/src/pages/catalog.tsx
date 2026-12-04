import { useMemo, useState, type FormEvent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Download, Plus, Trash2, Upload } from 'lucide-react';
import {
  Badge,
  Hint,
  Button,
  Card,
  Checkbox,
  ClubCrest,
  EmptyState,
  Field,
  PageHeader,
  Select,
  Tabs,
  TextArea,
  TextInput,
} from '@griffy/ui';
import {
  clubReference,
  clubReferenceSource,
  referenceCountries,
  referenceShortName,
} from '../club-reference';
import { apiFetch, getLocalToken, publicDataUrl, TOKEN_HEADER, uploadFile, fieldError } from '../api';
import { ErrorMessage, Loading, Panel } from '../components';
import type { AdminPage } from '../navigation';
import { keys, useClubs, useGameVersions, usePlatforms } from '../queries';
import {
  clubTypeLabels,
  formatStars,
  starOptions,
  type Club,
  type ClubImportResult,
  type ClubType,
  type CompatibilityGroup,
  type GameVersion,
  type GameVersionStatus,
  type Platform,
} from '../types';

type TabId = 'versions' | 'platforms';

// Clubs and the CSV import live in "Clubes e times" (tab Clubes reais).
const tabs = [
  { id: 'versions', label: 'Versões do jogo' },
  { id: 'platforms', label: 'Plataformas' },
] as const;

const today = () => new Date().toLocaleDateString('sv-SE', { timeZone: 'America/Sao_Paulo' });

export function CatalogPage({ page }: { page: AdminPage }) {
  const [tab, setTab] = useState<TabId>('versions');
  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <Tabs label="Seções" tabs={tabs} active={tab} onChange={setTab} />
      {tab === 'versions' ? <VersionsTab /> : null}
      {tab === 'platforms' ? <PlatformsTab /> : null}
    </>
  );
}

// ---------------------------------------------------------------- Versions

function VersionsTab() {
  const versions = useGameVersions();
  const platforms = usePlatforms();
  const [editing, setEditing] = useState<GameVersion | 'new' | null>(null);

  if (versions.isPending || platforms.isPending) return <Loading what="versões" />;
  if (versions.isError) return <ErrorMessage error={versions.error} />;
  if (platforms.isError) return <ErrorMessage error={platforms.error} />;

  const platformName = (id: string) => platforms.data.find((p) => p.id === id)?.name ?? '?';

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-4">
        <div>
          <Button onClick={() => setEditing('new')}>
            <Plus aria-hidden="true" className="size-4" /> Nova versão
          </Button>
        </div>
        {versions.data.length === 0 ? (
          <EmptyState
            title="Nenhuma versão do jogo cadastrada"
            description="Cadastre a versão (ex.: EA SPORTS FC 26) antes de importar clubes."
          />
        ) : (
          versions.data.map((version) => (
            <Card key={version.id} className="flex flex-col gap-3">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div>
                  <p className="font-display text-lg font-semibold">{version.name}</p>
                  <p className="text-sm text-charcoal-300">
                    {version.shortName} · {version.releaseYear}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <Badge>{version.status === 'Active' ? 'Ativa' : 'Legada'}</Badge>
                  <Button variant="outline" onClick={() => setEditing(version)}>
                    Editar
                  </Button>
                </div>
              </div>
              <div className="text-sm text-charcoal-300">
                {version.compatibilityGroups.length === 0
                  ? 'Sem grupos de compatibilidade: cada plataforma só enfrenta a mesma plataforma.'
                  : version.compatibilityGroups.map((group) => (
                      <p key={group.name}>
                        <span className="text-ivory">{group.name}:</span>{' '}
                        {group.platformIds.map(platformName).join(', ')}
                      </p>
                    ))}
              </div>
            </Card>
          ))
        )}
      </div>
      {editing ? (
        <VersionForm
          key={editing === 'new' ? 'new' : editing.id}
          version={editing === 'new' ? null : editing}
          platforms={platforms.data}
          onClose={() => setEditing(null)}
        />
      ) : null}
    </div>
  );
}

function VersionForm({
  version,
  platforms,
  onClose,
}: {
  version: GameVersion | null;
  platforms: Platform[];
  onClose: () => void;
}) {
  const queryClient = useQueryClient();
  const [name, setName] = useState(version?.name ?? '');
  const [shortName, setShortName] = useState(version?.shortName ?? '');
  const [year, setYear] = useState(String(version?.releaseYear ?? new Date().getFullYear()));
  const [status, setStatus] = useState<GameVersionStatus>(version?.status ?? 'Active');
  const [groups, setGroups] = useState<CompatibilityGroup[]>(version?.compatibilityGroups ?? []);

  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () => {
      const json = { name, shortName, releaseYear: Number(year), status, compatibilityGroups: groups };
      return version
        ? apiFetch<GameVersion>(`/api/game-versions/${version.id}`, { method: 'PUT', json })
        : apiFetch<GameVersion>('/api/game-versions', { method: 'POST', json });
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: keys.versions });
      onClose();
    },
  });

  const updateGroup = (index: number, change: Partial<CompatibilityGroup>) =>
    setGroups((current) => current.map((g, i) => (i === index ? { ...g, ...change } : g)));

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    save.mutate();
  }

  return (
    <Panel title={version ? `Editar ${version.shortName}` : 'Nova versão do jogo'} onClose={onClose}>
      <form className="flex flex-col gap-4" onSubmit={onSubmit} noValidate>
        <Field label="Nome" htmlFor="v-name" error={fieldError(save.error, 'name')}>
          <TextInput
            id="v-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="EA SPORTS FC 27"
          />
        </Field>
        <div className="grid grid-cols-2 gap-3">
          <Field label="Nome curto" htmlFor="v-short" error={fieldError(save.error, 'shortName')}>
            <TextInput
              id="v-short"
              value={shortName}
              onChange={(e) => setShortName(e.target.value)}
              placeholder="FC 27"
            />
          </Field>
          <Field label="Ano" htmlFor="v-year" error={fieldError(save.error, 'releaseYear')}>
            <TextInput
              id="v-year"
              inputMode="numeric"
              value={year}
              onChange={(e) => setYear(e.target.value)}
            />
          </Field>
        </div>
        <Field label="Status" htmlFor="v-status">
          <Select
            id="v-status"
            value={status}
            onChange={(e) => setStatus(e.target.value as GameVersionStatus)}
          >
            <option value="Active">Ativa</option>
            <option value="Legacy">Legada</option>
          </Select>
        </Field>

        <fieldset className="flex flex-col gap-3 rounded-lg border border-charcoal-700 p-3">
          <legend className="px-1 text-sm font-medium">Grupos de compatibilidade (crossplay)</legend>
          <p className="text-xs text-charcoal-400">
            Plataformas do mesmo grupo podem se enfrentar quando a fase permitir. A 1ª fase usa “mesma
            plataforma”.
          </p>
          {groups.map((group, index) => (
            <div key={index} className="flex flex-col gap-2 rounded-lg bg-charcoal-900 p-3">
              <div className="flex gap-2">
                <TextInput
                  aria-label={`Nome do grupo ${index + 1}`}
                  aria-invalid={
                    fieldError(save.error, `compatibilityGroups[${index}].name`) ? true : undefined
                  }
                  className={
                    fieldError(save.error, `compatibilityGroups[${index}].name`) ? 'border-danger' : undefined
                  }
                  value={group.name}
                  onChange={(e) => updateGroup(index, { name: e.target.value })}
                  placeholder="Geração atual"
                />
                <Button
                  variant="ghost"
                  aria-label={`Remover grupo ${index + 1}`}
                  onClick={() => setGroups((current) => current.filter((_, i) => i !== index))}
                >
                  <Trash2 aria-hidden="true" className="size-4" />
                </Button>
              </div>
              <div className="grid grid-cols-2 gap-1">
                {platforms
                  .filter((p) => p.isActive)
                  .map((platform) => (
                    <Checkbox
                      key={platform.id}
                      id={`g${index}-${platform.id}`}
                      label={platform.name}
                      checked={group.platformIds.includes(platform.id)}
                      onChange={(e) =>
                        updateGroup(index, {
                          platformIds: e.target.checked
                            ? [...group.platformIds, platform.id]
                            : group.platformIds.filter((id) => id !== platform.id),
                        })
                      }
                    />
                  ))}
              </div>
              {(['name', 'platformIds'] as const).map((key) =>
                fieldError(save.error, `compatibilityGroups[${index}].${key}`) ? (
                  <p key={key} role="alert" className="text-xs text-danger">
                    {fieldError(save.error, `compatibilityGroups[${index}].${key}`)}
                  </p>
                ) : null,
              )}
            </div>
          ))}
          <div>
            <Button
              variant="outline"
              onClick={() => setGroups((current) => [...current, { name: '', platformIds: [] }])}
            >
              <Plus aria-hidden="true" className="size-4" /> Adicionar grupo
            </Button>
          </div>
        </fieldset>

        <ErrorMessage error={save.error} />
        <Button type="submit" disabled={save.isPending}>
          {save.isPending ? 'Salvando…' : 'Salvar versão'}
        </Button>
      </form>
    </Panel>
  );
}

// ---------------------------------------------------------------- Platforms

function PlatformsTab() {
  const platforms = usePlatforms();
  const [editing, setEditing] = useState<Platform | 'new' | null>(null);

  if (platforms.isPending) return <Loading what="plataformas" />;
  if (platforms.isError) return <ErrorMessage error={platforms.error} />;

  return (
    <div className="flex flex-col gap-6">
      <Card className="overflow-x-auto p-0">
        <div className="flex items-center justify-between border-b border-charcoal-700 p-4">
          <p className="text-sm text-charcoal-300">Cada console é uma plataforma.</p>
          <Button onClick={() => setEditing('new')}>
            <Plus aria-hidden="true" className="size-4" /> Nova
          </Button>
        </div>
        <table className="w-full text-left text-sm">
          <thead className="text-xs uppercase tracking-wider text-charcoal-400">
            <tr>
              <th className="px-4 py-2">Código</th>
              <th className="px-4 py-2">Nome</th>
              <th className="px-4 py-2">Status</th>
              <th className="px-4 py-2" />
            </tr>
          </thead>
          <tbody>
            {platforms.data.map((platform) => (
              <tr key={platform.id} className="border-t border-charcoal-800">
                <td className="px-4 py-2 font-mono text-gold-300">{platform.code}</td>
                <td className="px-4 py-2">{platform.name}</td>
                <td className="px-4 py-2 text-charcoal-300">{platform.isActive ? 'Ativa' : 'Inativa'}</td>
                <td className="px-4 py-2 text-right">
                  <Button variant="ghost" onClick={() => setEditing(platform)}>
                    Editar
                  </Button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </Card>
      {editing ? (
        <PlatformForm
          key={editing === 'new' ? 'new' : editing.id}
          platform={editing === 'new' ? null : editing}
          onClose={() => setEditing(null)}
        />
      ) : null}
    </div>
  );
}

function PlatformForm({ platform, onClose }: { platform: Platform | null; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [code, setCode] = useState(platform?.code ?? '');
  const [name, setName] = useState(platform?.name ?? '');
  const [isActive, setIsActive] = useState(platform?.isActive ?? true);
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () => {
      const json = { code, name, isActive };
      return platform
        ? apiFetch<Platform>(`/api/platforms/${platform.id}`, { method: 'PUT', json })
        : apiFetch<Platform>('/api/platforms', { method: 'POST', json });
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: keys.platforms });
      onClose();
    },
  });

  return (
    <Panel title={platform ? `Editar ${platform.name}` : 'Nova plataforma'} onClose={onClose}>
      <form
        className="flex flex-col gap-4"
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Field
          label="Código"
          htmlFor="p-code"
          hint="Ex.: PS5, XBOX_SERIES"
          error={fieldError(save.error, 'code')}
        >
          <TextInput id="p-code" value={code} onChange={(e) => setCode(e.target.value.toUpperCase())} />
        </Field>
        <Field label="Nome" htmlFor="p-name" error={fieldError(save.error, 'name')}>
          <TextInput id="p-name" value={name} onChange={(e) => setName(e.target.value)} />
        </Field>
        <Checkbox
          id="p-active"
          label="Ativa"
          checked={isActive}
          onChange={(e) => setIsActive(e.target.checked)}
        />
        <ErrorMessage error={save.error} />
        <Button type="submit" disabled={save.isPending}>
          Salvar plataforma
        </Button>
      </form>
    </Panel>
  );
}

// ---------------------------------------------------------------- Clubs

export function ClubsTab() {
  const clubs = useClubs();
  const versions = useGameVersions();
  const [versionId, setVersionId] = useState('');
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState<string | 'new' | null>(null);

  const selectedVersion = versionId || versions.data?.[0]?.id || '';
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    const list = (clubs.data ?? []).filter(
      (c) => !term || c.name.toLowerCase().includes(term) || (c.league ?? '').toLowerCase().includes(term),
    );
    const stars = (c: Club) => c.editions.find((e) => e.gameVersionId === selectedVersion)?.starsTenths ?? -1;
    return list.sort((a, b) => stars(b) - stars(a) || a.name.localeCompare(b.name, 'pt-BR'));
  }, [clubs.data, search, selectedVersion]);

  if (clubs.isPending || versions.isPending) return <Loading what="clubes" />;
  if (clubs.isError) return <ErrorMessage error={clubs.error} />;
  if (versions.isError) return <ErrorMessage error={versions.error} />;

  const editingClub = editing && editing !== 'new' ? clubs.data.find((c) => c.id === editing) : undefined;

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-4">
        <div className="flex flex-wrap items-end gap-3">
          <Field label="Versão" htmlFor="c-version" className="min-w-48">
            <Select id="c-version" value={selectedVersion} onChange={(e) => setVersionId(e.target.value)}>
              {versions.data.length === 0 ? <option value="">Nenhuma versão</option> : null}
              {versions.data.map((v) => (
                <option key={v.id} value={v.id}>
                  {v.shortName}
                </option>
              ))}
            </Select>
          </Field>
          <Field label="Buscar" htmlFor="c-search" className="min-w-56 flex-1">
            <TextInput
              id="c-search"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder="Nome ou liga"
            />
          </Field>
          <Button onClick={() => setEditing('new')}>
            <Plus aria-hidden="true" className="size-4" /> Novo clube
          </Button>
        </div>
        {filtered.length === 0 ? (
          <EmptyState title="Nenhum clube encontrado" description="Cadastre manualmente ou importe um CSV." />
        ) : (
          <Card className="overflow-x-auto p-0">
            <table className="w-full text-left text-sm">
              <thead className="text-xs uppercase tracking-wider text-charcoal-400">
                <tr>
                  <th className="px-4 py-2">Clube</th>
                  <th className="px-4 py-2">Liga / país</th>
                  <th className="px-4 py-2">Tipo</th>
                  <th className="px-4 py-2">Estrelas</th>
                  <th className="px-4 py-2" />
                </tr>
              </thead>
              <tbody>
                {filtered.map((club) => {
                  const edition = club.editions.find((e) => e.gameVersionId === selectedVersion);
                  return (
                    <tr key={club.id} className="border-t border-charcoal-800">
                      <td className="px-4 py-2">
                        <span className="flex items-center gap-3">
                          <ClubCrest
                            name={club.name}
                            shortName={club.shortName}
                            primaryColor={club.primaryColor}
                            secondaryColor={club.secondaryColor}
                            src={publicDataUrl(club.crestUrl)}
                            className="size-8"
                          />
                          <span className={club.isActive ? '' : 'text-charcoal-400 line-through'}>
                            {club.name}
                          </span>
                        </span>
                      </td>
                      <td className="px-4 py-2 text-charcoal-300">
                        {[club.league, club.country].filter(Boolean).join(' · ') || '—'}
                      </td>
                      <td className="px-4 py-2 text-charcoal-300">{clubTypeLabels[club.type]}</td>
                      <td className="px-4 py-2 font-semibold text-gold-300">
                        {edition ? (
                          `${formatStars(edition.starsTenths)} ★`
                        ) : (
                          <span className="text-charcoal-400">—</span>
                        )}
                      </td>
                      <td className="px-4 py-2 text-right">
                        <Button variant="ghost" onClick={() => setEditing(club.id)}>
                          Editar
                        </Button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </Card>
        )}
      </div>
      {editing ? (
        <ClubForm
          key={editing}
          club={editingClub ?? null}
          versions={versions.data}
          versionId={selectedVersion}
          onClose={() => setEditing(null)}
        />
      ) : null}
    </div>
  );
}

/** Deterministic monogram colors from the club name (no color fields to fill in). */
const monogramPalette = [
  '#1E3A8A',
  '#7F1D1D',
  '#065F46',
  '#4C1D95',
  '#9A3412',
  '#0F766E',
  '#334155',
  '#854D0E',
];
function monogramColor(name: string): string {
  let hash = 0;
  for (const char of name) hash = (hash * 31 + char.charCodeAt(0)) >>> 0;
  return monogramPalette[hash % monogramPalette.length] ?? '#334155';
}

/**
 * One-step club form: everything (data, stars in the selected game version, crest) is filled in once and saved
 * with a single click, which closes the modal.
 */
function ClubForm({
  club,
  versions,
  versionId,
  onClose,
}: {
  club: Club | null;
  versions: GameVersion[];
  versionId: string;
  onClose: () => void;
}) {
  const queryClient = useQueryClient();
  const version = versions.find((v) => v.id === versionId);
  const edition = club?.editions.find((e) => e.gameVersionId === versionId);
  const [form, setForm] = useState({
    name: club?.name ?? '',
    shortName: club?.shortName ?? '',
    country: club?.country ?? '',
    league: club?.league ?? '',
    type: club?.type ?? ('Club' as ClubType),
    isActive: club?.isActive ?? true,
  });
  const [stars, setStars] = useState(edition?.starsTenths ?? 50);
  const [crest, setCrest] = useState<File | null>(null);
  const [removeCrest, setRemoveCrest] = useState(false);
  const crestPreview = useMemo(() => (crest ? URL.createObjectURL(crest) : null), [crest]);
  const set = <K extends keyof typeof form>(key: K, value: (typeof form)[K]) =>
    setForm((f) => ({ ...f, [key]: value }));
  // New club: country, league and club from the FC 27 reference fill name, sigla, country and league (editable).
  const [refCountry, setRefCountry] = useState('');
  const [refLeague, setRefLeague] = useState('');
  const leagues = clubReference.filter((l) => l.country === refCountry);
  const refClubs = leagues.find((l) => l.league === refLeague)?.clubs ?? [];
  const pickClub = (name: string) => {
    if (!name) return;
    setForm((f) => ({
      ...f,
      name,
      shortName: referenceShortName(name),
      country: refCountry,
      league: refLeague,
      type: 'Club',
    }));
  };

  const save = useMutation({
    meta: { success: club ? 'saved' : 'created' },
    mutationFn: async () => {
      const json = {
        ...form,
        primaryColor: club?.primaryColor ?? monogramColor(form.name),
        secondaryColor: club?.secondaryColor ?? '#F5F3EE',
      };
      const saved = club
        ? await apiFetch<Club>(`/api/clubs/${club.id}`, { method: 'PUT', json })
        : await apiFetch<Club>('/api/clubs', { method: 'POST', json });
      if (version) {
        await apiFetch<Club>(`/api/clubs/${saved.id}/editions/${version.id}`, {
          method: 'PUT',
          json: {
            starsTenths: stars,
            attack: edition?.attack ?? null,
            midfield: edition?.midfield ?? null,
            defence: edition?.defence ?? null,
            overall: edition?.overall ?? null,
            source: edition?.source ?? 'Cadastro manual',
            collectedAt: edition?.collectedAt ?? today(),
          },
        });
      }
      if (crest) await uploadFile<Club>(`/api/clubs/${saved.id}/crest`, crest);
      else if (removeCrest && club?.crestUrl)
        await apiFetch<Club>(`/api/clubs/${saved.id}/crest`, { method: 'DELETE' });
      return saved;
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: keys.clubs });
      onClose();
    },
  });

  const shownCrest = crestPreview ?? (removeCrest ? null : publicDataUrl(club?.crestUrl));

  return (
    <Panel title={club ? `Editar ${club.name}` : 'Novo clube'} onClose={onClose}>
      <form
        className="flex flex-col gap-4"
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <div className="flex items-center gap-4">
          <ClubCrest
            name={form.name || '?'}
            shortName={form.shortName}
            primaryColor={club?.primaryColor ?? monogramColor(form.name)}
            secondaryColor={club?.secondaryColor ?? '#F5F3EE'}
            src={shownCrest}
            className="size-16 shrink-0"
          />
          <div className="flex flex-col gap-1">
            <label className="text-sm font-medium" htmlFor="club-crest">
              <Hint label="Escudo">
                PNG, JPEG ou WebP até 5 MB. Sem escudo, o sistema mostra um monograma com as iniciais.
              </Hint>
            </label>
            <input
              id="club-crest"
              type="file"
              accept="image/png,image/jpeg,image/webp"
              className="text-sm text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-700 file:px-3 file:py-1.5 file:text-ivory"
              onChange={(e) => {
                setCrest(e.target.files?.[0] ?? null);
                setRemoveCrest(false);
              }}
            />
            {shownCrest ? (
              <Button
                variant="ghost"
                className="self-start px-0 py-0 text-xs"
                onClick={() => {
                  setCrest(null);
                  setRemoveCrest(true);
                }}
              >
                Remover escudo
              </Button>
            ) : null}
          </div>
        </div>

        {club ? null : (
          <fieldset
            className="grid gap-3 rounded-lg border border-charcoal-700 p-3 sm:grid-cols-3"
            data-testid="club-reference"
          >
            <legend className="px-1 text-sm font-medium">
              <Hint label="Buscar no catálogo">
                Escolha país, liga e clube: nome, sigla, país e liga vêm preenchidos (pode ajustar). Nomes
                como aparecem no {clubReferenceSource}. Estrelas você define abaixo.
              </Hint>
            </legend>
            <Field label="País" htmlFor="ref-country">
              <Select
                id="ref-country"
                value={refCountry}
                onChange={(e) => {
                  setRefCountry(e.target.value);
                  setRefLeague('');
                }}
              >
                <option value="">Escolha</option>
                {referenceCountries.map((c) => (
                  <option key={c} value={c}>
                    {c}
                  </option>
                ))}
              </Select>
            </Field>
            <Field label="Liga" htmlFor="ref-league">
              <Select
                id="ref-league"
                value={refLeague}
                disabled={!refCountry}
                onChange={(e) => setRefLeague(e.target.value)}
              >
                <option value="">Escolha</option>
                {leagues.map((l) => (
                  <option key={l.league} value={l.league}>
                    {l.league}
                  </option>
                ))}
              </Select>
            </Field>
            <Field label="Clube" htmlFor="ref-club">
              <Select
                id="ref-club"
                value={refClubs.includes(form.name) ? form.name : ''}
                disabled={!refLeague}
                onChange={(e) => pickClub(e.target.value)}
              >
                <option value="">Escolha</option>
                {[...refClubs]
                  .sort((a, b) => a.localeCompare(b, 'pt-BR'))
                  .map((c) => (
                    <option key={c} value={c}>
                      {c}
                    </option>
                  ))}
              </Select>
            </Field>
          </fieldset>
        )}

        <Field label="Nome" htmlFor="club-name" error={fieldError(save.error, 'name')}>
          <TextInput id="club-name" value={form.name} onChange={(e) => set('name', e.target.value)} />
        </Field>
        <div className="grid grid-cols-2 gap-3">
          <Field
            label={
              <Hint label="Sigla">
                Abreviação de até 20 letras, usada no monograma e em telas pequenas (ex.: FLA).
              </Hint>
            }
            htmlFor="club-short"
            error={fieldError(save.error, 'shortName')}
          >
            <TextInput
              id="club-short"
              value={form.shortName}
              onChange={(e) => set('shortName', e.target.value)}
            />
          </Field>
          <Field label="Tipo" htmlFor="club-type">
            <Select
              id="club-type"
              value={form.type}
              onChange={(e) => set('type', e.target.value as ClubType)}
            >
              {Object.entries(clubTypeLabels).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </Select>
          </Field>
          <Field label="País" htmlFor="club-country" error={fieldError(save.error, 'country')}>
            <TextInput
              id="club-country"
              value={form.country}
              onChange={(e) => set('country', e.target.value)}
            />
          </Field>
          <Field label="Liga" htmlFor="club-league" error={fieldError(save.error, 'league')}>
            <TextInput id="club-league" value={form.league} onChange={(e) => set('league', e.target.value)} />
          </Field>
        </div>
        {version ? (
          <Field
            label={
              <Hint label={`Estrelas no ${version.shortName}`}>
                Avaliação do clube nesta versão do jogo. Define o pool do sorteio de clubes.
              </Hint>
            }
            htmlFor="club-stars"
            error={fieldError(save.error, 'stars')}
          >
            <Select id="club-stars" value={stars} onChange={(e) => setStars(Number(e.target.value))}>
              {starOptions.map((value) => (
                <option key={value} value={value}>
                  {formatStars(value)} ★
                </option>
              ))}
            </Select>
          </Field>
        ) : (
          <p className="text-sm text-warning">Cadastre uma versão do jogo para definir as estrelas.</p>
        )}
        <Checkbox
          id="club-active"
          label="Ativo"
          checked={form.isActive}
          onChange={(e) => set('isActive', e.target.checked)}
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

// ---------------------------------------------------------------- CSV import

export function ImportTab() {
  const queryClient = useQueryClient();
  const versions = useGameVersions();
  const [versionId, setVersionId] = useState('');
  const [csv, setCsv] = useState('');
  // Origin and date are recorded automatically (kept for traceability, not asked to the organizer).
  const source = 'Importação CSV';
  const collectedAt = today();
  const [result, setResult] = useState<ClubImportResult | null>(null);

  const selectedVersion = versionId || versions.data?.[0]?.id || '';
  const request = () => ({ gameVersionId: selectedVersion, csv, source, collectedAt });

  const preview = useMutation({
    mutationFn: () =>
      apiFetch<ClubImportResult>('/api/club-import/preview', { method: 'POST', json: request() }),
    onSuccess: setResult,
  });
  const commit = useMutation({
    meta: { success: 'imported' },
    mutationFn: () =>
      apiFetch<ClubImportResult>('/api/club-import/commit', { method: 'POST', json: request() }),
    onSuccess: async (data) => {
      setResult(data);
      await queryClient.invalidateQueries({ queryKey: keys.clubs });
    },
  });

  async function downloadTemplate() {
    const response = await fetch(
      `${(import.meta.env.VITE_API_URL as string | undefined) ?? 'http://localhost:5080'}/api/club-import/template`,
      { headers: { [TOKEN_HEADER]: getLocalToken() ?? '' } },
    );
    const url = URL.createObjectURL(await response.blob());
    const link = document.createElement('a');
    link.href = url;
    link.download = 'clubes-modelo.csv';
    link.click();
    URL.revokeObjectURL(url);
  }

  if (versions.isPending) return <Loading what="versões" />;
  if (versions.isError) return <ErrorMessage error={versions.error} />;
  if (versions.data.length === 0) {
    return (
      <EmptyState
        title="Cadastre uma versão do jogo primeiro"
        description="O CSV define as estrelas de cada clube numa versão."
      />
    );
  }

  const canCommit = result !== null && !result.hasErrors && !result.applied && !preview.isPending;

  return (
    <div className="flex flex-col gap-6">
      <Card className="flex flex-col gap-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <p className="text-sm text-charcoal-300">
            Colunas: <code className="font-mono text-gold-300">nome; estrelas</code> (obrigatórias) e{' '}
            <code className="font-mono text-gold-300">nome_curto; pais; liga; tipo</code> (opcionais). Baixe o
            modelo, preencha no Excel e envie.
          </p>
          <Button variant="outline" onClick={() => void downloadTemplate()}>
            <Download aria-hidden="true" className="size-4" /> Baixar modelo
          </Button>
        </div>
        <div className="max-w-sm">
          <Field label="Versão do jogo" htmlFor="i-version">
            <Select
              id="i-version"
              value={selectedVersion}
              onChange={(e) => {
                setVersionId(e.target.value);
                setResult(null);
              }}
            >
              {versions.data.map((v) => (
                <option key={v.id} value={v.id}>
                  {v.name}
                </option>
              ))}
            </Select>
          </Field>
        </div>
        <Field label="Arquivo CSV" htmlFor="i-file">
          <input
            id="i-file"
            type="file"
            accept=".csv,text/csv"
            className="text-sm text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-700 file:px-3 file:py-1.5 file:text-ivory"
            onChange={async (e) => {
              const file = e.target.files?.[0];
              if (file) {
                setCsv(await file.text());
                setResult(null);
              }
            }}
          />
        </Field>
        <Field label="Conteúdo" htmlFor="i-csv" error={fieldError(preview.error, 'csv')}>
          <TextArea
            id="i-csv"
            className="min-h-40 font-mono text-xs"
            value={csv}
            onChange={(e) => {
              setCsv(e.target.value);
              setResult(null);
            }}
          />
        </Field>
        <ErrorMessage error={preview.error ?? commit.error} />
        <div className="flex gap-2">
          <Button variant="outline" onClick={() => preview.mutate()} disabled={!csv || preview.isPending}>
            Pré-visualizar
          </Button>
          <Button onClick={() => commit.mutate()} disabled={!canCommit || commit.isPending}>
            <Upload aria-hidden="true" className="size-4" /> Importar
          </Button>
        </div>
      </Card>

      {result ? <ImportResult result={result} /> : null}
    </div>
  );
}

function ImportResult({ result }: { result: ClubImportResult }) {
  const errors = result.rows.filter((r) => r.errors.length > 0).length;
  return (
    <Card className="flex flex-col gap-4">
      <div className="flex flex-wrap gap-2">
        {result.applied ? (
          <Badge className="border-success text-success">Importado</Badge>
        ) : (
          <Badge>Prévia</Badge>
        )}
        <Badge>{result.created} novos</Badge>
        <Badge>{result.updated} atualizados</Badge>
        {errors > 0 ? <Badge className="border-danger text-danger">{errors} com erro</Badge> : null}
      </div>
      {result.fileErrors.map((error) => (
        <p key={error} className="text-sm text-danger">
          {error}
        </p>
      ))}
      {result.hasErrors ? (
        <p className="text-sm text-charcoal-300">
          Corrija as linhas com erro: a importação só acontece quando tudo está válido.
        </p>
      ) : null}
      <div className="overflow-x-auto">
        <table className="w-full text-left text-sm">
          <thead className="text-xs uppercase tracking-wider text-charcoal-400">
            <tr>
              <th className="px-3 py-2">Linha</th>
              <th className="px-3 py-2">Clube</th>
              <th className="px-3 py-2">Estrelas</th>
              <th className="px-3 py-2">Ação</th>
              <th className="px-3 py-2">Problemas</th>
            </tr>
          </thead>
          <tbody>
            {result.rows.map((row) => (
              <tr key={row.line} className="border-t border-charcoal-800 align-top">
                <td className="px-3 py-2 font-mono text-charcoal-400">{row.line}</td>
                <td className="px-3 py-2">{row.name || '—'}</td>
                <td className="px-3 py-2">{row.starsTenths ? formatStars(row.starsTenths) : '—'}</td>
                <td className="px-3 py-2 text-charcoal-300">
                  {row.errors.length > 0 ? 'erro' : row.action === 'create' ? 'novo' : 'atualizar'}
                </td>
                <td className="px-3 py-2 text-danger">{row.errors.join(' ')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </Card>
  );
}
