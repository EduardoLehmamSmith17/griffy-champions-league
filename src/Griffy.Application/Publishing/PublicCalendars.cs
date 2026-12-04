using Griffy.Application.Common;
using Griffy.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>A calendar file to publish: manifest name (for example "calendar:season:{id}"), object key and content.</summary>
public sealed record PublicCalendarFile(string Name, string Key, string Content);

/// <summary>
/// D18: .ics calendars of the matches with a set time, per championship, team and player (a Clubs player gets the
/// matches of the team they are in). Demo data is never published; files without any scheduled match are skipped.
/// </summary>
public static class PublicCalendarsBuilder
{
    public static string SeasonName(Guid id) => $"calendar:season:{id}";

    public static string ParticipantName(Guid id) => $"calendar:participant:{id}";

    public static string TeamName(Guid id) => $"calendar:team:{id}";

    public static async Task<IReadOnlyList<PublicCalendarFile>> BuildAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var seasons = await db.Seasons.AsNoTracking()
            .Where(s => !s.IsDemo && s.ArchivedAt == null && s.Status != SeasonStatus.Draft)
            .ToListAsync(ct);
        var seasonIds = seasons.Select(s => s.Id).ToList();
        var matches = await db.Matches.AsNoTracking()
            .Where(m => seasonIds.Contains(m.SeasonId) && m.ScheduledAt != null)
            .ToListAsync(ct);
        if (matches.Count == 0)
        {
            return [];
        }

        var names = await Competitors.AllNamesAsync(db, includeDemo: false, ct);
        var rosters = await db.RosterEntries.AsNoTracking().Where(e => seasonIds.Contains(e.SeasonId)).ToListAsync(ct);
        var byId = seasons.ToDictionary(s => s.Id);
        var events = matches
            .Where(m => names.ContainsKey(m.HomeId) && names.ContainsKey(m.AwayId))
            .Select(m =>
            {
                var season = byId[m.SeasonId];
                var division = season.Divisions.FirstOrDefault(d => d.Id == m.DivisionId)?.Name ?? string.Empty;
                var e = new IcsEvent(
                    m.Id,
                    m.ScheduledAt!.Value,
                    season.Schedule.MatchMinutes,
                    $"{names[m.HomeId]} x {names[m.AwayId]}",
                    $"{season.Name} · {season.Edition} · {division}, rodada {m.Round}. Tolerância de {season.Schedule.ToleranceMinutes} min; depois disso a partida pode virar WO.");
                return (Match: m, Event: e);
            })
            .ToList();

        var files = new List<PublicCalendarFile>();
        foreach (var group in events.GroupBy(x => x.Match.SeasonId))
        {
            var season = byId[group.Key];
            files.Add(new PublicCalendarFile(SeasonName(season.Id), $"calendar/season-{season.Id}.ics",
                IcsCalendar.Build($"{season.Name} · {season.Edition}", group.Select(x => x.Event), now)));
        }

        // Competitors (players in 1x1, teams in Clubs) and, for Clubs, every player of the team's squad.
        var byCompetitor = new Dictionary<Guid, List<IcsEvent>>();
        var byPlayer = new Dictionary<Guid, List<IcsEvent>>();
        foreach (var (match, e) in events)
        {
            var clubs = byId[match.SeasonId].Modality == Modality.Clubs;
            foreach (var side in new[] { match.HomeId, match.AwayId })
            {
                Add(clubs ? byCompetitor : byPlayer, side, e);
                if (clubs)
                {
                    foreach (var player in rosters.Where(r => r.SeasonId == match.SeasonId && r.TeamId == side && r.IsActive).Select(r => r.ParticipantId))
                    {
                        Add(byPlayer, player, e);
                    }
                }
            }
        }

        files.AddRange(byPlayer.Where(p => names.ContainsKey(p.Key)).Select(p =>
            new PublicCalendarFile(ParticipantName(p.Key), $"calendar/participant-{p.Key}.ics", IcsCalendar.Build($"Jogos de {names[p.Key]}", p.Value, now))));
        files.AddRange(byCompetitor.Where(t => names.ContainsKey(t.Key)).Select(t =>
            new PublicCalendarFile(TeamName(t.Key), $"calendar/team-{t.Key}.ics", IcsCalendar.Build($"Jogos do {names[t.Key]}", t.Value, now))));
        return files;
    }

    private static void Add(Dictionary<Guid, List<IcsEvent>> map, Guid key, IcsEvent e)
    {
        if (!map.TryGetValue(key, out var list))
        {
            map[key] = list = [];
        }

        list.Add(e);
    }
}
