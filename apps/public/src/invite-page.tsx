import { useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  identityKindLabels,
  identityKindSchema,
  playerPositionSchema,
  positionLabels,
  REGISTRATION_TERMS_VERSION,
  receiptStatusLabels,
  seasonSchedule,
  type IdentityKind,
  type InviteClaims,
  type PlayerPosition,
  type PublicMatch,
  type PublicSeason,
  type PublicTeam,
  type Receipt,
  type StatusResponse,
} from '@griffy/contracts';
import { Badge, Button, Card, Checkbox, EmptyState, Field, PageHeader, Select, TextInput } from '@griffy/ui';
import { useManifest, useMatches, useNames, useSeasons, useTeams } from './data';
import {
  ACCEPTED_IMAGES,
  checkInOpen,
  createPlayerLink,
  decodeInvite,
  fetchStatus,
  InviteError,
  MAX_IMAGE_BYTES,
  sendSubmission,
  sendUpload,
  tokenFromHash,
} from './invite-api';
import { useTurnstile } from './turnstile';

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  day: '2-digit',
  month: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
});

const kindTitles: Record<InviteClaims['kind'], string> = {
  captain: 'Link do capitão',
  player: 'Inscrição de jogador',
  competitor: 'Link do participante',
};

/** Seconds-level clock for deadlines and the check-in window (refreshed every 30 seconds). */
function useNow() {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    const id = window.setInterval(() => setNow(new Date()), 30_000);
    return () => window.clearInterval(id);
  }, []);
  return now;
}

function useHashToken() {
  const [token, setToken] = useState(() => tokenFromHash(window.location.hash));
  useEffect(() => {
    const onChange = () => setToken(tokenFromHash(window.location.hash));
    window.addEventListener('hashchange', onChange);
    return () => window.removeEventListener('hashchange', onChange);
  }, []);
  return token;
}

interface Scope {
  inboxUrl: string;
  token: string;
  claims: InviteClaims;
  human: ReturnType<typeof useTurnstile>;
  refresh: () => Promise<void>;
}

/** MVP 2 (M7/M8): captain, player and participant pages reached through a signed link. */
export function InvitePage() {
  const token = useHashToken();
  const manifest = useManifest();
  const publicWrite = manifest.data?.publicWrite;
  const claims = decodeInvite(token);
  const now = useNow();
  const human = useTurnstile(publicWrite?.turnstileSiteKey);
  const queryClient = useQueryClient();
  const name = useNames();
  const status = useQuery({
    queryKey: ['invite-status', token],
    queryFn: () => fetchStatus(publicWrite?.inboxUrl ?? '', token),
    enabled: Boolean(publicWrite && claims),
    retry: (count, error) => !(error instanceof InviteError && error.code === 'unauthorized') && count < 2,
    refetchInterval: 60_000,
  });

  if (manifest.isPending) {
    return (
      <p className="text-sm text-charcoal-300" role="status">
        Carregando…
      </p>
    );
  }
  if (!publicWrite) {
    return (
      <>
        <PageHeader title="Envios pelo site" />
        <EmptyState
          title="Envios pelo site desativados"
          description="O organizador ainda não abriu os envios. Fale com ele."
        />
      </>
    );
  }
  if (!claims || claims.exp * 1000 <= now.getTime()) {
    return <InvalidLink />;
  }
  if (status.error instanceof InviteError && status.error.code === 'unauthorized') {
    return <InvalidLink />;
  }

  const scope: Scope = {
    inboxUrl: publicWrite.inboxUrl,
    token,
    claims,
    human,
    refresh: () => queryClient.invalidateQueries({ queryKey: ['invite-status', token] }),
  };

  return (
    <>
      <PageHeader
        eyebrow={kindTitles[claims.kind]}
        title={name(claims.team)}
        description={`Link válido até ${dateTime.format(new Date(claims.exp * 1000))}. Não compartilhe com quem não é do time.`}
      />
      <div className="flex flex-col gap-4" data-testid="invite-page" data-kind={claims.kind}>
        {status.isPending ? (
          <p className="text-sm text-charcoal-300" role="status">
            Verificando o link…
          </p>
        ) : null}
        {status.error && !(status.error instanceof InviteError && status.error.code === 'unauthorized') ? (
          <p role="alert" className="text-sm text-danger">
            {status.error.message}
          </p>
        ) : null}
        {status.data ? <InviteSections scope={scope} status={status.data} now={now} /> : null}
      </div>
    </>
  );
}

