using Griffy.Application.Common;
using Griffy.Application.Matches;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Honours;
using Griffy.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Honours;

/// <summary>Podium proposed by the system for one division, or the reason it cannot propose one.</summary>
public sealed record DivisionClosingDto(
    Guid DivisionId,
    string Division,
    CompetitionFormat Format,
    int TitleWeight,
    Guid? ChampionId,
    Guid? RunnerUpId,
    Guid? ThirdId,
    bool Computed,
    string? Issue,
    int PendingMatches,
    IReadOnlyList<ClosingCandidate> Candidates);

public sealed record ClosingCandidate(Guid ParticipantId, string Name);

public sealed record ClosingProposalDto(Guid SeasonId, CompetitionCategory Category, bool CanClose, IReadOnlyList<DivisionClosingDto> Divisions);

public sealed record DivisionPodiumInput(Guid DivisionId, Guid ChampionId, Guid? RunnerUpId, Guid? ThirdId, string? PublicReason);

public sealed record CloseSeasonInput(IReadOnlyList<DivisionPodiumInput> Divisions);

public sealed record ReopenSeasonInput(string PublicReason);

/// <summary>
/// Season closing (decided on 28/11/2026): the system proposes the podium (league table, or final and third-place
/// match), the organizer confirms it, and the season becomes read-only. Choosing a different podium, or a format
/// without a decider (groups only), needs a public reason. Reopening revokes the titles with a public reason.
/// </summary>
public sealed class ClosingService(IAppDbContext db, TimeProvider clock, Griffy.Application.Competitions.FinalService finals)
{
    public async Task<ClosingProposalDto> ProposalAsync(Guid seasonId, CancellationToken ct)
    {
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == seasonId).ToListAsync(ct);
        var ids = season.Divisions.SelectMany(d => d.Registrations).Select(r => r.ParticipantId).ToList();
        var names = await Competitors.NamesAsync(db, ids, ct);

