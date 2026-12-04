import { Link, useParams } from '@tanstack/react-router';
import { ArrowLeft } from 'lucide-react';
import { identityKindLabels, modalityLabels, type PublicPlayerStats } from '@griffy/contracts';
import { Avatar, Badge, Card, EmptyState, FormStrip, PageHeader, PlayerRecords } from '@griffy/ui';
import { CalendarLink } from './calendar-link';
import { FollowButton } from './follow-button';
import { CompetitorAgenda } from './highlights';
import { imageUrl, useCurrentSeason, usePeople, useParticipants, useStats, useTeams } from './data';

/** Player profile: season and career numbers published in stats.json (calculated by the API). */
export function PlayerPage() {
  const { participantId } = useParams({ strict: false });
  const participants = useParticipants();
  const stats = useStats();
  const { current } = useCurrentSeason();
  const personOf = usePeople();
  const teams = useTeams();

  if (participants.isPending || stats.isPending) {
    return (
      <p className="text-sm text-charcoal-300" role="status">
        Carregando jogador…
      </p>
    );
  }

  const player = participants.data?.participants.find((p) => p.id === participantId);
  if (!player) {
    return (
      <>
        <PageHeader title="Jogador não encontrado" />
        <EmptyState title="Este jogador não está publicado" description="Volte para a lista de jogadores." />
      </>
    );
  }

  const season = stats.data?.seasons
    .find((s) => s.seasonId === current?.id)
    ?.players.find((p) => p.participantId === player.id);
  const career = stats.data?.career.players.find((p) => p.participantId === player.id);
  // D17: individual Clubs numbers (sheets) across championships with individual statistics.
  const clubsCareer = stats.data?.clubsCareer?.find((p) => p.participantId === player.id);
  // D14: Clubs teams the player is in (squads published in teams.json).
  const clubsTeams = (teams.data?.teams ?? []).filter((t) =>
    t.seasons.some((s) => s.roster.some((r) => r.participantId === player.id)),
  );
  const versions = (stats.data?.versions ?? [])
    .map((v) => ({ version: v.gameVersion, stats: v.players.find((p) => p.participantId === player.id) }))
    .filter((v) => v.stats);
  // D12: numbers per modality (only published when some championship is not real clubs).
  const modalities = (stats.data?.modalities ?? [])
    .map((m) => ({
      version: modalityLabels[m.modality],
      stats: m.players.find((p) => p.participantId === player.id),
    }))
    .filter((m) => m.stats);
  // DP-31: Clubs numbers (team results in the matches the player played) apart from 1x1 and summed.
  const clubsPlayer = stats.data?.clubsPlayerCareer?.players.find((p) => p.participantId === player.id);
  const split = clubsPlayer
    ? [
        { version: '1x1 (Clubes reais e Ultimate Team)', stats: career },
        { version: 'Clubs (Pro Clubs)', stats: clubsPlayer },
        {
          version: 'Total',
          stats: stats.data?.combinedCareer?.players.find((p) => p.participantId === player.id),
        },
      ].filter((m) => m.stats)
    : [];

  return (
    <>
      <Link
        to="/jogadores"
        className="mb-4 inline-flex items-center gap-1 text-sm text-charcoal-300 hover:text-gold-300"
      >
        <ArrowLeft aria-hidden="true" className="size-4" /> Jogadores
      </Link>
      <div className="mb-6 flex items-center gap-4">
        <Avatar name={player.displayName} src={imageUrl(player.photoPath)} className="size-20" />
        <div>
          <h1 className="font-display text-3xl font-bold" data-testid="profile-name">
            {player.displayName}
          </h1>
          <div className="mt-2 flex flex-wrap gap-1">
            {player.platforms.map((p) => (
              <Badge key={p.code}>{p.name}</Badge>
            ))}
            {player.identities.map((i) => (
              <Badge key={`${i.kind}-${i.value}`} className="border-charcoal-600 text-charcoal-200">
                {identityKindLabels[i.kind]}: {i.value}
              </Badge>
            ))}
          </div>
        </div>
      </div>
      <div className="mb-4 flex flex-wrap items-center gap-2">
        <CalendarLink kind="participant" id={player.id} label="Meus jogos no calendário" />
        <FollowButton kind="participants" id={player.id} name={player.displayName} />
      </div>
      <CompetitorAgenda id={player.id} />
      {clubsTeams.length > 0 ? (
        <ul className="mb-6 flex flex-wrap gap-3" aria-label="Times de Clubs" data-testid="clubs-teams">
          {clubsTeams.map((team) => (
            <li key={team.id}>
              <Link
                to="/times/$teamId"
                params={{ teamId: team.id }}
                className="flex items-center gap-3 rounded-lg border border-charcoal-700 bg-charcoal-900 px-3 py-2 hover:border-gold-600"
              >
                <Avatar name={team.name} src={imageUrl(team.crestPath)} className="size-10" />
                <span className="text-sm">
                  <span className="block font-semibold">{team.name}</span>
                  <span className="block text-xs text-charcoal-400">Clubs</span>
                </span>
              </Link>
            </li>
          ))}
        </ul>
      ) : null}
      {player.ultimateTeams && player.ultimateTeams.length > 0 ? (
        <ul
          className="mb-6 flex flex-wrap gap-3"
          aria-label="Times Ultimate Team"
          data-testid="ultimate-teams"
        >
          {player.ultimateTeams.map((team) => (
            <li
              key={team.gameVersion}
              className="flex items-center gap-3 rounded-lg border border-charcoal-700 bg-charcoal-900 px-3 py-2"
            >
              <Avatar name={team.name} src={imageUrl(team.crestPath)} className="size-10" />
              <span className="text-sm">
                <span className="block font-semibold">{team.name}</span>
                <span className="block text-xs text-charcoal-400">Ultimate Team · {team.gameVersion}</span>
              </span>
            </li>
          ))}
        </ul>
      ) : null}
      <div className="grid gap-4 lg:grid-cols-2">
        <Card className="flex flex-col gap-3" data-testid="profile-season">
          <div className="flex items-center justify-between gap-2">
            <h2 className="font-display text-lg font-semibold">
              {current ? `${current.name} · ${current.edition}` : 'Temporada atual'}
            </h2>
            {season ? <FormStrip form={season.recentForm} /> : null}
          </div>
          {season ? (
            <PlayerRecords stats={season} personOf={personOf} />
          ) : (
            <p className="text-sm text-charcoal-400">Sem partidas oficiais nesta temporada.</p>
          )}
        </Card>
        <Card className="flex flex-col gap-3" data-testid="profile-career">
          <h2 className="font-display text-lg font-semibold">Carreira</h2>
          {career ? (
            <PlayerRecords stats={career} personOf={personOf} />
          ) : (
            <p className="text-sm text-charcoal-400">Sem partidas oficiais ainda.</p>
          )}
        </Card>
      </div>
      {clubsCareer ? (
        <Card className="mt-4 flex flex-col gap-3" data-testid="clubs-career">
          <h2 className="font-display text-lg font-semibold">Carreira no Clubs</h2>
          <dl className="grid grid-cols-2 gap-3 text-sm sm:grid-cols-5">
            {(
              [
                ['Campeonatos', clubsCareer.championships],
                ['Jogos', clubsCareer.matches],
                ['Gols', clubsCareer.goals],
                ['Assistências', clubsCareer.assists],
                ['Craque da partida', clubsCareer.manOfTheMatch],
              ] as const
            ).map(([label, value]) => (
              <div key={label} className="rounded-lg bg-charcoal-900 px-3 py-2">
                <dt className="text-xs text-charcoal-400">{label}</dt>
                <dd className="font-display text-xl font-bold text-gold-300">{value}</dd>
              </div>
            ))}
          </dl>
        </Card>
      ) : null}
      <BreakdownTable title="1x1, Clubs e total" label="Modalidade" rows={split} />
      <BreakdownTable title="Por versão do jogo" label="Versão" rows={versions} />
      <BreakdownTable title="Por modalidade" label="Modalidade" rows={modalities} />
    </>
  );
}