function InvalidLink() {
  return (
    <>
      <PageHeader title="Link inválido" />
      <EmptyState
        title="Este link não vale mais"
        description="Ele pode ter vencido ou sido revogado. Peça um novo ao organizador ou ao capitão."
      />
    </>
  );
}

function InviteSections({ scope, status, now }: { scope: Scope; status: StatusResponse; now: Date }) {
  const seasons = useSeasons();
  const teams = useTeams();
  const season = seasons.data?.seasons.find((s) => s.id === scope.claims.season) ?? null;
  const team = teams.data?.teams.find((t) => t.id === scope.claims.team) ?? null;
  const { kind } = scope.claims;
  const closesAt = status.registrationClosesAt;
  const registrationOpen = closesAt === null || now.getTime() < closesAt;

  return (
    <>
      {season ? (
        <p className="text-sm text-charcoal-300">
          {season.name} · {season.edition}
        </p>
      ) : null}
      {kind !== 'competitor' ? (
        <Section title={kind === 'captain' ? 'Cadastrar jogador' : 'Sua inscrição'}>
          {closesAt !== null && registrationOpen ? (
            <p className="text-xs text-charcoal-400" data-testid="registration-deadline">
              Inscrições até {dateTime.format(new Date(closesAt))}.
            </p>
          ) : null}
          {registrationOpen ? (
            <RegistrationForm scope={scope} team={team} />
          ) : (
            <p className="text-sm text-warning" role="status" data-testid="registration-closed">
              Inscrições encerradas. Fale com o organizador.
            </p>
          )}
        </Section>
      ) : null}
      {kind === 'captain' ? (
        <>
          <SquadStatus receipts={status.receipts} team={team} seasonId={scope.claims.season} />
          <Section title="Link dos jogadores">
            <PlayerLinkForm scope={scope} />
          </Section>
          <Section title="Dados do time">
            <TeamProfileForm scope={scope} team={team} />
            <CrestForm scope={scope} />
          </Section>
        </>
      ) : null}
      {kind !== 'player' && season ? (
        <MatchesSection scope={scope} season={season} team={team} now={now} />
      ) : null}
      <Section title="Seus envios">
        <ReceiptList receipts={status.receipts} />
      </Section>
      <Card className="flex flex-col gap-2">
        <p className="text-xs text-charcoal-400">Verificação anti-robô (exigida em cada envio).</p>
        {scope.human.element}
      </Card>
    </>
  );
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Card className="flex flex-col gap-3">
      <h2 className="font-display text-lg font-semibold">{title}</h2>
      {children}
    </Card>
  );
}

/** Send with the current Turnstile token, reset it, refresh the receipts. */
function useSend<T>(scope: Scope, send: (turnstileToken: string, value: T) => Promise<unknown>) {
  return useMutation({
    mutationFn: async (value: T) => {
      const turnstileToken = scope.human.token;
      if (!turnstileToken) throw new InviteError('turnstile');
      try {
        return await send(turnstileToken, value);
      } finally {
        scope.human.reset();
      }
    },
    onSuccess: () => scope.refresh(),
  });
}

function Feedback({
  mutation,
  success,
}: {
  mutation: { error: Error | null; isSuccess: boolean };
  success: string;
}) {
  if (mutation.error) {
    return (
      <p role="alert" className="text-sm text-danger">
        {mutation.error.message}
      </p>
    );
  }
  return mutation.isSuccess ? (
    <p role="status" className="text-sm text-success">
      {success}
    </p>
  ) : null;
}

