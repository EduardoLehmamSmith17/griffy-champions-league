import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Archive, ArchiveRestore, Download, Plus, Trash2, UserX } from 'lucide-react';
import { identityKindLabels, positionLabels } from '@griffy/contracts';
import {
  Avatar,
  Hint,
  Badge,
  Button,
  Card,
  Checkbox,
  EmptyState,
  Field,
  PageHeader,
  Select,
  TextArea,
  TextInput,
} from '@griffy/ui';
import { apiFetch, publicDataUrl, uploadFile, fieldError } from '../api';
import { ErrorMessage, Loading, Panel } from '../components';
import type { AdminPage } from '../navigation';
import { TeamHistoryList } from './teams';
import { flaggedTerm } from '../flagged';
import { downloadJson } from '../download';
import {
  keys,
  useGameVersions,
  useParticipants,
  usePlatforms,
  useTeamMembers,
  useFlaggedTerms,
  useTeams,
  useUltimateTeams,
} from '../queries';
import {
  participantStatusLabels,
  type Participant,
  type ParticipantStatus,
  type Platform,
  type PlayerPosition,
  type Team,
  type PlatformIdentity,
  type PlatformIdentityKind,
  type UltimateTeam,
} from '../types';

export function ParticipantsPage({ page }: { page: AdminPage }) {
  const participants = useParticipants();
  const platforms = usePlatforms();
  const teams = useTeams();
  const members = useTeamMembers();
  const ultimateTeams = useUltimateTeams();
  const [editing, setEditing] = useState<string | 'new' | null>(null);
  const [showArchived, setShowArchived] = useState(false);
  const [removing, setRemoving] = useState<Participant | null>(null);
  const flaggedTerms = useFlaggedTerms();
  const queryClient = useQueryClient();
  // E8 (LGPD): everything kept about one participant, downloaded as a JSON file.
  const exportData = useMutation({
    mutationFn: async (participant: Participant) => {
      const data = await apiFetch<unknown>(`/api/participants/${participant.id}/export`);
      downloadJson(`griffy-dados-${participant.id}.json`, data);
    },
  });
  // Soft delete: archived players leave every list and registration; history and statistics keep them.
  const archive = useMutation({
    meta: { success: 'saved' },
    mutationFn: (participant: Participant) =>
      apiFetch<Participant>(
        `/api/participants/${participant.id}/${participant.isArchived ? 'restore' : 'archive'}`,
        {
          method: 'POST',
        },
      ),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['participants'] }),
  });

  const content = () => {
    if (participants.isPending || platforms.isPending) return <Loading what="participantes" />;
    if (participants.isError) return <ErrorMessage error={participants.error} />;
    if (platforms.isError) return <ErrorMessage error={platforms.error} />;

    const platformName = (id: string) => platforms.data.find((p) => p.id === id)?.name ?? '?';
    const visible = participants.data.filter((p) => showArchived || !p.isArchived);
    const archivedCount = participants.data.filter((p) => p.isArchived).length;
    const editingParticipant =
      editing && editing !== 'new' ? participants.data.find((p) => p.id === editing) : undefined;

    return (
      <div className="flex flex-col gap-6">
        <div className="flex flex-col gap-4">
          <div>
            <Button onClick={() => setEditing('new')}>
              <Plus aria-hidden="true" className="size-4" /> Novo participante
            </Button>
          </div>
          <DuplicatesPanel />
          {archivedCount > 0 ? (
            <Checkbox
              id="show-archived-players"
              label={`Mostrar arquivados (${String(archivedCount)})`}
              checked={showArchived}
              onChange={(e) => setShowArchived(e.target.checked)}
            />
          ) : null}
          {participants.data.length === 0 ? (
            <EmptyState
              title={page.emptyTitle}
              description="Cadastre quem joga a liga. O site público mostra só os dados públicos."
            />
          ) : (
            <div className="grid gap-3 md:grid-cols-2">
              {visible.map((participant) => (
                <Card key={participant.id} className="flex items-center gap-4">
                  <Avatar name={participant.displayName} src={publicDataUrl(participant.photoUrl)} />
                  <div className="min-w-0 flex-1">
                    <p className="truncate font-display font-semibold">{participant.displayName}</p>
                    <p className="truncate text-xs text-charcoal-300">
                      {participant.platformIds.map(platformName).join(', ') || 'Sem plataforma'}
                    </p>
                    <div className="mt-1 flex flex-wrap gap-1">
                      {(members.data ?? [])
                        .filter((m) => m.participantId === participant.id)
                        .map((m) => (
                          <ProClubsBadge
                            key={m.id}
                            team={(teams.data ?? []).find((t) => t.id === m.teamId)}
                          />
                        ))}
                      {(ultimateTeams.data ?? [])
                        .filter((t) => t.participantId === participant.id)
                        .map((t) => (
                          <Badge key={t.id} title={`Time Ultimate Team no ${t.gameVersion}`}>
                            UT · {t.name}
                          </Badge>
                        ))}
                      {participant.status !== 'Active' ? (
                        <Badge>{participantStatusLabels[participant.status]}</Badge>
                      ) : null}
                      {participant.isDemo ? (
                        <Badge className="border-warning text-warning">Demonstração</Badge>
                      ) : null}
                      {participant.isArchived ? (
                        <Badge className="border-charcoal-600 text-charcoal-300">Arquivado</Badge>
                      ) : null}
                      <FlaggedBadge
                        term={flaggedTerm(
                          [
                            participant.displayName,
                            ...(ultimateTeams.data ?? [])
                              .filter((t) => t.participantId === participant.id)
                              .map((t) => t.name),
                          ],
                          flaggedTerms.data ?? [],
                        )}
                      />
                    </div>
                  </div>
                  <Button variant="ghost" onClick={() => setEditing(participant.id)}>
                    Editar
                  </Button>
                  <Button
                    variant="ghost"
                    onClick={() => exportData.mutate(participant)}
                    disabled={exportData.isPending}
                    aria-label={`Exportar dados de ${participant.displayName}`}
                    title="LGPD: baixa tudo o que a liga guarda sobre a pessoa"
                  >
                    <Download aria-hidden="true" className="size-4" />
                  </Button>
                  <Button
                    variant="ghost"
                    onClick={() => setRemoving(participant)}
                    aria-label={`Remover dados de ${participant.displayName}`}
                    title="LGPD: anonimiza a pessoa (resultados e títulos ficam)"
                  >
                    <UserX aria-hidden="true" className="size-4" />
                  </Button>
                  <Button
                    variant="ghost"
                    onClick={() => archive.mutate(participant)}
                    disabled={archive.isPending}
                    aria-label={`${participant.isArchived ? 'Restaurar' : 'Arquivar'} ${participant.displayName}`}
                    title={
                      participant.isArchived
                        ? 'Volta a aparecer nas listas'
                        : 'Some das listas; o histórico fica'
                    }
                  >
                    {participant.isArchived ? (
                      <ArchiveRestore aria-hidden="true" className="size-4" />
                    ) : (
                      <Archive aria-hidden="true" className="size-4" />
                    )}
                  </Button>
                </Card>
              ))}
            </div>
          )}
        </div>
        <ErrorMessage error={exportData.error} />
        {removing ? <RemoveDataPanel participant={removing} onClose={() => setRemoving(null)} /> : null}
        {editing ? (
          <ParticipantForm
            key={editing}
            participant={editingParticipant ?? null}
            platforms={platforms.data}
            onClose={() => setEditing(null)}
          />
        ) : null}
      </div>
    );
  };

  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      {content()}
    </>
  );
}

