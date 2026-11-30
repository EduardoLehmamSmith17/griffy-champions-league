using System.Globalization;
using Griffy.Application.Common;
using Griffy.Application.Matches;
using Griffy.Application.Publishing;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Draw;
using Griffy.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Arts;

public sealed record ArtRequest(
    ArtKind Kind,
    ArtFormat Format,
    Guid? SeasonId,
    Guid? DivisionId,
    string? Group,
    Guid? MatchId,
    Guid? PlayerA,
    Guid? PlayerB,
    Guid? DrawId);

public sealed record ArtTarget(string Label, ArtRequest Request);

public sealed record ArtTargets(IReadOnlyList<ArtTarget> Targets);

/// <summary>
/// Builds arts from confirmed data only (PROMPT 08): fixtures that exist, official results, derived tables,
/// statistics, rivalries, confirmed titles and confirmed draws. Anything else is refused with a friendly message.
/// </summary>
public sealed class ArtService(IAppDbContext db, IObjectStorage storage, IArtRenderer renderer, TimeProvider clock)
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public async Task<byte[]> RenderAsync(ArtRequest request, CancellationToken ct) =>
        renderer.Render(await CardAsync(request, ct), request.Format);

    public async Task<ArtCard> CardAsync(ArtRequest r, CancellationToken ct) => r.Kind switch
    {
        ArtKind.PreMatch => await MatchCardAsync(Require(r.MatchId, "matchId"), result: false, ct),
        ArtKind.Result => await MatchCardAsync(Require(r.MatchId, "matchId"), result: true, ct),
        ArtKind.Standings => await StandingsCardAsync(Require(r.SeasonId, "seasonId"), Require(r.DivisionId, "divisionId"), r.Group, r.Format, ct),
        ArtKind.TopScorers => await ScorersCardAsync(Require(r.SeasonId, "seasonId"), r.Format, ct),
        ArtKind.Rivalry => await RivalryCardAsync(Require(r.PlayerA, "playerA"), Require(r.PlayerB, "playerB"), ct),
        ArtKind.Champion => await ChampionCardAsync(Require(r.SeasonId, "seasonId"), Require(r.DivisionId, "divisionId"), ct),
        ArtKind.Draw => await DrawCardAsync(Require(r.DrawId, "drawId"), ct),
        _ => throw new DomainValidationException("kind", "Tipo de arte inválido."),
    };

    /// <summary>What can be drawn now for a championship (only confirmed data is offered).</summary>
    public async Task<ArtTargets> TargetsAsync(Guid seasonId, CancellationToken ct)
    {
        var season = await LoadSeasonAsync(seasonId, ct);
        var names = await NamesAsync(season, ct);
        var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == seasonId).OrderBy(m => m.Round).ToListAsync(ct);
        var list = new List<ArtTarget>();
        string Vs(Match m) => $"{names.GetValueOrDefault(m.HomeId, "?")} x {names.GetValueOrDefault(m.AwayId, "?")}";
        ArtRequest Base(ArtKind kind) => new(kind, ArtFormat.Square, seasonId, null, null, null, null, null, null);

        list.AddRange(matches.Where(m => m.State == MatchState.Scheduled).Take(30)
            .Select(m => new ArtTarget($"Pré-jogo · {Vs(m)}", Base(ArtKind.PreMatch) with { MatchId = m.Id })));
        list.AddRange(matches.Where(m => m.HasOfficialResult).OrderByDescending(m => m.LastRecordedAt).Take(30)
            .Select(m => new ArtTarget($"Resultado · {Vs(m)}", Base(ArtKind.Result) with { MatchId = m.Id })));
        foreach (var d in season.Divisions.OrderBy(d => d.Order))
        {
            var groups = d.Config.HasGroups ? d.Groups.Select(g => (string?)g.Name).ToList() : [null];
            list.AddRange(groups.Select(g => new ArtTarget($"Classificação · {d.Name}{(g is null ? string.Empty : $" · Grupo {g}")}",
                Base(ArtKind.Standings) with { DivisionId = d.Id, Group = g })));
            if (await db.TitleRecords.AnyAsync(t => t.DivisionId == d.Id && t.Position == 1 && t.RevokedAt == null, ct))
            {
                list.Add(new ArtTarget($"Campeão · {d.Name}", Base(ArtKind.Champion) with { DivisionId = d.Id }));
            }
        }

        if (matches.Any(m => m.HasOfficialResult))
        {
            list.Add(new ArtTarget("Artilharia", Base(ArtKind.TopScorers)));
        }

        var draws = await db.SeasonDraws.AsNoTracking().Where(x => x.SeasonId == seasonId && !x.IsTest && x.Status == DrawStatus.Confirmed).ToListAsync(ct);
        list.AddRange(draws.Select(x => new ArtTarget($"Sorteio · {season.Division(x.DivisionId).Name}", Base(ArtKind.Draw) with { DrawId = x.Id })));
        return new ArtTargets(list);
    }

    private static Guid Require(Guid? value, string field) =>
        value ?? throw new DomainValidationException(field, "Escolha o que a arte deve mostrar.");

    private async Task<ArtCard> MatchCardAsync(Guid matchId, bool result, CancellationToken ct)
    {
        var match = await db.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == matchId, ct) ?? throw new NotFoundException("Partida não encontrada.");
        var season = await LoadSeasonAsync(match.SeasonId, ct);
        var people = await PeopleAsync(season, [match.HomeId, match.AwayId], ct);
        var division = season.Division(match.DivisionId);
        var stage = match.TieId is { } tie && division.Bracket.FirstOrDefault(t => t.Id == tie) is { } bracketTie
            ? $"{bracketTie.RoundName}{(bracketTie.Legs > 1 ? match.Leg == 1 ? " · ida" : " · volta" : string.Empty)}"
            : match.GroupName is { } g ? $"Grupo {g} · rodada {match.Round}" : $"Rodada {match.Round}";

        if (!result)
        {
            if (match.State != MatchState.Scheduled)
            {
                throw new DomainValidationException("matchId", "Esta partida já tem resultado: use a arte de resultado.");
            }

            var deadline = match.Deadline is { } d ? $" · até {d.ToString("dd/MM", PtBr)}" : string.Empty;
            return new ArtCard("Pré-jogo", $"{people[match.HomeId].Name} x {people[match.AwayId].Name}", $"{stage}{deadline}",
                people[match.HomeId], people[match.AwayId], "x", [], Footer(season));
        }

        // Never an art with unconfirmed data: only official results (confirmed, corrected, WO or punishment).
        if (!match.HasOfficialResult || match.Current is not { } e)
        {
            throw new DomainValidationException("matchId", "Só resultados oficiais viram arte.");
        }

        var center = match.State == MatchState.DoubleDefeat ? "0x3|3x0" : $"{e.HomeGoals} x {e.AwayGoals}";
        var detail = match.State switch
        {
            MatchState.Walkover => " · WO",
            MatchState.Forfeit => " · punição por anti-jogo",
            MatchState.DoubleDefeat => " · derrota dupla",
            _ => e.ShootoutWinnerId is { } s ? $" · pênaltis: {people.GetValueOrDefault(s)?.Name}" : string.Empty,
        };
        return new ArtCard("Resultado", $"{people[match.HomeId].Name} x {people[match.AwayId].Name}", $"{stage}{detail}",
            people[match.HomeId], people[match.AwayId], center, [], Footer(season));
    }

    private async Task<ArtCard> StandingsCardAsync(Guid seasonId, Guid divisionId, string? group, ArtFormat format, CancellationToken ct)
    {
        var season = await LoadSeasonAsync(seasonId, ct);
        var division = season.Division(divisionId);
        var matches = await db.Matches.AsNoTracking().Where(m => m.DivisionId == divisionId && m.Stage != MatchStage.Knockout).ToListAsync(ct);
        var penalties = await db.PointPenalties.AsNoTracking().Where(x => x.DivisionId == divisionId && x.RevokedAt == null).ToListAsync(ct);
        var table = MatchService.BuildStandings(season, matches, new Dictionary<Guid, string>(), penalties)
            .FirstOrDefault(t => t.DivisionId == divisionId && t.Group == group)
            ?? throw new DomainValidationException("group", "Tabela não encontrada.");
        var rows = table.Rows.Take(ArtSizes.Rows(format)).ToList();
        var people = await PeopleAsync(season, rows.Select(r => r.ParticipantId), ct);
        var qualifiers = division.Config.Format == CompetitionFormat.GroupsThenKnockout && group is not null ? division.Config.QualifiersPerGroup : 0;
        return new ArtCard("Classificação", group is null ? division.Name : $"Grupo {group}", $"{division.Name} · {matches.Count(m => m.HasOfficialResult)} jogos oficiais", null, null, null,
            rows.Select(r => new ArtRow($"{r.Position}º", people[r.ParticipantId], people[r.ParticipantId].Name,
                $"{r.Points} pts · SG {r.GoalDifference.ToString("+0;-0;0", PtBr)}", r.Position <= qualifiers)).ToList(),
            Footer(season));
    }

    private async Task<ArtCard> ScorersCardAsync(Guid seasonId, ArtFormat format, CancellationToken ct)
    {
        var season = await LoadSeasonAsync(seasonId, ct);
        var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == seasonId).ToListAsync(ct);
        var players = StatsCalculator.Players(PublicStatsBuilder.ToStatMatches(season, matches, new HashSet<Guid>()))
            .Where(p => p.GoalsFor > 0)
            .OrderByDescending(p => p.GoalsFor).ThenBy(p => p.Played).ThenBy(p => p.ParticipantId)
            .Take(ArtSizes.Rows(format)).ToList();
        if (players.Count == 0)
        {
            throw new DomainValidationException("seasonId", "Ainda não há gols oficiais neste campeonato.");
        }

        var people = await PeopleAsync(season, players.Select(p => p.ParticipantId), ct);
        return new ArtCard("Artilharia", "Artilheiros", $"Gols do placar em partidas oficiais", null, null, null,
            players.Select((p, i) => new ArtRow($"{i + 1}º", people[p.ParticipantId], people[p.ParticipantId].Name,
                $"{p.GoalsFor} {(p.GoalsFor == 1 ? "gol" : "gols")}", i == 0)).ToList(),
            Footer(season));
    }

    private async Task<ArtCard> RivalryCardAsync(Guid a, Guid b, CancellationToken ct)
    {
        var data = await PublicHonoursBuilder.BuildRivalriesAsync(db, clock.GetUtcNow(), ct, includeDemo: true);
        var rivalry = data.Rivalries.FirstOrDefault(r => (r.PlayerA == a && r.PlayerB == b) || (r.PlayerA == b && r.PlayerB == a))
            ?? throw new DomainValidationException("playerA", "Esses jogadores ainda não se enfrentaram em partidas oficiais.");
        var people = await PeopleAsync(null, [rivalry.PlayerA, rivalry.PlayerB], ct);
        var label = rivalry.Label switch
        {
            "Balanced" => "Rivalidade equilibrada",
            "Dominance" when rivalry.Dominant is { } d => $"{people[d].Name} é o carrasco",
            _ => $"{rivalry.Matches} confrontos",
        };
        return new ArtCard("Rivalidade", $"{people[rivalry.PlayerA].Name} x {people[rivalry.PlayerB].Name}", label,
            people[rivalry.PlayerA], people[rivalry.PlayerB], $"{rivalry.WinsA} x {rivalry.WinsB}",
            [
                new ArtRow("J", null, "Jogos", rivalry.Matches.ToString(PtBr), false),
                new ArtRow("E", null, "Empates", rivalry.Draws.ToString(PtBr), false),
                new ArtRow("G", null, "Gols", $"{rivalry.GoalsA} x {rivalry.GoalsB}", false),
            ],
            "Griffy Champions League · confronto direto em todas as versões");
    }

    private async Task<ArtCard> ChampionCardAsync(Guid seasonId, Guid divisionId, CancellationToken ct)
    {
        var season = await LoadSeasonAsync(seasonId, ct);
        var titles = await db.TitleRecords.AsNoTracking().Where(t => t.DivisionId == divisionId && t.RevokedAt == null).ToListAsync(ct);
        var champion = titles.FirstOrDefault(t => t.Position == 1)
            ?? throw new DomainValidationException("divisionId", "Só campeonatos encerrados (campeão confirmado) viram arte de campeão.");
        var runnerUp = titles.FirstOrDefault(t => t.Position == 2);
        var ids = new[] { champion.ParticipantId }.Concat(runnerUp is null ? [] : [runnerUp.ParticipantId]).ToList();
        var people = await PeopleAsync(season, ids, ct);
        return new ArtCard("Campeão", people[champion.ParticipantId].Name, $"{champion.SeasonLabel} · {champion.DivisionName}",
            people[champion.ParticipantId], runnerUp is null ? null : people[runnerUp.ParticipantId], "CAMPEÃO",
            runnerUp is null ? [] : [new ArtRow("2º", people[runnerUp.ParticipantId], $"Vice: {people[runnerUp.ParticipantId].Name}", string.Empty, false)],
            Footer(season));
    }

    private async Task<ArtCard> DrawCardAsync(Guid drawId, CancellationToken ct)
    {
        var draw = await db.SeasonDraws.AsNoTracking().FirstOrDefaultAsync(x => x.Id == drawId, ct) ?? throw new NotFoundException("Sorteio não encontrado.");
        if (draw.IsTest || draw.Status != DrawStatus.Confirmed)
        {
            throw new DomainValidationException("drawId", "Só sorteios oficiais confirmados viram arte.");
        }

        var season = await LoadSeasonAsync(draw.SeasonId, ct);
        var result = draw.Result;
        var names = await NamesAsync(season, ct);
        return new ArtCard("Sorteio", "Grupos definidos", $"{season.Division(draw.DivisionId).Name} · sorteio verificável", null, null, null,
            result.Groups.Select(g => new ArtRow(g.Name, null, string.Join(" · ", g.ParticipantIds.Select(id => names.GetValueOrDefault(id, "?"))), string.Empty, false)).ToList(),
            Footer(season));
    }

    private string Footer(Season season) =>
        $"{season.Name} · {season.Edition} · {clock.GetUtcNow().ToOffset(TimeSpan.FromHours(-3)).ToString("dd/MM/yyyy", PtBr)}";

    private async Task<Season> LoadSeasonAsync(Guid seasonId, CancellationToken ct) =>
        await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");

    private async Task<Dictionary<Guid, string>> NamesAsync(Season season, CancellationToken ct)
    {
        var ids = season.Divisions.SelectMany(d => d.Registrations).Select(r => r.ParticipantId).ToList();
        return await db.Participants.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
    }

    /// <summary>Name, photo and club (of that championship, or the current one) with the image bytes for the renderer.</summary>
    private async Task<Dictionary<Guid, ArtPerson>> PeopleAsync(Season? season, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var index = await PeopleIndex.BuildAsync(db, includeDemo: true, ct);
        var registrations = season?.Divisions.SelectMany(d => d.Registrations).ToDictionary(r => r.ParticipantId);
        var result = new Dictionary<Guid, ArtPerson>();
        foreach (var id in ids.Distinct())
        {
            var person = index.GetValueOrDefault(id);
            string? club = person?.Club?.Name;
            string? crestKey = person?.Club?.CrestPath;
            if (registrations?.GetValueOrDefault(id)?.ClubEditionId is { } edition)
            {
                var row = await db.ClubEditions.AsNoTracking().Where(e => e.Id == edition)
                    .Join(db.Clubs.AsNoTracking(), e => e.ClubId, c => c.Id, (e, c) => new { c.Name, c.CrestAssetId }).FirstOrDefaultAsync(ct);
                club = row?.Name;
                crestKey = row?.CrestAssetId is { } asset ? await db.Assets.AsNoTracking().Where(a => a.Id == asset).Select(a => a.StorageKey).FirstOrDefaultAsync(ct) : null;
            }

            result[id] = new ArtPerson(
                person?.Name ?? "Jogador",
                person?.PhotoPath is { } photo ? await storage.GetAsync(photo, ct) : null,
                club,
                crestKey is null ? null : await storage.GetAsync(crestKey, ct));
        }

        return result;
    }
}