function RegistrationForm({ scope, team }: { scope: Scope; team: PublicTeam | null }) {
  const [displayName, setDisplayName] = useState('');
  const [identityKind, setIdentityKind] = useState<IdentityKind>('EaId');
  const [gamertag, setGamertag] = useState('');
  const [platform, setPlatform] = useState(team?.platform.code ?? '');
  const [position, setPosition] = useState<PlayerPosition>('Midfielder');
  const [accepted, setAccepted] = useState(false);
  const send = useSend<null>(scope, (turnstileToken) =>
    sendSubmission(scope.inboxUrl, scope.token, turnstileToken, {
      kind: 'PlayerRegistration',
      seasonId: scope.claims.season,
      teamId: scope.claims.team,
      displayName: displayName.trim(),
      identityKind,
      gamertag: gamertag.trim(),
      platform: (team?.platform.code ?? platform).trim().toUpperCase(),
      position,
      acceptedTerms: true,
      termsVersion: REGISTRATION_TERMS_VERSION,
    }),
  );
  const submit = (e: FormEvent) => {
    e.preventDefault();
    send.mutate(null, {
      onSuccess: () => {
        setDisplayName('');
        setGamertag('');
        setAccepted(false);
      },
    });
  };
  return (
    <form className="grid gap-3 sm:grid-cols-2" noValidate onSubmit={submit} data-testid="registration-form">
      <Field label="Nome no site" htmlFor="reg-name">
        <TextInput
          id="reg-name"
          maxLength={40}
          value={displayName}
          onChange={(e) => setDisplayName(e.target.value)}
          autoComplete="nickname"
        />
      </Field>
      <Field label="Tipo de ID" htmlFor="reg-kind">
        <Select
          id="reg-kind"
          value={identityKind}
          onChange={(e) => setIdentityKind(e.target.value as IdentityKind)}
        >
          {identityKindSchema.options.map((k) => (
            <option key={k} value={k}>
              {identityKindLabels[k]}
            </option>
          ))}
        </Select>
      </Field>
      <Field label="ID no jogo" htmlFor="reg-tag">
        <TextInput
          id="reg-tag"
          maxLength={40}
          value={gamertag}
          onChange={(e) => setGamertag(e.target.value)}
        />
      </Field>
      {team ? (
        <Field label="Plataforma" htmlFor="reg-platform">
          <TextInput id="reg-platform" value={team.platform.name} disabled />
        </Field>
      ) : (
        <Field label="Plataforma" htmlFor="reg-platform" hint="Ex.: PS5, XBOX, PC">
          <TextInput
            id="reg-platform"
            maxLength={20}
            value={platform}
            onChange={(e) => setPlatform(e.target.value.toUpperCase())}
          />
        </Field>
      )}
      <Field label="Posição" htmlFor="reg-position">
        <Select
          id="reg-position"
          value={position}
          onChange={(e) => setPosition(e.target.value as PlayerPosition)}
        >
          {playerPositionSchema.options.map((p) => (
            <option key={p} value={p}>
              {positionLabels[p]}
            </option>
          ))}
        </Select>
      </Field>
      <div className="flex flex-col gap-2 sm:col-span-2">
        <p className="text-xs text-charcoal-400">
          Usamos só o nome, o ID no jogo, a plataforma e a posição para organizar o campeonato. O nome e o ID
          podem aparecer no site. Você pode pedir a remoção ao organizador. Termos de{' '}
          {REGISTRATION_TERMS_VERSION}.
        </p>
        <Checkbox
          id="reg-terms"
          label="Li e aceito os termos de inscrição"
          checked={accepted}
          onChange={(e) => setAccepted(e.target.checked)}
        />
      </div>
      <div className="flex flex-col gap-2 sm:col-span-2">
        <Button
          type="submit"
          disabled={
            !accepted || send.isPending || displayName.trim().length < 2 || gamertag.trim().length < 2
          }
        >
          Enviar inscrição
        </Button>
        <Feedback mutation={send} success="Inscrição enviada. Aguarde a aprovação do organizador." />
      </div>
    </form>
  );
}