const identityKinds = Object.keys(identityKindLabels) as PlatformIdentityKind[];

function ParticipantForm({
  participant,
  platforms,
  onClose,
}: {
  participant: Participant | null;
  platforms: Platform[];
  onClose: () => void;
}) {
  const queryClient = useQueryClient();
  const refresh = () => queryClient.invalidateQueries({ queryKey: keys.participants });
  const [displayName, setDisplayName] = useState(participant?.displayName ?? '');
  const [fullName, setFullName] = useState(participant?.fullName ?? '');
  const [status, setStatus] = useState<ParticipantStatus>(participant?.status ?? 'Active');
  const [adminNotes, setAdminNotes] = useState(participant?.adminNotes ?? '');
  const [isDemo, setIsDemo] = useState(participant?.isDemo ?? false);
  const [platformIds, setPlatformIds] = useState<string[]>(participant?.platformIds ?? []);
  const [identities, setIdentities] = useState<PlatformIdentity[]>(participant?.identities ?? []);

  // Pro Clubs (DP-58): the player may be in several teams; R1 keeps him in one championship per modality. A team that
  // is not registered yet can be typed here and is created on save (useful before the captain link exists).
  const teams = useTeams();
  const members = useTeamMembers();
  const versions = useGameVersions();
  const currentMembers = useMemo(
    () => (participant ? (members.data ?? []).filter((m) => m.participantId === participant.id) : []),
    [members.data, participant],
  );
  const currentTeamIds = currentMembers.map((m) => m.teamId);
  const [proTeamIds, setProTeamIds] = useState<string[] | null>(null);
  const [proPosition, setProPosition] = useState<PlayerPosition | null>(null);
  const [newTeamName, setNewTeamName] = useState('');
  const [newTeams, setNewTeams] = useState<string[]>([]);
  const selectedTeamIds = proTeamIds ?? currentTeamIds;
  const selectedPosition = proPosition ?? currentMembers[0]?.position ?? 'Forward';
  const teamOptions = (teams.data ?? []).filter(
    (t) => (!t.isArchived && t.isDemo === isDemo) || currentTeamIds.includes(t.id),
  );
  const toggleTeam = (id: string, on: boolean) =>
    setProTeamIds(on ? [...selectedTeamIds, id] : selectedTeamIds.filter((x) => x !== id));
  const addNewTeam = () => {
    const name = newTeamName.trim();
    const taken = (teams.data ?? []).some((t) => t.name.toLowerCase() === name.toLowerCase());
    if (name.length < 2 || taken || newTeams.includes(name)) return;
    setNewTeams([...newTeams, name]);
    setNewTeamName('');
  };
  const leadership = currentMembers.filter((m) => m.role !== 'Player');
  const teamName = (id: string) => (teams.data ?? []).find((t) => t.id === id)?.name ?? 'time';

  // Ultimate Team of a new player: filled in here and saved together (existing players use the section below).
  const [utVersionId, setUtVersionId] = useState('');
  const [utName, setUtName] = useState('');
  const [utCrest, setUtCrest] = useState<File | null>(null);
  const utVersion = utVersionId || versions.data?.[0]?.id || '';

  const [photoFile, setPhotoFile] = useState<File | null>(null);
  const [removePhoto, setRemovePhoto] = useState(false);
  const photoPreview = useMemo(() => (photoFile ? URL.createObjectURL(photoFile) : null), [photoFile]);
  const shownPhoto = photoPreview ?? (removePhoto ? null : publicDataUrl(participant?.photoUrl));

  // One save for everything (data + photo); the modal closes when it succeeds.
  const save = useMutation({
    meta: { success: participant ? 'saved' : 'created' },
    mutationFn: async () => {
      const json = {
        displayName,
        fullName: fullName || null,
        status,
        adminNotes: adminNotes || null,
        isDemo,
        platformIds,
        identities,
      };
      const saved = participant
        ? await apiFetch<Participant>(`/api/participants/${participant.id}`, { method: 'PUT', json })
        : await apiFetch<Participant>('/api/participants', { method: 'POST', json });
      if (photoFile) await uploadFile<Participant>(`/api/participants/${saved.id}/photo`, photoFile);
      else if (removePhoto && participant?.photoUrl)
        await apiFetch<Participant>(`/api/participants/${saved.id}/photo`, { method: 'DELETE' });
      if (!participant && utName.trim() && utVersion) {
        const base = `/api/participants/${saved.id}/ultimate-teams/${utVersion}`;
        await apiFetch<UltimateTeam>(`${base}/`, { method: 'PUT', json: { name: utName } });
        if (utCrest) await uploadFile<UltimateTeam>(`${base}/crest`, utCrest);
      }
      // Teams typed here are created first (sigla from the name, platform of the player), then linked.
      const created: string[] = [];
      for (const name of newTeams) {
        const team = await apiFetch<{ id: string }>('/api/teams', {
          method: 'POST',
          json: {
            name,
            shortName: shortNameOf(name),
            primaryColor: '#C9A45C',
            secondaryColor: null,
            platformId: platformIds[0] ?? null,
            isDemo,
          },
        });
        created.push(team.id);
      }
      const wanted = [...selectedTeamIds, ...created];
      const teamsChanged =
        wanted.length !== currentTeamIds.length || wanted.some((id) => !currentTeamIds.includes(id));
      const positionChanged = currentMembers.length > 0 && selectedPosition !== currentMembers[0]?.position;
      if (teamsChanged || positionChanged)
        await apiFetch<unknown>(`/api/participants/${saved.id}/pro-clubs`, {
          method: 'PUT',
          json: { teamIds: wanted, position: selectedPosition },
        });
      return saved;
    },
    onSuccess: async () => {
      await Promise.all([
        refresh(),
        queryClient.invalidateQueries({ queryKey: keys.teamMembers }),
        queryClient.invalidateQueries({ queryKey: keys.teams }),
        queryClient.invalidateQueries({ queryKey: keys.ultimateTeams }),
      ]);
      onClose();
    },
    // A failure after the player was created (team or crest) must still show the new player in the list.
    onError: () => refresh(),
  });

  const updateIdentity = (index: number, change: Partial<PlatformIdentity>) =>
    setIdentities((current) =>
      current.map((identity, i) => (i === index ? { ...identity, ...change } : identity)),
    );

  return (
    <Panel
      title={participant ? `Editar ${participant.displayName}` : 'Novo participante'}
      onClose={onClose}
      size="lg"
    >
      <div className="mb-6 flex items-center gap-4">
        <Avatar name={displayName || '?'} src={shownPhoto} className="size-16" />
        <div className="flex flex-col gap-1">
          <label className="text-sm font-medium" htmlFor="part-photo">
            <Hint label="Foto">PNG, JPEG ou WebP até 5 MB. Aparece no site público e no sorteio.</Hint>
          </label>
          <input
            id="part-photo"
            type="file"
            accept="image/png,image/jpeg,image/webp"
            className="text-sm text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-700 file:px-3 file:py-1.5 file:text-ivory"
            onChange={(e) => {
              setPhotoFile(e.target.files?.[0] ?? null);
              setRemovePhoto(false);
            }}
          />
          {shownPhoto ? (
            <Button
              variant="ghost"
              className="self-start px-0 py-0 text-xs"
              onClick={() => {
                setPhotoFile(null);
                setRemovePhoto(true);
              }}
            >
              Remover foto
            </Button>
          ) : null}
        </div>
      </div>

      <form
        className="flex flex-col gap-4"
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Field
          label="Nome de exibição (público)"
          htmlFor="part-display"
          error={fieldError(save.error, 'displayName')}
        >
          <TextInput id="part-display" value={displayName} onChange={(e) => setDisplayName(e.target.value)} />
        </Field>
        <Field label="Nome completo (privado)" htmlFor="part-full" error={fieldError(save.error, 'fullName')}>
          <TextInput id="part-full" value={fullName} onChange={(e) => setFullName(e.target.value)} />
        </Field>
        <Field label="Status (privado)" htmlFor="part-status" hint="Não aparece no site público.">
          <Select
            id="part-status"
            value={status}
            onChange={(e) => setStatus(e.target.value as ParticipantStatus)}
          >
            {Object.entries(participantStatusLabels).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </Select>
        </Field>

        <fieldset className="flex flex-col gap-2 rounded-lg border border-charcoal-700 p-3">
          <legend className="px-1 text-sm font-medium">Plataformas em que joga (público)</legend>
          <div className="grid grid-cols-2 gap-1">
            {platforms
              .filter((p) => p.isActive || platformIds.includes(p.id))
              .map((platform) => (
                <Checkbox
                  key={platform.id}
                  id={`part-pl-${platform.id}`}
                  label={platform.name}
                  checked={platformIds.includes(platform.id)}
                  onChange={(e) =>
                    setPlatformIds((current) =>
                      e.target.checked
                        ? [...current, platform.id]
                        : current.filter((id) => id !== platform.id),
                    )
                  }
                />
              ))}
          </div>
        </fieldset>

        <fieldset className="flex flex-col gap-3 rounded-lg border border-charcoal-700 p-3">
          <legend className="px-1 text-sm font-medium">Identidades de plataforma</legend>
          <p className="text-xs text-charcoal-400">
            Privadas por padrão. Só aparecem no site se o participante autorizar.
          </p>
          {identities.map((identity, index) => (
            <div key={index} className="flex flex-col gap-2 rounded-lg bg-charcoal-900 p-3">
              <div className="grid grid-cols-[9rem_1fr_auto] gap-2">
                <Select
                  aria-label={`Tipo da identidade ${index + 1}`}
                  value={identity.kind}
                  onChange={(e) => updateIdentity(index, { kind: e.target.value as PlatformIdentityKind })}
                >
                  {identityKinds.map((kind) => (
                    <option key={kind} value={kind}>
                      {identityKindLabels[kind]}
                    </option>
                  ))}
                </Select>
                <TextInput
                  aria-label={`Identificador ${index + 1}`}
                  aria-invalid={fieldError(save.error, `identities[${index}].value`) ? true : undefined}
                  value={identity.value}
                  onChange={(e) => updateIdentity(index, { value: e.target.value })}
                />
                <Button
                  variant="ghost"
                  aria-label={`Remover identidade ${index + 1}`}
                  onClick={() => setIdentities((current) => current.filter((_, i) => i !== index))}
                >
                  <Trash2 aria-hidden="true" className="size-4" />
                </Button>
              </div>
              <Checkbox
                id={`part-consent-${index}`}
                label="Participante autoriza publicar no site"
                checked={identity.publicConsent}
                onChange={(e) => updateIdentity(index, { publicConsent: e.target.checked })}
              />
              {fieldError(save.error, `identities[${index}].value`) ? (
                <p role="alert" className="text-xs text-danger">
                  {fieldError(save.error, `identities[${index}].value`)}
                </p>
              ) : null}
            </div>
          ))}
          <div>
            <Button
              variant="outline"
              onClick={() =>
                setIdentities((current) => [...current, { kind: 'Psn', value: '', publicConsent: false }])
              }
            >
              <Plus aria-hidden="true" className="size-4" /> Adicionar identidade
            </Button>
          </div>
        </fieldset>

        <fieldset className="flex flex-col gap-3 rounded-lg border border-charcoal-700 p-3">
          <legend className="px-1 text-sm font-medium">
            <Hint label="Pro Clubs">
              O jogador pode estar em mais de um time, mas joga só um campeonato por modalidade (R1). Ao
              inscrever o time num campeonato, o elenco atual (com capitão e vice) é copiado para ele.
            </Hint>
          </legend>
          <div className="flex flex-col gap-2" data-testid="pro-teams">
            {teamOptions.length === 0 && newTeams.length === 0 ? (
              <p className="text-sm text-charcoal-400">
                Nenhum time de Pro Clubs cadastrado. Digite um abaixo.
              </p>
            ) : null}
            <div className="flex flex-wrap gap-x-4 gap-y-2">
              {teamOptions.map((t) => (
                <Checkbox
                  key={t.id}
                  id={`part-pro-${t.id}`}
                  label={t.name}
                  checked={selectedTeamIds.includes(t.id)}
                  onChange={(e) => toggleTeam(t.id, e.target.checked)}
                />
              ))}
              {newTeams.map((name) => (
                <span key={name} className="flex items-center gap-1 text-sm">
                  <Badge>Novo</Badge> {name}
                  <Button
                    variant="ghost"
                    aria-label={`Remover novo time ${name}`}
                    onClick={() => setNewTeams(newTeams.filter((n) => n !== name))}
                  >
                    <Trash2 aria-hidden="true" className="size-4" />
                  </Button>
                </span>
              ))}
            </div>
          </div>
          <div className="grid items-end gap-3 sm:grid-cols-[minmax(0,1fr)_auto_12rem]">
            <Field
              label={
                <Hint label="Novo time">
                  Cria o time ao salvar, com sigla tirada do nome. Escudo e cores depois.
                </Hint>
              }
              htmlFor="part-pro-new"
              error={fieldError(save.error, 'name') ?? fieldError(save.error, 'teamIds')}
            >
              <TextInput
                id="part-pro-new"
                value={newTeamName}
                maxLength={60}
                placeholder="Nome do time"
                onChange={(e) => setNewTeamName(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter') {
                    e.preventDefault();
                    addNewTeam();
                  }
                }}
              />
            </Field>
            <Button variant="outline" onClick={addNewTeam} disabled={newTeamName.trim().length < 2}>
              <Plus aria-hidden="true" className="size-4" /> Adicionar
            </Button>
            <Field label="Posição" htmlFor="part-pro-position">
              <Select
                id="part-pro-position"
                value={selectedPosition}
                disabled={selectedTeamIds.length === 0 && newTeams.length === 0}
                onChange={(e) => setProPosition(e.target.value as PlayerPosition)}
              >
                {(Object.keys(positionLabels) as PlayerPosition[]).map((p) => (
                  <option key={p} value={p}>
                    {positionLabels[p]}
                  </option>
                ))}
              </Select>
            </Field>
          </div>
          {leadership.length > 0 ? (
            <p className="text-xs text-charcoal-400">
              {leadership
                .map((m) => `${m.role === 'Captain' ? 'Capitão' : 'Vice'} do ${teamName(m.teamId)}`)
                .join(' · ')}
              . Troque em Clubes e times › Pro Clubs.
            </p>
          ) : null}
        </fieldset>

        {participant ? null : (
          <fieldset className="flex flex-col gap-3 rounded-lg border border-charcoal-700 p-3">
            <legend className="px-1 text-sm font-medium">
              <Hint label="Ultimate Team">
                Opcional. Um time por versão do jogo; só quem tem time na versão entra em campeonatos Ultimate
                Team. Sem escudo, mostra as iniciais.
              </Hint>
            </legend>
            <div className="grid gap-3 sm:grid-cols-2">
              <Field label="Versão" htmlFor="part-ut-version">
                <Select
                  id="part-ut-version"
                  value={utVersion}
                  onChange={(e) => setUtVersionId(e.target.value)}
                >
                  {(versions.data ?? []).map((v) => (
                    <option key={v.id} value={v.id}>
                      {v.name}
                    </option>
                  ))}
                </Select>
              </Field>
              <Field label="Nome do time" htmlFor="part-ut-name" error={fieldError(save.error, 'name')}>
                <TextInput
                  id="part-ut-name"
                  maxLength={40}
                  value={utName}
                  onChange={(e) => setUtName(e.target.value)}
                />
              </Field>
            </div>
            <label className="text-sm font-medium" htmlFor="part-ut-crest">
              Escudo do time
            </label>
            <input
              id="part-ut-crest"
              type="file"
              accept="image/png,image/jpeg,image/webp"
              disabled={!utName.trim()}
              className="text-xs text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-700 file:px-3 file:py-1 file:text-ivory"
              onChange={(e) => setUtCrest(e.target.files?.[0] ?? null)}
            />
          </fieldset>
        )}

        <Field
          label="Observações (privado)"
          htmlFor="part-notes"
          error={fieldError(save.error, 'adminNotes')}
        >
          <TextArea id="part-notes" value={adminNotes} onChange={(e) => setAdminNotes(e.target.value)} />
        </Field>
        <Checkbox
          id="part-demo"
          label="Participante de demonstração (nunca publicado)"
          checked={isDemo}
          onChange={(e) => setIsDemo(e.target.checked)}
        />
        <ErrorMessage error={save.error} />
        <Button type="submit" disabled={save.isPending}>
          {participant ? 'Salvar participante' : 'Criar participante'}
        </Button>
      </form>
      {participant ? <UltimateTeams participantId={participant.id} /> : null}
      {participant ? <TeamHistoryList participantId={participant.id} /> : null}
    </Panel>
  );
}

