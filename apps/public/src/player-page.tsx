import { Link, useParams } from '@tanstack/react-router';
import { ArrowLeft } from 'lucide-react';
import { identityKindLabels } from '@griffy/contracts';
import { Avatar, Badge, Card, EmptyState, FormStrip, PageHeader, PlayerRecords } from '@griffy/ui';
import { imageUrl, useCurrentSeason, usePeople, useParticipants, useStats } from './data';

/** Player profile: season and career numbers published in stats.json (calculated by the API). */
export function PlayerPage() {
  const { participantId } = useParams({ strict: false });
  const participants = useParticipants();
  const stats = useStats();
  const { current } = useCurrentSeason();
  const personOf = usePeople();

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
  const versions = (stats.data?.versions ?? [])
    .map((v) => ({ version: v.gameVersion, stats: v.players.find((p) => p.participantId === player.id) }))
    .filter((v) => v.stats);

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
      {versions.length > 0 ? (
        <Card className="mt-4 overflow-x-auto p-0">
          <h2 className="px-4 pt-3 font-display text-lg font-semibold">Por versão do jogo</h2>
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase tracking-wider text-charcoal-400">
              <tr>
                <th className="px-4 py-2">Versão</th>
                <th className="px-2 py-2 text-right">Jogos</th>
                <th className="px-2 py-2 text-right">Vitórias</th>
                <th className="px-2 py-2 text-right">Gols</th>
                <th className="px-4 py-2 text-right">Aproveitamento</th>
              </tr>
            </thead>
            <tbody>
              {versions.map(({ version, stats: v }) =>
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