/** Squad status for the captain: approved players (published squad) and the pending or refused requests. */
function SquadStatus({
  receipts,
  team,
  seasonId,
}: {
  receipts: Receipt[];
  team: PublicTeam | null;
  seasonId: string;
}) {
  const name = useNames();
  const roster = team?.seasons.find((s) => s.seasonId === seasonId)?.roster ?? [];
  const requests = receipts.filter((r) => r.kind === 'PlayerRegistration' && r.status !== 'approved');
  return (
    <Section title="Elenco">
      {roster.length === 0 && requests.length === 0 ? (
        <p className="text-sm text-charcoal-300">Nenhum jogador ainda.</p>
      ) : null}
      <ul className="flex flex-col gap-2 text-sm" data-testid="squad-status">
        {roster.map((p) => (
          <li key={p.participantId} className="flex items-center justify-between gap-2">
            <span>
              {name(p.participantId)} · {positionLabels[p.position]}
            </span>
            <Badge className="border-success text-success">Apto</Badge>
          </li>
        ))}
        {requests.map((r) => (
          <li key={r.id} className="flex flex-col gap-1">
            <span className="flex items-center justify-between gap-2">
              <span>{r.label}</span>
              <Badge
                className={
                  r.status === 'rejected' ? 'border-danger text-danger' : 'border-warning text-warning'
                }
              >
                {r.status === 'rejected' ? 'Recusado' : 'Pendente'}
              </Badge>
            </span>
            {r.reason ? <span className="text-xs text-charcoal-400">Motivo: {r.reason}</span> : null}
          </li>
        ))}
      </ul>
    </Section>
  );
}

function ReceiptList({ receipts }: { receipts: Receipt[] }) {
  if (receipts.length === 0) return <p className="text-sm text-charcoal-300">Nenhum envio ainda.</p>;
  return (
    <ul className="flex flex-col divide-y divide-charcoal-800 text-sm" data-testid="receipts">
      {receipts.map((r) => (
        <li key={r.id} className="flex flex-col gap-1 py-2">
          <span className="flex flex-wrap items-center justify-between gap-2">
            <span>
              {r.label}{' '}
              <span className="text-xs text-charcoal-400">· {dateTime.format(new Date(r.createdAt))}</span>
            </span>
            <Badge
              className={
                r.status === 'approved'
                  ? 'border-success text-success'
                  : r.status === 'rejected'
                    ? 'border-danger text-danger'
                    : 'border-warning text-warning'
              }
            >
              {receiptStatusLabels[r.status]}
            </Badge>
          </span>
          {r.reason ? <span className="text-xs text-charcoal-400">Motivo: {r.reason}</span> : null}
        </li>
      ))}
    </ul>
  );
}

