using Griffy.Application.Common;
using Griffy.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Home panel (dashboard.json, PRD §9): summary of the current championship and organizer notices. Highlights and
/// standings live in stats.json and standings.json; recent and upcoming games reference matches.json by id.
/// No champion is shown until seasons can be closed (PROMPT 07): empty states, never invented data.
/// Contract: packages/contracts (dashboard schema) and fixtures/dashboard.example.json.
/// </summary>
public sealed record PublicDashboard(
    int SchemaVersion,
    DateTimeOffset GeneratedAt,
    PublicDashboardSeason? CurrentSeason,
    IReadOnlyList<PublicAnnouncement> Announcements,
    PublicLastChampion? LastChampion)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "dashboard.json";
    public const int CardCount = 5;
}

public sealed record PublicDashboardSeason(
    Guid SeasonId,
    int Participants,
    int Played,
    int Pending,
    int Goals,
    decimal AverageGoals,
    IReadOnlyList<Guid> RecentMatchIds,
    IReadOnlyList<Guid> UpcomingMatchIds);

public sealed record PublicAnnouncement(Guid Id, string Title, string Body, DateOnly? ExpiresOn);

/// <summary>
/// Banner of the latest champion (requested on 30/11/2026): who won, with which club, against whom and the score of
/// the final (one entry per leg). League titles have no final; historical imports have no club.
/// </summary>
public sealed record PublicLastChampion(
    string Season,
    string Division,
    string GameVersion,
    Guid ChampionId,
    Guid? RunnerUpId,
    string? Club,
    string? CrestPath,
    IReadOnlyList<PublicFinalLeg> Final);

public sealed record PublicFinalLeg(Guid HomeId, Guid AwayId, int HomeGoals, int AwayGoals, Guid? ShootoutWinnerId);

public static class PublicDashboardBuilder
{
    public static async Task<PublicDashboard> BuildAsync(IAppDbContext db, Guid? currentSeasonId, DateTimeOffset now, CancellationToken ct, bool includeDemo = false)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var announcements = (await db.Announcements.AsNoTracking()
                .Where(a => (includeDemo || !a.IsDemo) && a.ArchivedAt == null && (a.ExpiresOn == null || a.ExpiresOn >= today))
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync(ct))
            .Select(a => new PublicAnnouncement(a.Id, a.Title, a.Body, a.ExpiresOn))
            .ToList();

        PublicDashboardSeason? current = null;
        var season = currentSeasonId is { } id ? await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct) : null;
        if (season is not null)
        {
            var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == season.Id).ToListAsync(ct);
            var official = matches.Where(m => m.OfficialResult is not null).ToList();
            var goals = official.Sum(m => m.OfficialResult!.HomeGoals + m.OfficialResult.AwayGoals);
            current = new PublicDashboardSeason(
                season.Id,
                season.Divisions.Sum(d => d.Registrations.Count),
                official.Count,
                matches.Count(m => m.State == MatchState.Scheduled),
                goals,
                official.Count == 0 ? 0 : Math.Round((decimal)goals / official.Count, 2, MidpointRounding.AwayFromZero),
                official.OrderByDescending(m => m.LastRecordedAt).ThenBy(m => m.Id).Take(PublicDashboard.CardCount).Select(m => m.Id).ToList(),
                matches.Where(m => m.State == MatchState.Scheduled)
                    .OrderBy(m => m.Round).ThenBy(m => m.Deadline).ThenBy(m => m.GroupName).ThenBy(m => m.Id)
                    .Take(PublicDashboard.CardCount).Select(m => m.Id).ToList());
        }

        return new PublicDashboard(PublicDashboard.CurrentSchemaVersion, now, current, announcements, await LastChampionAsync(db, includeDemo, ct));
    }

    private static async Task<PublicLastChampion?> LastChampionAsync(IAppDbContext db, bool includeDemo, CancellationToken ct)
    {
        var hidden = await db.Seasons.AsNoTracking()
            .Where(s => (!includeDemo && s.IsDemo) || s.ArchivedAt != null || s.Modality == Griffy.Domain.Competition.Modality.Clubs) // the card shows one person; a Clubs title goes to every player who played (DP-31)
            .Select(s => s.Id).ToListAsync(ct);
        var demoPeople = includeDemo ? [] : await db.Participants.AsNoTracking().Where(p => p.IsDemo).Select(p => p.Id).ToListAsync(ct);
        var titles = await db.TitleRecords.AsNoTracking()
            .Where(t => t.RevokedAt == null && (t.SeasonId == null || !hidden.Contains(t.SeasonId.Value)) && !demoPeople.Contains(t.ParticipantId))
            .OrderByDescending(t => t.RecordedAt)
            .ToListAsync(ct);
        var champion = titles.FirstOrDefault(t => t.Position == 1);
        if (champion is null)
        {
            return null;
        }

        var runnerUp = titles.FirstOrDefault(t => t.Position == 2 && t.SeasonLabel == champion.SeasonLabel && t.DivisionName == champion.DivisionName && t.SeasonId == champion.SeasonId);
        string? club = null;
        string? crest = null;
        var final = new List<PublicFinalLeg>();
        if (champion.SeasonId is { } seasonId && await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) is { } season
            && season.Divisions.FirstOrDefault(d => d.Id == champion.DivisionId) is { } division)
        {
            if (division.Registrations.FirstOrDefault(r => r.ParticipantId == champion.ParticipantId)?.ClubEditionId is { } edition)
            {
                var row = await db.ClubEditions.AsNoTracking().Where(e => e.Id == edition)
                    .Join(db.Clubs.AsNoTracking(), e => e.ClubId, c => c.Id, (e, c) => new { c.Name, c.CrestAssetId }).FirstOrDefaultAsync(ct);
                club = row?.Name;
                crest = row?.CrestAssetId is { } asset ? await db.Assets.AsNoTracking().Where(a => a.Id == asset).Select(a => a.StorageKey).FirstOrDefaultAsync(ct) : null;
            }

            var finalTie = Griffy.Domain.Competition.Engine.BracketProgress.Final(division.Bracket);
            if (finalTie is not null)
            {
                var legs = await db.Matches.AsNoTracking().Where(m => m.DivisionId == division.Id && m.TieId == finalTie.Id).OrderBy(m => m.Leg).ToListAsync(ct);
                final.AddRange(legs.Where(m => m.OfficialResult is not null).Select(m => new PublicFinalLeg(
                    m.HomeId, m.AwayId, m.OfficialResult!.HomeGoals, m.OfficialResult.AwayGoals, m.Current?.ShootoutWinnerId)));
            }
        }

        return new PublicLastChampion(champion.SeasonLabel, champion.DivisionName, champion.GameVersion, champion.ParticipantId, runnerUp?.ParticipantId, club, crest, final);
    }
}
