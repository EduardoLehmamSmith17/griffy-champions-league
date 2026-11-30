import { useMemo, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Archive, ArchiveRestore, Plus, Trash2 } from 'lucide-react';
import { identityKindLabels } from '@griffy/contracts';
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
import { keys, useParticipants, usePlatforms } from '../queries';
import {
  participantStatusLabels,
  type Participant,
  type ParticipantStatus,
  type Platform,
  type PlatformIdentity,
  type PlatformIdentityKind,
} from '../types';

export function ParticipantsPage({ page }: { page: AdminPage }) {
  const participants = useParticipants();
  const platforms = usePlatforms();
  const [editing, setEditing] = useState<string | 'new' | null>(null);
  const [showArchived, setShowArchived] = useState(false);
  const queryClient = useQueryClient();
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
                      {participant.status !== 'Active' ? (
                        <Badge>{participantStatusLabels[participant.status]}</Badge>
                      ) : null}
                      {participant.isDemo ? (
                        <Badge className="border-warning text-warning">Demonstração</Badge>
                      ) : null}
                      {participant.isArchived ? (
                        <Badge className="border-charcoal-600 text-charcoal-300">Arquivado</Badge>
                      ) : null}
                    </div>
                  </div>
                  <Button variant="ghost" onClick={() => setEditing(participant.id)}>
                    Editar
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
      return saved;
    },
    onSuccess: async () => {
      await refresh();
      onClose();
    },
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
    </Panel>
  );
}
