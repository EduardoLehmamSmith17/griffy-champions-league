using Griffy.Application.Common;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Matches;
using Griffy.Domain.Teams;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Teams;

/// <param name="Consistent">False when the score changed after the sheet (it stays out of the rankings until fixed).</param>
public sealed record MatchSheetDto(
    Guid MatchId,
    IReadOnlyList<SheetLine> Lines,
    int HomeOwnGoals,
    int AwayOwnGoals,
    Guid? ManOfTheMatchId,
    DateTimeOffset UpdatedAt,
    bool Consistent);

public sealed record IndividualPlayerDto(Guid ParticipantId, string Name, Guid TeamId, string Team, int Matches, int Goals, int Assists, int ManOfTheMatch);

public sealed record GoalkeeperDto(Guid ParticipantId, string Name, Guid TeamId, string Team, int Matches, int GoalsConceded, decimal Average);

public sealed record AllStarDto(Guid ParticipantId, string Name, PlayerPosition Position);

/// <param name="Selection">The organizer's adjustment; null while the suggestion is used.</param>
/// <param name="InconsistentMatchIds">Sheets that no longer add up to the score (fix or delete them).</param>
public sealed record IndividualStatsDto(
    bool Enabled,
    IReadOnlyList<IndividualPlayerDto> Players,
    IReadOnlyList<GoalkeeperDto> Goalkeepers,
    IReadOnlyList<AllStarDto> Suggestion,
    IReadOnlyList<AllStarDto>? Selection,
    IReadOnlyList<Guid> InconsistentMatchIds);

public sealed record AllStarInput(IReadOnlyList<AllStarPick> Players);

/// <summary>Everything the rankings of one championship need, loaded once (admin and publication).</summary>
public sealed record SeasonIndividual(IndividualSummary Summary, AllStarSelection? Selection, IReadOnlyList<Guid> InconsistentMatchIds);

