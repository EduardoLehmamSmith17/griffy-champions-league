using Griffy.Application.Common;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Matches;

/// <summary>
/// Knockout stage (DP-22): generated once from the final group standings, then advanced automatically after every
/// knockout result (aggregate goals, extra time and shootout). Ties are scheduled as soon as both sides are known.
/// </summary>
public sealed class KnockoutService(IAppDbContext db, TimeProvider clock)
{
    private const string ByeRound = "Classificado direto (BYE)";

    /// <summary>
    /// DP-23: first stage of a knockout without groups, from the order of the confirmed verifiable draw (the only
    /// "group" of the draw). Before the quarterfinals only the first round is built; then a new draw is needed.
    /// </summary>
    public void StartDirect(Season season, Division division, IReadOnlyList<Match> divisionMatches)
    {
        if (division.Groups.Count == 0)
        {
            throw new DomainValidationException("draw", "Confirme o sorteio oficial antes de gerar o mata-mata.");
        }

        var order = division.Groups.SelectMany(g => g.ParticipantIds).ToList();
        AppendStage(season, division, order, 1, divisionMatches, replace: true);
    }

    /// <summary>Adds a drawn stage (ties plus byes) and schedules what can be played.</summary>
    public void AppendStage(Season season, Division division, IReadOnlyList<Guid> drawnOrder, int stage, IReadOnlyList<Match> divisionMatches, bool replace = false)
    {
        var roundBase = division.Bracket.Count == 0 ? 0 : division.Bracket.Max(t => t.RoundOrder) + 1;
        var (ties, byes) = KnockoutStages.Stage(drawnOrder, division.Config.Knockout, stage, roundBase);
        var all = ties.Concat(byes.Select((id, i) => new BracketTie($"S{stage}-BYE{i + 1}", ByeRound, roundBase, 0,
            new TieSlot(i + 1, id, null, null), new TieSlot(int.MaxValue, null, null, null)))).ToList();
        if (replace)
        {
            division.SetBracket(all);
        }
        else
        {
            division.AppendBracket(all);
        }

        Advance(season, division, divisionMatches);
    }

    /// <summary>
    /// DP-23: players of the next direct-knockout stage (winners and byes of the last stage), or null when the last
    /// stage is not finished or already is the fixed bracket up to the final.
    /// </summary>
    public static IReadOnlyList<Guid>? NextStagePlayers(Division division, IReadOnlyList<Match> divisionMatches)
    {
        if (division.Config.Format != CompetitionFormat.Knockout || division.Bracket.Count == 0)
        {
            return null;
        }

        var stage = LastStage(division);
        var stageTies = division.Bracket.Where(t => t.Id.StartsWith($"S{stage}-", StringComparison.Ordinal) && !BracketProgress.IsThirdPlace(t)).ToList();
        if (stageTies.Any(t => t.RoundName == "Final"))
        {
            return null;
        }

        var states = BracketProgress.Resolve(division.Bracket, Legs(division.Bracket, divisionMatches.Where(m => m.Stage == MatchStage.Knockout).ToList()));
        if (!stageTies.All(t => states[t.Id].Winner is not null))
        {
            return null;
        }

        return stageTies.Select(t => states[t.Id].Winner!.Value).Distinct().ToList();
    }

    public static int LastStage(Division division) =>
        division.Bracket.Select(t => t.Id.StartsWith('S') && int.TryParse(t.Id[1..t.Id.IndexOf('-', StringComparison.Ordinal)], out var n) ? n : 0).DefaultIfEmpty(0).Max();