function PlayerLinkForm({ scope }: { scope: Scope }) {
  const [maxUses, setMaxUses] = useState('20');
  const [link, setLink] = useState<string | null>(null);
  const send = useSend(scope, (turnstileToken, uses: number) =>
    createPlayerLink(scope.inboxUrl, scope.token, turnstileToken, uses).then((created) => {
      setLink(`${window.location.origin}/convite#${created.token}`);
    }),
  );
  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm text-charcoal-300">
        Cada jogador faz a própria inscrição por este link. Ele vale até o fim do seu link de capitão.
      </p>
      <form
        className="flex flex-wrap items-end gap-2"
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          send.mutate(Math.min(40, Math.max(1, Number(maxUses) || 1)));
        }}
      >
        <Field label="Usos" htmlFor="link-uses">
          <TextInput
            id="link-uses"
            type="number"
            min={1}
            max={40}
            value={maxUses}
            onChange={(e) => setMaxUses(e.target.value)}
            className="w-24"
          />
        </Field>
        <Button type="submit" disabled={send.isPending}>
          Gerar link dos jogadores
        </Button>
      </form>
      {send.error ? (
        <p role="alert" className="text-sm text-danger">
          {send.error.message}
        </p>
      ) : null}
      {link ? (
        <div className="flex flex-col gap-2" data-testid="player-link">
          <TextInput
            readOnly
            value={link}
            aria-label="Link dos jogadores"
            onFocus={(e) => e.target.select()}
          />
          <div className="flex flex-wrap gap-2">
            <Button variant="outline" onClick={() => void navigator.clipboard.writeText(link)}>
              Copiar
            </Button>
            <a
              className="inline-flex items-center rounded-lg border border-charcoal-600 px-3 py-2 text-sm hover:text-gold-300"
              href={`https://wa.me/?text=${encodeURIComponent(`Inscrição no time: ${link}`)}`}
              target="_blank"
              rel="noopener noreferrer"
            >
              WhatsApp
            </a>
          </div>
        </div>
      ) : null}
    </div>
  );
}

function TeamProfileForm({ scope, team }: { scope: Scope; team: PublicTeam | null }) {
  const [name, setName] = useState(team?.name ?? '');
  const [shortName, setShortName] = useState(team?.shortName ?? '');
  const [primary, setPrimary] = useState(team?.primaryColor ?? '#C9A227');
  const [secondary, setSecondary] = useState(team?.secondaryColor ?? '');
  const send = useSend<null>(scope, (turnstileToken) =>
    sendSubmission(scope.inboxUrl, scope.token, turnstileToken, {
      kind: 'TeamProfile',
      seasonId: scope.claims.season,
      teamId: scope.claims.team,
      name: name.trim(),
      shortName: shortName.trim().toUpperCase(),
      primaryColor: primary.toUpperCase(),
      secondaryColor: secondary ? secondary.toUpperCase() : null,
    }),
  );
  return (
    <form
      className="grid gap-3 sm:grid-cols-2"
      noValidate
      data-testid="team-profile-form"
      onSubmit={(e) => {
        e.preventDefault();
        send.mutate(null);
      }}
    >
      <Field label="Nome do time" htmlFor="team-name">
        <TextInput id="team-name" maxLength={40} value={name} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label="Sigla" htmlFor="team-short" hint="2 a 5 letras ou números">
        <TextInput
          id="team-short"
          maxLength={5}
          value={shortName}
          onChange={(e) => setShortName(e.target.value.toUpperCase())}
        />
      </Field>
      <Field label="Cor principal" htmlFor="team-primary">
        <TextInput
          id="team-primary"
          type="color"
          value={primary}
          onChange={(e) => setPrimary(e.target.value)}
        />
      </Field>
      <Field label="Cor secundária" htmlFor="team-secondary" hint="Opcional">
        <div className="flex items-center gap-2">
          <TextInput
            id="team-secondary"
            type="color"
            value={secondary || '#FFFFFF'}
            onChange={(e) => setSecondary(e.target.value)}
          />
          {secondary ? (
            <Button variant="ghost" onClick={() => setSecondary('')}>
              Sem
            </Button>
          ) : null}
        </div>
      </Field>
      <div className="flex flex-col gap-2 sm:col-span-2">
        <Button type="submit" disabled={send.isPending}>
          Enviar dados do time
        </Button>
        <Feedback mutation={send} success="Dados enviados. O organizador vai revisar." />
      </div>
    </form>
  );
}