/**
 * D13: the player's Ultimate Team per game version (name + crest; monogram when there is no crest). Saved on its
 * own, apart from the participant form, since each team has its own crest upload.
 */
function UltimateTeams({ participantId }: { participantId: string }) {
  const teams = useUltimateTeams();
  const versions = useGameVersions();
  const mine = (teams.data ?? []).filter((t) => t.participantId === participantId);
  const free = (versions.data ?? []).filter((v) => !mine.some((t) => t.gameVersionId === v.id));
  const [versionId, setVersionId] = useState('');
  const selected = versionId || free[0]?.id || '';
  return (
    <section
      className="mt-6 flex flex-col gap-3 rounded-lg border border-charcoal-700 p-3"
      aria-label="Times Ultimate Team"
    >
      <h3 className="text-sm font-medium">
        <Hint label="Times Ultimate Team">
          Um time por versão do jogo. Aparece no site nos campeonatos Ultimate Team. Sem escudo, mostra as
          iniciais.
        </Hint>
      </h3>
      {teams.isError ? <ErrorMessage error={teams.error} /> : null}
      {mine.map((team) => (
        <UltimateTeamRow
          key={team.id}
          participantId={participantId}
          versionId={team.gameVersionId}
          team={team}
        />
      ))}
      {free.length > 0 ? (
        <div className="flex flex-col gap-2 rounded-lg bg-charcoal-900 p-3">
          <Field label="Versão" htmlFor={`ut-new-version-${participantId}`}>
            <Select
              id={`ut-new-version-${participantId}`}
              value={selected}
              onChange={(e) => setVersionId(e.target.value)}
            >
              {free.map((v) => (
                <option key={v.id} value={v.id}>
                  {v.name}
                </option>
              ))}
            </Select>
          </Field>
          <UltimateTeamRow key={selected} participantId={participantId} versionId={selected} team={null} />
        </div>
      ) : null}
    </section>
  );
}