type Breakdown = { version: string; stats: PublicPlayerStats | undefined };

function BreakdownTable({ title, label, rows }: { title: string; label: string; rows: Breakdown[] }) {
  return (
    <>
      {rows.length > 0 ? (
        <Card className="mt-4 overflow-x-auto p-0">
          <h2 className="px-4 pt-3 font-display text-lg font-semibold">{title}</h2>
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase tracking-wider text-charcoal-400">
              <tr>
                <th className="px-4 py-2">{label}</th>
                <th className="px-2 py-2 text-right">Jogos</th>
                <th className="px-2 py-2 text-right">Vitórias</th>
                <th className="px-2 py-2 text-right">Gols</th>
                <th className="px-4 py-2 text-right">Aproveitamento</th>
              </tr>
            </thead>
            <tbody>
              {rows.map(({ version, stats: v }) =>
                v ? (
                  <tr key={version} className="border-t border-charcoal-800">
                    <td className="px-4 py-2">{version}</td>
                    <td className="px-2 py-2 text-right">{v.played}</td>
                    <td className="px-2 py-2 text-right">{v.wins}</td>
                    <td className="px-2 py-2 text-right">{v.goalsFor}</td>
                    <td className="px-4 py-2 text-right">{v.pointsPercentage.toLocaleString('pt-BR')}%</td>
                  </tr>
                ) : null,
              )}
            </tbody>
          </table>
        </Card>
      ) : null}
    </>
  );
}