function ImageInput({ id, onFile }: { id: string; onFile: (file: File | null) => void }) {
  const [error, setError] = useState<string | undefined>();
  return (
    <Field label="Imagem (PNG, JPEG ou WebP)" htmlFor={id} error={error}>
      <TextInput
        id={id}
        type="file"
        accept={ACCEPTED_IMAGES}
        onChange={(e) => {
          const file = e.target.files?.[0] ?? null;
          if (file && (file.size > MAX_IMAGE_BYTES || !ACCEPTED_IMAGES.split(',').includes(file.type))) {
            setError('Use PNG, JPEG ou WebP de até 5 MB.');
            onFile(null);
            return;
          }
          setError(undefined);
          onFile(file);
        }}
      />
    </Field>
  );
}

function CrestForm({ scope }: { scope: Scope }) {
  const [file, setFile] = useState<File | null>(null);
  const send = useSend(scope, (turnstileToken, image: File) =>
    sendUpload(
      scope.inboxUrl,
      scope.token,
      turnstileToken,
      { kind: 'TeamCrest', seasonId: scope.claims.season, teamId: scope.claims.team },
      image,
    ),
  );
  return (
    <form
      className="flex flex-col gap-2"
      noValidate
      onSubmit={(e) => {
        e.preventDefault();
        if (file) send.mutate(file);
      }}
    >
      <ImageInput id="crest-file" onFile={setFile} />
      <Button type="submit" variant="outline" disabled={!file || send.isPending}>
        Enviar escudo
      </Button>
      <Feedback mutation={send} success="Escudo enviado. O organizador vai revisar." />
    </form>
  );
}

function MatchesSection({
  scope,
  season,
  team,
  now,
}: {
  scope: Scope;
  season: PublicSeason;
  team: PublicTeam | null;
  now: Date;
}) {
  const matches = useMatches();
  const schedule = seasonSchedule(season);
  const checkIn = schedule.checkInMinutes ?? 0;
  if (checkIn === 0 && !schedule.competitorResults) return null;
  const mine = (matches.data?.matches ?? []).filter(
    (m) =>
      m.seasonId === season.id &&
      m.state === 'Scheduled' &&
      (m.homeId === scope.claims.team || m.awayId === scope.claims.team),
  );
  return (
    <Section title="Seus jogos">
      {mine.length === 0 ? <p className="text-sm text-charcoal-300">Nenhum jogo pendente.</p> : null}
      <ul className="flex flex-col gap-4" data-testid="invite-matches">
        {mine.map((m) => (
          <MatchItem
            key={m.id}
            scope={scope}
            match={m}
            season={season}
            team={team}
            now={now}
            checkInMinutes={checkIn}
            toleranceMinutes={schedule.toleranceMinutes}
            results={schedule.competitorResults === true}
          />
        ))}
      </ul>
    </Section>
  );
}

function MatchItem({
  scope,
  match,
  season,
  team,
  now,
  checkInMinutes,
  toleranceMinutes,
  results,
}: {
  scope: Scope;
  match: PublicMatch;
  season: PublicSeason;
  team: PublicTeam | null;
  now: Date;
  checkInMinutes: number;
  toleranceMinutes: number;
  results: boolean;
}) {
  const name = useNames();
  const kickOff = match.scheduledAt ? new Date(match.scheduledAt) : null;
  const open = kickOff !== null && checkInOpen(kickOff, checkInMinutes, toleranceMinutes, now);
  const started = kickOff === null || now.getTime() >= kickOff.getTime();
  const checkIn = useSend<null>(scope, (turnstileToken) =>
    sendSubmission(scope.inboxUrl, scope.token, turnstileToken, {
      kind: 'CheckIn',
      seasonId: scope.claims.season,
      teamId: scope.claims.team,
      matchId: match.id,
    }),
  );
  return (
    <li className="flex flex-col gap-3 rounded-lg bg-charcoal-900 p-3" data-testid="invite-match">
      <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
        <span className="font-semibold">
          {name(match.homeId)} x {name(match.awayId)}
        </span>
        <span className="text-xs text-charcoal-400">
          {kickOff ? dateTime.format(kickOff) : 'Horário a definir'}
        </span>
      </div>
      {checkInMinutes > 0 ? (
        <div className="flex flex-wrap items-center gap-2">
          <Button
            variant="outline"
            disabled={!open || checkIn.isPending || checkIn.isSuccess}
            onClick={() => checkIn.mutate(null)}
          >
            Fazer check-in
          </Button>
          {!open && !checkIn.isSuccess ? (
            <span className="text-xs text-charcoal-400">
              {kickOff
                ? `Abre ${String(checkInMinutes)} min antes e fecha ${String(toleranceMinutes)} min depois do horário.`
                : 'Sem horário marcado.'}
            </span>
          ) : null}
          <Feedback mutation={checkIn} success="Check-in enviado." />
        </div>
      ) : null}
      {results && started ? <ResultForm scope={scope} match={match} season={season} team={team} /> : null}
    </li>
  );
}