        var penalties = await db.PointPenalties.AsNoTracking().Where(x => x.SeasonId == seasonId && x.RevokedAt == null).ToListAsync(ct);
        var divisions = season.Divisions.OrderBy(d => d.Order).Select(d => Propose(season, d, matches.Where(m => m.DivisionId == d.Id).ToList(), names, MatchService.PenaltiesOf(penalties, d.Id))).ToList();
        return new ClosingProposalDto(season.Id, season.Category, season.Status == SeasonStatus.InProgress && divisions.All(d => d.PendingMatches == 0), divisions);
    }

    private static DivisionClosingDto Propose(Season season, Division division, List<Match> matches, Dictionary<Guid, string> names, Dictionary<Guid, int> penalties)
    {
        var pending = matches.Count(m => m.State == MatchState.Scheduled);
        var candidates = division.Registrations
            .Select(r => new ClosingCandidate(r.ParticipantId, names.GetValueOrDefault(r.ParticipantId, "Jogador")))
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .ToList();
        DivisionClosingDto Result(Guid? first, Guid? second, Guid? third, bool computed, string? issue) =>
            new(division.Id, division.Name, division.Config.Format, division.TitleWeight, first, second, third, computed, issue, pending, candidates);

        switch (division.Config.Format)
        {
            case CompetitionFormat.League:
                {
                    var table = StandingsCalculator.Calculate(
                        division.Registrations.Select(r => r.ParticipantId).ToList(),
                        matches.Select(m => m.OfficialResult).OfType<MatchResult>().ToList(),
                        season.Rules,
                        penalties);
                    if (table.Take(3).Any(r => r.UnresolvedTie))
                    {
                        return Result(null, null, null, false, "Empate sem critério no pódio: defina com a partida de desempate ou escolha com motivo público.");
                    }

                    return Result(table.ElementAtOrDefault(0)?.ParticipantId, table.ElementAtOrDefault(1)?.ParticipantId, table.ElementAtOrDefault(2)?.ParticipantId, true, null);
                }

            case CompetitionFormat.GroupsThenKnockout or CompetitionFormat.Knockout:
                {
                    if (division.Bracket.Count == 0)
                    {
                        return Result(null, null, null, false, "O mata-mata ainda não foi gerado.");
                    }

                    var states = BracketProgress.Resolve(division.Bracket, KnockoutService.Legs(division.Bracket, matches.Where(m => m.Stage == MatchStage.Knockout).ToList()));
                    var final = BracketProgress.Final(division.Bracket)!;
                    var third = BracketProgress.ThirdPlace(division.Bracket) is { } thirdTie ? states.GetValueOrDefault(thirdTie.Id) : null;
                    if (states[final.Id].Winner is null)
                    {
                        return Result(null, null, null, false, "A final ainda não tem vencedor.");
                    }

                    return Result(states[final.Id].Winner, states[final.Id].Loser, third?.Winner, true, null);
                }

            default:
                return Result(null, null, null, false, "Só fase de grupos: o organizador define o pódio com motivo público.");
        }
    }

    public async Task<ClosingProposalDto> CloseAsync(Guid seasonId, CloseSeasonInput input, CancellationToken ct)
    {
        var proposal = await ProposalAsync(seasonId, ct);
        if (!proposal.CanClose)
        {
            throw new DomainValidationException("status", "Para encerrar, o campeonato precisa estar em andamento e sem partidas pendentes (lance, aplique WO ou anule).");
        }

        var season = await db.Seasons.FirstAsync(s => s.Id == seasonId, ct);
        var version = await db.GameVersions.AsNoTracking().Where(v => v.Id == season.GameVersionId).Select(v => v.Name).FirstAsync(ct);
        var now = clock.GetUtcNow();
        var v = new Validator();
        var records = new List<TitleRecord>();

        foreach (var division in proposal.Divisions)
        {
            var chosen = input.Divisions.FirstOrDefault(d => d.DivisionId == division.DivisionId);
            var field = $"divisions.{division.DivisionId}";
            if (chosen is null)
            {
                v.Add(field, $"Defina o pódio de {division.Division}.");
                continue;
            }

            var podium = new[] { chosen.ChampionId, chosen.RunnerUpId, chosen.ThirdId };
            var registered = division.Candidates.Select(c => c.ParticipantId).ToHashSet();
            var picked = podium.OfType<Guid>().ToList();
            v.Require(picked.All(registered.Contains), field, "O pódio só pode ter inscritos da divisão.");
            v.Require(picked.Distinct().Count() == picked.Count, field, "Um jogador não pode ocupar duas posições.");
            var asProposed = division.Computed && chosen.ChampionId == division.ChampionId && chosen.RunnerUpId == division.RunnerUpId && chosen.ThirdId == division.ThirdId;
            v.Require(asProposed || chosen.PublicReason is { Length: >= 5 }, field, "Pódio diferente do proposto (ou sem proposta): explique o motivo público.");
            if (v.HasErrors || season.Category == CompetitionCategory.Friendly)
            {
                continue; // friendlies never give titles (DP-13)
            }

            var source = asProposed ? TitleSource.Computed : TitleSource.Organizer;
            var hadFinal = division.Format is CompetitionFormat.GroupsThenKnockout or CompetitionFormat.Knockout;
            for (var position = 1; position <= 3; position++)
            {
                if (podium[position - 1] is { } participant)
                {
                    records.Add(TitleRecord.Create(season.Id, division.DivisionId, $"{season.Name} · {season.Edition}", division.Division, version,
                        season.Category, division.TitleWeight, position, participant, hadFinal, source, asProposed ? null : chosen.PublicReason, now));
                }
            }
        }

        v.ThrowIfInvalid();
        db.TitleRecords.AddRange(records);
        season.Finish(now);
        await db.SaveChangesAsync(ct);
        if (season.Role == CompetitionRole.Parallel)
        {
            await finals.OnCompetitionClosedAsync(season.EventId, ct); // E4: the final of the event takes its qualified players
        }

        return await ProposalAsync(seasonId, ct);
    }

    /// <summary>Audited reopening: titles are revoked (kept in the public history with the reason), never deleted.</summary>
    public async Task<ClosingProposalDto> ReopenAsync(Guid seasonId, ReopenSeasonInput input, CancellationToken ct)
    {
        var season = await db.Seasons.FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        var now = clock.GetUtcNow();
        season.Reopen();
        foreach (var record in await db.TitleRecords.Where(t => t.SeasonId == seasonId && t.RevokedAt == null).ToListAsync(ct))
        {
            record.Revoke(input.PublicReason, now);
        }

        if (string.IsNullOrWhiteSpace(input.PublicReason) || input.PublicReason.Trim().Length < 5)
        {
            throw new DomainValidationException("publicReason", "Explique o motivo público da reabertura (mínimo de 5 caracteres).");
        }

        await db.SaveChangesAsync(ct);
        if (season.Role == CompetitionRole.Parallel)
        {
            await finals.OnCompetitionClosedAsync(season.EventId, ct); // the slots of this competition wait again (final not frozen)
        }

        return await ProposalAsync(seasonId, ct);
    }
}