/// <summary>D17 match sheets and individual statistics of Clubs championships (typed by the organizer in M5).</summary>
public sealed class IndividualStatsService(IAppDbContext db, TimeProvider clock)
{
    public async Task<IReadOnlyList<MatchSheetDto>> SheetsAsync(Guid seasonId, CancellationToken ct)
    {
        var sheets = await db.MatchSheets.AsNoTracking().Where(s => s.SeasonId == seasonId).ToListAsync(ct);
        var ids = sheets.Select(s => s.MatchId).ToList();
        var matches = await db.Matches.AsNoTracking().Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct);
        return sheets.Select(s => ToDto(s, matches[s.MatchId])).ToList();
    }

    public async Task<MatchSheetDto> SaveSheetAsync(Guid matchId, SheetInput input, CancellationToken ct)
    {
        var match = await db.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == matchId, ct) ?? throw new NotFoundException("Partida não encontrada.");
        var season = await db.Seasons.AsNoTracking().FirstAsync(s => s.Id == match.SeasonId, ct);
        var entries = await db.RosterEntries.AsNoTracking().Where(e => e.SeasonId == season.Id).ToListAsync(ct);
        var eventStart = await db.Matches.AsNoTracking().Where(m => m.SeasonId == season.Id && m.ScheduledAt != null).MinAsync(m => m.ScheduledAt, ct);
        var existing = await db.MatchSheets.FirstOrDefaultAsync(s => s.MatchId == matchId, ct);
        var sheet = SheetRules.Save(season, match, entries, eventStart, existing, input, clock.GetUtcNow());
        if (existing is null)
        {
            db.MatchSheets.Add(sheet);
        }

        await db.SaveChangesAsync(ct);
        return ToDto(sheet, match);
    }

    /// <returns>The remaining sheets of the championship.</returns>
    public async Task<IReadOnlyList<MatchSheetDto>> DeleteSheetAsync(Guid matchId, CancellationToken ct)
    {
        var sheet = await db.MatchSheets.FirstOrDefaultAsync(s => s.MatchId == matchId, ct) ?? throw new NotFoundException("Súmula não encontrada.");
        db.MatchSheets.Remove(sheet);
        await db.SaveChangesAsync(ct);
        return await SheetsAsync(sheet.SeasonId, ct);
    }

    public async Task<IndividualStatsDto> StatsAsync(Guid seasonId, CancellationToken ct)
    {
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        if (!SheetRules.IsOn(season))
        {
            return new IndividualStatsDto(false, [], [], [], null, []);
        }

        var data = await LoadAsync(db, season, ct);
        var ids = data.Summary.Players.Select(p => p.ParticipantId).Concat(data.Summary.Players.Select(p => p.TeamId))
            .Concat(data.Selection?.Players.Select(p => p.ParticipantId) ?? []);
        var names = await Competitors.NamesAsync(db, ids, ct);
        string Name(Guid id) => names.GetValueOrDefault(id, "?");
        IReadOnlyList<AllStarDto> Picks(IEnumerable<AllStarPick> picks) => picks.Select(p => new AllStarDto(p.ParticipantId, Name(p.ParticipantId), p.Position)).ToList();

        return new IndividualStatsDto(
            true,
            data.Summary.Players.Select(p => new IndividualPlayerDto(p.ParticipantId, Name(p.ParticipantId), p.TeamId, Name(p.TeamId), p.Matches, p.Goals, p.Assists, p.ManOfTheMatch)).ToList(),
            data.Summary.Goalkeepers.Select(g => new GoalkeeperDto(g.ParticipantId, Name(g.ParticipantId), g.TeamId, Name(g.TeamId), g.Matches, g.GoalsConceded, g.Average)).ToList(),
            Picks(data.Summary.AllStars),
            data.Selection is { } selection ? Picks(selection.Players) : null,
            data.InconsistentMatchIds);
    }

    public async Task<IndividualStatsDto> SaveSelectionAsync(Guid seasonId, AllStarInput input, CancellationToken ct)
    {
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
        if (!SheetRules.IsOn(season))
        {
            throw new DomainValidationException("individualStats", "Este campeonato não usa estatísticas individuais.");
        }

        var squad = await db.RosterEntries.AsNoTracking().Where(e => e.SeasonId == seasonId).Select(e => e.ParticipantId).ToHashSetAsync(ct);
        var picks = IndividualStatsCalculator.ValidateSelection(input.Players ?? [], squad);
        var selection = await db.AllStarSelections.FirstOrDefaultAsync(s => s.SeasonId == seasonId, ct);
        if (selection is null)
        {
            db.AllStarSelections.Add(AllStarSelection.Create(seasonId, picks, clock.GetUtcNow()));
        }
        else
        {
            selection.Set(picks, clock.GetUtcNow());
        }

        await db.SaveChangesAsync(ct);
        return await StatsAsync(seasonId, ct);
    }

    /// <summary>Back to the automatic suggestion.</summary>
    public async Task<IndividualStatsDto> ResetSelectionAsync(Guid seasonId, CancellationToken ct)
    {
        if (await db.AllStarSelections.FirstOrDefaultAsync(s => s.SeasonId == seasonId, ct) is { } selection)
        {
            db.AllStarSelections.Remove(selection);
            await db.SaveChangesAsync(ct);
        }

        return await StatsAsync(seasonId, ct);
    }

    /// <summary>Sheets, played matches per team and squad positions of one championship, calculated (read-only).</summary>
    public static async Task<SeasonIndividual> LoadAsync(IAppDbContext db, Season season, CancellationToken ct)
    {
        var sheets = await db.MatchSheets.AsNoTracking().Where(s => s.SeasonId == season.Id).ToListAsync(ct);
        var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == season.Id).ToListAsync(ct);
        var byId = matches.ToDictionary(m => m.Id);
        var pairs = sheets.Select(s => (Sheet: s, Match: byId[s.MatchId])).ToList();
        var played = matches.Where(m => m.State == MatchState.Confirmed)
            .SelectMany(m => new[] { m.HomeId, m.AwayId })
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());
        var positions = (await db.RosterEntries.AsNoTracking().Where(e => e.SeasonId == season.Id).ToListAsync(ct))
            .GroupBy(e => e.ParticipantId)
            .ToDictionary(g => g.Key, g => g.MaxBy(e => e.JoinedAt)!.Position);
        var selection = await db.AllStarSelections.AsNoTracking().FirstOrDefaultAsync(s => s.SeasonId == season.Id, ct);
        return new SeasonIndividual(
            IndividualStatsCalculator.Calculate(pairs, played, positions),
            selection,
            pairs.Where(p => !SheetRules.IsConsistent(p.Sheet, p.Match)).Select(p => p.Match.Id).ToList());
    }

    private static MatchSheetDto ToDto(MatchSheet s, Match match) =>
        new(s.MatchId, s.Lines, s.HomeOwnGoals, s.AwayOwnGoals, s.ManOfTheMatchId, s.UpdatedAt, SheetRules.IsConsistent(s, match));
}