function UltimateTeamRow({
  participantId,
  versionId,
  team,
}: {
  participantId: string;
  versionId: string;
  team: UltimateTeam | null;
}) {
  const queryClient = useQueryClient();
  const refresh = () => queryClient.invalidateQueries({ queryKey: keys.ultimateTeams });
  const base = `/api/participants/${participantId}/ultimate-teams/${versionId}`;
  const [name, setName] = useState(team?.name ?? '');
  const [crest, setCrest] = useState<File | null>(null);
  const id = `ut-${participantId}-${versionId}`;

  const save = useMutation({
    meta: { success: team ? 'saved' : 'created' },
    mutationFn: async () => {
      let saved = await apiFetch<UltimateTeam>(`${base}/`, { method: 'PUT', json: { name } });
      if (crest) saved = await uploadFile<UltimateTeam>(`${base}/crest`, crest);
      return saved;
    },
    onSuccess: async () => {
      setCrest(null);
      if (!team) setName('');
      await refresh();
    },
  });
  const removeCrest = useMutation({
    meta: { success: 'saved' },
    mutationFn: () => apiFetch<UltimateTeam>(`${base}/crest`, { method: 'DELETE' }),
    onSuccess: refresh,
  });
  const remove = useMutation({
    meta: { success: 'deleted' },
    mutationFn: () => apiFetch<unknown>(`${base}/`, { method: 'DELETE' }),
    onSuccess: refresh,
  });

  return (
    <form
      className="grid items-end gap-2 sm:grid-cols-[auto_1fr_auto]"
      noValidate
      onSubmit={(e) => {
        e.preventDefault();
        save.mutate();
      }}
    >
      <Avatar name={name || '?'} src={publicDataUrl(team?.crestPath)} className="size-12" />
      <div className="flex flex-col gap-2">
        <Field
          label={team ? team.gameVersion : 'Nome do time'}
          htmlFor={`${id}-name`}
          error={fieldError(save.error, 'name')}
        >
          <TextInput
            id={`${id}-name`}
            maxLength={40}
            value={name}
            onChange={(e) => setName(e.target.value)}
          />
        </Field>
        <label className="sr-only" htmlFor={`${id}-crest`}>
          Escudo
        </label>
        <input
          id={`${id}-crest`}
          type="file"
          accept="image/png,image/jpeg,image/webp"
          className="text-xs text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-700 file:px-3 file:py-1 file:text-ivory"
          onChange={(e) => setCrest(e.target.files?.[0] ?? null)}
        />
        {/* No local preview: the crest is shown after the server re-encodes it (safe upload flow). */}
        {crest ? (
          <p className="text-xs text-charcoal-400">Escudo escolhido; aparece depois de salvar.</p>
        ) : null}
        <ErrorMessage error={save.error ?? removeCrest.error ?? remove.error} />
      </div>
      <div className="flex gap-1">
        <Button type="submit" disabled={save.isPending || !name.trim()}>
          {team ? 'Salvar' : 'Adicionar'}
        </Button>
        {team?.crestPath ? (
          <Button variant="ghost" onClick={() => removeCrest.mutate()} disabled={removeCrest.isPending}>
            Tirar escudo
          </Button>
        ) : null}
        {team ? (
          <Button
            variant="ghost"
            aria-label={`Remover time ${team.name}`}
            onClick={() => remove.mutate()}
            disabled={remove.isPending}
          >
            <Trash2 aria-hidden="true" className="size-4" />
          </Button>
        ) : null}
      </div>
    </form>
  );
}