interface SheetRow {
  played: boolean;
  goals: string;
  assists: string;
  goalkeeper: boolean;
}

function ResultForm({
  scope,
  match,
  season,
  team,
}: {
  scope: Scope;
  match: PublicMatch;
  season: PublicSeason;
  team: PublicTeam | null;
}) {
  const name = useNames();
  const [home, setHome] = useState('');
  const [away, setAway] = useState('');
  const [shootout, setShootout] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const roster = team?.seasons.find((s) => s.seasonId === season.id)?.roster ?? [];
  const withSheet =
    scope.claims.kind === 'captain' && season.clubsRules?.individualStats === true && roster.length > 0;
  const [sheet, setSheet] = useState<Record<string, SheetRow>>({});
  const [ownGoals, setOwnGoals] = useState('0');
  const [motm, setMotm] = useState('');
  const row = (id: string): SheetRow =>
    sheet[id] ?? { played: false, goals: '0', assists: '0', goalkeeper: false };
  const setRow = (id: string, change: Partial<SheetRow>) =>
    setSheet((s) => ({ ...s, [id]: { ...row(id), ...change } }));
  const lines = roster
    .filter((p) => row(p.participantId).played)
    .map((p) => ({
      participantId: p.participantId,
      goals: Number(row(p.participantId).goals) || 0,
      assists: Number(row(p.participantId).assists) || 0,
      goalkeeper: row(p.participantId).goalkeeper,
    }));
  const draw = home !== '' && home === away;
  const knockout = match.stage === 'Knockout';

  const send = useSend(scope, (turnstileToken, image: File) =>
    sendUpload(
      scope.inboxUrl,
      scope.token,
      turnstileToken,
      {
        kind: 'MatchResult',
        seasonId: scope.claims.season,
        teamId: scope.claims.team,
        matchId: match.id,
        homeGoals: Number(home),
        awayGoals: Number(away),
        shootoutWinnerId: knockout && draw && shootout ? shootout : null,
        sheet:
          withSheet && lines.length > 0
            ? {
                lines,
                ownGoalsFor: Number(ownGoals) || 0,
                manOfTheMatchId: motm && lines.some((l) => l.participantId === motm) ? motm : null,
              }
            : null,
      },
      image,
    ),
  );
  const valid =
    /^\d{1,2}$/.test(home) && /^\d{1,2}$/.test(away) && file !== null && (!withSheet || lines.length <= 11);

  return (
    <form
      className="flex flex-col gap-3 border-t border-charcoal-800 pt-3"
      noValidate
      data-testid="result-form"
      onSubmit={(e) => {
        e.preventDefault();
        if (file && valid) send.mutate(file);
      }}
    >
      <div className="flex flex-wrap items-end gap-2">
        <Field label={name(match.homeId)} htmlFor={`home-${match.id}`}>
          <TextInput
            id={`home-${match.id}`}
            inputMode="numeric"
            className="w-20"
            value={home}
            onChange={(e) => setHome(e.target.value.replace(/\D/g, '').slice(0, 2))}
          />
        </Field>
        <span className="pb-2">x</span>
        <Field label={name(match.awayId)} htmlFor={`away-${match.id}`}>
          <TextInput
            id={`away-${match.id}`}
            inputMode="numeric"
            className="w-20"
            value={away}
            onChange={(e) => setAway(e.target.value.replace(/\D/g, '').slice(0, 2))}
          />
        </Field>
        {knockout && draw ? (
          <Field label="Pênaltis" htmlFor={`shoot-${match.id}`}>
            <Select id={`shoot-${match.id}`} value={shootout} onChange={(e) => setShootout(e.target.value)}>
              <option value="">Quem venceu?</option>
              <option value={match.homeId}>{name(match.homeId)}</option>
              <option value={match.awayId}>{name(match.awayId)}</option>
            </Select>
          </Field>
        ) : null}
      </div>
      {withSheet ? (
        <fieldset className="flex flex-col gap-2" data-testid="result-sheet">
          <legend className="mb-1 text-sm font-semibold">Súmula do seu time</legend>
          {roster.map((p) => {
            const r = row(p.participantId);
            return (
              <div key={p.participantId} className="flex flex-wrap items-center gap-2 text-sm">
                <Checkbox
                  id={`played-${match.id}-${p.participantId}`}
                  label={name(p.participantId)}
                  checked={r.played}
                  onChange={(e) => setRow(p.participantId, { played: e.target.checked })}
                  className="min-w-40"
                />
                {r.played ? (
                  <>
                    <TextInput
                      aria-label={`Gols de ${name(p.participantId)}`}
                      inputMode="numeric"
                      className="w-16"
                      value={r.goals}
                      onChange={(e) =>
                        setRow(p.participantId, { goals: e.target.value.replace(/\D/g, '').slice(0, 2) })
                      }
                    />
                    <TextInput
                      aria-label={`Assistências de ${name(p.participantId)}`}
                      inputMode="numeric"
                      className="w-16"
                      value={r.assists}
                      onChange={(e) =>
                        setRow(p.participantId, { assists: e.target.value.replace(/\D/g, '').slice(0, 2) })
                      }
                    />
                    <Checkbox
                      id={`gk-${match.id}-${p.participantId}`}
                      label="Goleiro"
                      checked={r.goalkeeper}
                      onChange={(e) => setRow(p.participantId, { goalkeeper: e.target.checked })}
                    />
                  </>
                ) : null}
              </div>
            );
          })}
          <div className="flex flex-wrap items-end gap-2">
            <Field label="Gols contra a favor" htmlFor={`og-${match.id}`}>
              <TextInput
                id={`og-${match.id}`}
                inputMode="numeric"
                className="w-20"
                value={ownGoals}
                onChange={(e) => setOwnGoals(e.target.value.replace(/\D/g, '').slice(0, 2))}
              />
            </Field>
            <Field label="Melhor em campo" htmlFor={`motm-${match.id}`}>
              <Select id={`motm-${match.id}`} value={motm} onChange={(e) => setMotm(e.target.value)}>
                <option value="">Nenhum</option>
                {lines.map((l) => (
                  <option key={l.participantId} value={l.participantId}>
                    {name(l.participantId)}
                  </option>
                ))}
              </Select>
            </Field>
          </div>
          {lines.length > 11 ? (
            <p role="alert" className="text-xs text-danger">
              No máximo 11 jogadores.
            </p>
          ) : null}
        </fieldset>
      ) : null}
      <ImageInput id={`print-${match.id}`} onFile={setFile} />
      <Button type="submit" disabled={!valid || send.isPending}>
        Enviar resultado
      </Button>
      <Feedback
        mutation={send}
        success="Resultado enviado. Se o adversário mandar o mesmo placar, ele vale na hora; senão o organizador decide."
      />
    </form>
  );
}