    /// <summary>Generates the bracket of a "groups then knockout" division and schedules the first ties.</summary>
    public async Task GenerateAsync(Guid seasonId, Guid divisionId, CancellationToken ct)
    {
        var season = await db.Seasons.FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        if (season.Status != SeasonStatus.InProgress)
        {
            throw new DomainValidationException("status", "O mata-mata é gerado com o campeonato em andamento.");
        }

        var division = season.Division(divisionId);
        if (division.Config.Format != CompetitionFormat.GroupsThenKnockout)
        {
            throw new DomainValidationException("format", "Esta divisão não tem fase de grupos seguida de mata-mata.");
        }

        var matches = await db.Matches.Where(m => m.DivisionId == divisionId).ToListAsync(ct);
        var groupMatches = matches.Where(m => m.Stage == MatchStage.Group).ToList();
        if (groupMatches.Count == 0 || groupMatches.Any(m => m.State == MatchState.Scheduled))
        {
            throw new DomainValidationException("groups", "Termine todas as partidas da fase de grupos antes de gerar o mata-mata.");
        }

        var penalties = MatchService.PenaltiesOf(await db.PointPenalties.AsNoTracking().Where(x => x.DivisionId == divisionId && x.RevokedAt == null).ToListAsync(ct), divisionId);
        var standings = division.Groups.Select(g => new GroupStanding(
            g.Name,
            StandingsCalculator.Calculate(g.ParticipantIds, groupMatches.Where(m => m.GroupName == g.Name).Select(m => m.OfficialResult).OfType<MatchResult>().ToList(), season.Rules, penalties)))
            .ToList();
        var (bracket, _) = KnockoutSeeding.FromGroups(standings, division.Config.QualifiersPerGroup, season.Rules.PointsWin, division.Config.Knockout);
        division.SetBracket(bracket.Ties);
        Advance(season, division, matches);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Brings the scheduled ties in line with the official results. Called before saving any knockout result, so
    /// an invalid change (one that would alter a tie already played) is rejected and nothing is saved.
    /// </summary>
    public void Advance(Season season, Division division, IReadOnlyList<Match> divisionMatches)
    {
        if (division.Bracket.Count == 0)
        {
            return;
        }

        var knockout = divisionMatches.Where(m => m.Stage == MatchStage.Knockout && m.TieId is not null).ToList();
        var states = BracketProgress.Resolve(division.Bracket, Legs(division.Bracket, knockout));

        // DP-27: a double defeat eliminates both; when the round ends, the best losers play a repechage for the place.
        var repechages = BracketProgress.MissingRepechages(division.Bracket, states);
        if (repechages.Count > 0)
        {
            division.AppendBracket(repechages);
            states = BracketProgress.Resolve(division.Bracket, Legs(division.Bracket, knockout));
        }

        foreach (var m in knockout.Where(m => m.State == MatchState.Scheduled && states.GetValueOrDefault(m.TieId!)?.DoubleDefeat == true))
        {
            m.Void("Confronto encerrado: derrota dupla por resultado combinado (os dois foram eliminados).", clock.GetUtcNow());
        }

        foreach (var tie in division.Bracket)
        {
            var state = states[tie.Id];
            var existing = knockout.Where(m => m.TieId == tie.Id).ToList();
            var sides = existing.SelectMany(m => new[] { m.HomeId, m.AwayId }).ToHashSet();
            var sameSides = state.Ready && sides.SetEquals([state.Home!.Value, state.Away!.Value]);

            if (existing.Count > 0 && !sameSides)
            {
                // An earlier result changed who plays this tie. Unplayed fixtures are rebuilt; played ones block the change.
                if (existing.Any(m => m.Events.Count > 0))
                {
                    throw new DomainValidationException("knockout",
                        $"Esta mudança altera quem joga \"{tie.RoundName}\", que já tem resultado. Corrija ou anule aquele confronto primeiro.");
                }

                foreach (var m in existing)
                {
                    db.Matches.Remove(m);
                }

                existing.Clear();
            }

            if (state.Ready && existing.Count == 0)
            {
                Schedule(season, division, tie, state.Home!.Value, state.Away!.Value);
            }
        }
    }

    /// <summary>Official legs per tie; the shootout winner comes from the deciding (last) leg.</summary>
    public static Dictionary<string, TieLegs> Legs(IReadOnlyList<BracketTie> bracket, IReadOnlyList<Match> knockout) =>
        bracket.ToDictionary(t => t.Id, t =>
        {
            var legs = knockout.Where(m => m.TieId == t.Id).OrderBy(m => m.Leg).ToList();
            var official = legs.Select(m => m.OfficialResult).OfType<MatchResult>().Select(r => new LegResult(r.Home, r.Away, r.HomeGoals, r.AwayGoals)).ToList();
            var last = legs.LastOrDefault();
            var doubleDefeat = legs.Any(m => m.State == MatchState.DoubleDefeat);
            return new TieLegs(official, doubleDefeat || (legs.Count == t.Legs && official.Count == t.Legs), last?.OfficialResult is null ? null : last.Current?.ShootoutWinnerId, doubleDefeat);
        });

    /// <summary>
    /// Two-legged ties: the worse seed hosts the first leg, the better seed the second (PRD §14). Single matches are
    /// hosted by the better seed.
    /// </summary>
    private void Schedule(Season season, Division division, BracketTie tie, Guid home, Guid away)
    {
        var round = tie.RoundOrder + 1;
        if (tie.Legs == 2)
        {
            db.Matches.Add(Match.Schedule(season.Id, division.Id, MatchStage.Knockout, null, round, 1, away, home, null, tie.Id));
            db.Matches.Add(Match.Schedule(season.Id, division.Id, MatchStage.Knockout, null, round, 2, home, away, null, tie.Id));
        }
        else
        {
            db.Matches.Add(Match.Schedule(season.Id, division.Id, MatchStage.Knockout, null, round, 1, home, away, null, tie.Id));
        }
    }

    /// <summary>
    /// Shootout rules for a knockout result about to be recorded: allowed when the tie ends level (single match or
    /// aggregate after the last leg) and required in that case, so every tie gets a winner.
    /// </summary>
    public static bool LevelOnAggregate(Match match, int homeGoals, int awayGoals, Guid? shootoutWinner, BracketTie? tie, IReadOnlyList<Match> tieMatches)
    {
        if (match.Stage != MatchStage.Knockout || tie is null)
        {
            return false;
        }

        if (match.Leg < tie.Legs)
        {
            if (shootoutWinner is not null)
            {
                throw new DomainValidationException("shootoutWinner", "Pênaltis só no jogo que decide o confronto (o último).");
            }

            return false;
        }

        var goals = new Dictionary<Guid, int> { [match.HomeId] = homeGoals, [match.AwayId] = awayGoals };
        foreach (var other in tieMatches.Where(m => m.Id != match.Id))
        {
            if (other.OfficialResult is { } r)
            {
                goals[r.Home] = goals.GetValueOrDefault(r.Home) + r.HomeGoals;
                goals[r.Away] = goals.GetValueOrDefault(r.Away) + r.AwayGoals;
            }
        }

        var level = goals[match.HomeId] == goals[match.AwayId];
        if (level && shootoutWinner is null)
        {
            throw new DomainValidationException("shootoutWinner", "O confronto terminou empatado: informe o vencedor nos pênaltis.");
        }

        return level;
    }
}