/** Pro Clubs team of the player, with its crest (initials when there is none). */
function ProClubsBadge({ team }: { team: Team | undefined }) {
  if (!team) return null;
  return (
    <Badge className="flex items-center gap-1" title="Time de Pro Clubs">
      <Avatar name={team.name} src={publicDataUrl(team.crestPath)} className="size-4 text-[8px]" />
      {team.name}
    </Badge>
  );
}

interface DuplicatePair {
  keepId: string;
  keepName: string;
  duplicateId: string;
  duplicateName: string;
  reasons: string[];
  blocker: string | null;
}

/**
 * R6 (D21): records that look like the same person. "Unificar" keeps the record with history and archives the other
 * one, moving identities, platforms, Ultimate Teams, Pro Clubs team and registrations not frozen yet (audited).
 */
function DuplicatesPanel() {
  const queryClient = useQueryClient();
  const [confirming, setConfirming] = useState<DuplicatePair | null>(null);
  const duplicates = useQuery({
    queryKey: ['participant-duplicates'],
    queryFn: () => apiFetch<DuplicatePair[]>('/api/participants/duplicates'),
  });
  const merge = useMutation({
    meta: { success: 'saved' },
    mutationFn: (pair: DuplicatePair) =>
      apiFetch<{ merged: boolean }>(`/api/participants/${pair.keepId}/merge`, {
        method: 'POST',
        json: { duplicateId: pair.duplicateId },
      }),
    onSuccess: async () => {
      setConfirming(null);
      await queryClient.invalidateQueries({ queryKey: ['participant-duplicates'] });
      await queryClient.invalidateQueries({ queryKey: ['participants'] });
      await queryClient.invalidateQueries({ queryKey: ['seasons'] });
    },
  });
  if (!duplicates.data || duplicates.data.length === 0) return null;
  return (
    <Card className="flex flex-col gap-3 border-gold-700/60" data-testid="duplicates">
      <p className="font-display font-semibold">Possíveis cadastros duplicados</p>
      <p className="text-sm text-charcoal-300">
        Uma pessoa deve ter um único cadastro. Confira e unifique: o cadastro com histórico fica, o outro é
        arquivado.
      </p>
      <ul className="flex flex-col gap-2">
        {duplicates.data.map((pair) => (
          <li
            key={`${pair.keepId}-${pair.duplicateId}`}
            className="flex flex-wrap items-center justify-between gap-2 rounded-lg bg-charcoal-900 px-3 py-2"
          >
            <div>
              <p className="font-medium">
                {pair.keepName} <span className="text-charcoal-400">×</span> {pair.duplicateName}
              </p>
              <p className="text-xs text-charcoal-400">{pair.reasons.join(' · ')}</p>
              {pair.blocker ? (
                <p className="text-xs text-danger">
                  Não dá para unificar: {pair.duplicateName} {pair.blocker}
                </p>
              ) : null}
            </div>
            {pair.blocker ? null : (
              <Button variant="outline" onClick={() => setConfirming(pair)}>
                Unificar
              </Button>
            )}
          </li>
        ))}
      </ul>
      {confirming ? (
        <Panel title="Unificar cadastros" onClose={() => setConfirming(null)}>
          <div className="flex flex-col gap-4">
            <p className="text-sm">
              <strong>{confirming.duplicateName}</strong> será arquivado e tudo dele passa para{' '}
              <strong>{confirming.keepName}</strong>. A ação fica registrada na auditoria.
            </p>
            <ErrorMessage error={merge.error} />
            <div className="flex justify-end gap-2">
              <Button variant="ghost" onClick={() => setConfirming(null)}>
                Cancelar
              </Button>
              <Button onClick={() => merge.mutate(confirming)} disabled={merge.isPending}>
                Unificar
              </Button>
            </div>
          </div>
        </Panel>
      ) : null}
    </Card>
  );
}

function FlaggedBadge({ term }: { term: string | null }) {
  if (!term) return null;
  return (
    <Badge className="border-warning text-warning" title={`Contém "${term}" (lista de nomes sinalizados)`}>
      Nome sinalizado
    </Badge>
  );
}

/**
 * E8 (LGPD, decided on 03/12/2026): removal on request anonymizes. The organizer types the name to confirm; the API
 * removes personal data, photo, identities, Ultimate Team names and crests, squad prints and submissions.
 */
function RemoveDataPanel({ participant, onClose }: { participant: Participant; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [typed, setTyped] = useState('');
  const remove = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<{ displayName: string }>(`/api/participants/${participant.id}/anonymize`, { method: 'POST' }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: keys.participants });
      await queryClient.invalidateQueries({ queryKey: keys.ultimateTeams });
      onClose();
    },
  });
  return (
    <Panel title={`Remover dados · ${participant.displayName}`} onClose={onClose}>
      <div className="flex flex-col gap-3 text-sm">
        <p>
          A pessoa vira &quot;Participante removido&quot;. Somem nome completo, observações, foto, IDs de
          jogo, plataformas, nomes e escudos dos times UT, prints de elenco e envios da fila. Placares,
          tabelas, estatísticas e títulos continuam. Não dá para desfazer; baixe os dados antes, se a pessoa
          pediu.
        </p>
        <Field label={`Digite "${participant.displayName}" para confirmar`} htmlFor="remove-confirm">
          <TextInput id="remove-confirm" value={typed} onChange={(e) => setTyped(e.target.value)} />
        </Field>
        <ErrorMessage error={remove.error} />
        <div className="flex justify-end gap-2">
          <Button variant="ghost" onClick={onClose}>
            Cancelar
          </Button>
          <Button
            variant="danger"
            disabled={typed.trim() !== participant.displayName || remove.isPending}
            onClick={() => remove.mutate()}
          >
            Remover dados
          </Button>
        </div>
      </div>
    </Panel>
  );
}

/** Sigla of a team typed in the player form: letters and digits of the name, without accents, 2 to 5 characters. */
function shortNameOf(name: string): string {
  const clean = name
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toUpperCase()
    .replace(/[^A-Z0-9 ]/g, '');
  const words = clean.split(' ').filter(Boolean);
  const initials = words.length > 1 ? words.map((w) => w[0]).join('') : '';
  const code = (initials.length >= 3 ? initials : clean.replace(/ /g, '')).slice(0, 3);
  return code.length >= 2 ? code : 'TIM';
}
