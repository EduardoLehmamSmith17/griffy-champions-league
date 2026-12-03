using Griffy.Application.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Honours;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Hall of Fame (hall-of-fame.json, PRD §11): rankings summing every game version with the championships that
/// compose each total, the podium of every finished championship and the public history of revoked titles.
/// Contract: packages/contracts (honours schema) and fixtures/hall-of-fame.example.json.
/// </summary>
public sealed record PublicHallOfFame(
    int SchemaVersion,
    DateTimeOffset GeneratedAt,
    int RankingMinimumMatches,
    IReadOnlyList<PublicRanking> Rankings,
    IReadOnlyList<PublicPodium> Podiums,
    IReadOnlyList<PublicRevokedTitle> Revoked,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<PublicModalityRankings>? ByModality = null)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "hall-of-fame.json";
}

public sealed record PublicRanking(string Key, IReadOnlyList<PublicRankingEntry> Entries);

public sealed record PublicRankingEntry(int Position, Guid ParticipantId, decimal Value, IReadOnlyList<int> Tiebreak, IReadOnlyList<PublicRankingPart> Composition);

public sealed record PublicRankingPart(string Label, string Value);

/// <summary>DP-30 (03/12/2026): the same rankings restricted to one modality (overall rankings sum every modality).</summary>
public sealed record PublicModalityRankings(string Modality, IReadOnlyList<PublicRanking> Rankings);

public sealed record PublicPodium(
    string Season,
    string Division,
    string GameVersion,
    string Category,
    int Weight,
    bool HadFinal,
    Guid ChampionId,
    Guid? RunnerUpId,
    Guid? ThirdId,
    string Source,
    string? PublicReason,
    DateTimeOffset RecordedAt,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? Modality = null);

public sealed record PublicRevokedTitle(string Season, string Division, int Position, Guid ParticipantId, DateTimeOffset RevokedAt, string Reason);

/// <summary>Rivalries (rivalries.json): every pair that met, with the numbers behind each label (PRD §10).</summary>
public sealed record PublicRivalries(int SchemaVersion, DateTimeOffset GeneratedAt, int MinimumMatches, int DominancePercent, IReadOnlyList<PublicRivalry> Rivalries)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "rivalries.json";
}

public sealed record PublicScore(int A, int B);

public sealed record PublicScoreCount(int A, int B, int Count);

public sealed record PublicRivalry(
    Guid PlayerA,
    Guid PlayerB,
    int Matches,
    int WinsA,
    int WinsB,
    int Draws,
    int GoalsA,
    int GoalsB,
    IReadOnlyList<PublicScore> Recent,
    PublicScore? BiggestWinA,
    PublicScore? BiggestWinB,
    IReadOnlyList<PublicScoreCount> FrequentScores,
    IReadOnlyList<string> Seasons,
    IReadOnlyList<string> GameVersions,
    string? Label,
    Guid? Dominant);

public static class PublicHonoursBuilder
{
    /// <summary>
    /// Official championships that count for history: real, not archived, not drafts, not friendlies (DP-12). Clubs
    /// championships count for the players who played (DP-31, see <see cref="ClubsCredit"/>), except in rivalries,
    /// which stay between individual competitors.
    /// </summary>
    private static async Task<List<Season>> CareerSeasonsAsync(IAppDbContext db, bool includeDemo, bool withClubs, CancellationToken ct) =>
        await db.Seasons.AsNoTracking()
            .Where(s => (includeDemo || !s.IsDemo) && s.ArchivedAt == null && s.Category != CompetitionCategory.Friendly && (withClubs || s.Modality != Modality.Clubs)
                && (s.Status == SeasonStatus.InProgress || s.Status == SeasonStatus.Finished))
            .ToListAsync(ct);

    public static async Task<PublicHallOfFame> BuildHallOfFameAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct, bool includeDemo = false)
    {
        var settings = await db.LeagueSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == LeagueSettings.SingletonId, ct) ?? LeagueSettings.Default();
        var seasons = await CareerSeasonsAsync(db, includeDemo, withClubs: true, ct);
        var modalities = await db.Seasons.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Modality, ct);
        var hidden = await db.Seasons.AsNoTracking()
            .Where(s => (!includeDemo && s.IsDemo) || s.ArchivedAt != null)
            .Select(s => s.Id).ToHashSetAsync(ct);
        var demoPeople = includeDemo ? [] : await db.Participants.AsNoTracking().Where(p => p.IsDemo).Select(p => p.Id).ToHashSetAsync(ct);

        var titles = (await db.TitleRecords.AsNoTracking().OrderBy(t => t.RecordedAt).ToListAsync(ct))
            .Where(t => (t.SeasonId is null || !hidden.Contains(t.SeasonId.Value)) && !demoPeople.Contains(t.ParticipantId))
            .ToList();
        var active = titles.Where(t => t.IsActive).ToList();
        Modality ModalityOf(Guid? seasonId) => seasonId is { } id ? modalities.GetValueOrDefault(id, Modality.RealClubs) : Modality.RealClubs;

        var seasonIds = seasons.Select(s => s.Id).ToList();
        var matches = await db.Matches.AsNoTracking().Where(m => seasonIds.Contains(m.SeasonId)).ToListAsync(ct);
        var clubs = await ClubsHistory.LoadAsync(db, seasons, matches, demoPeople, ct);
        var participations = new List<(Modality Modality, Participation Value)>();
        foreach (var season in seasons)
        {
            var label = $"{season.Name} · {season.Edition}";
            if (clubs.TryGetValue(season.Id, out var credit))
            {
                // DP-31: every player who played gets the team's results in the matches they played.
                var playerStats = StatsCalculator.Players(credit.PlayerMatches).Where(p => credit.Players.Contains(p.ParticipantId));
                participations.AddRange(playerStats.Select(p => (season.Modality, new Participation(p.ParticipantId, label, p))));
                continue;
            }

            var stats = StatsCalculator.Players(PublicStatsBuilder.ToStatMatches(season, matches.Where(m => m.SeasonId == season.Id), demoPeople))
                .ToDictionary(p => p.ParticipantId);
            participations.AddRange(season.Divisions.SelectMany(d => d.Registrations)
                .Where(r => !demoPeople.Contains(r.ParticipantId))
                .Select(r => (season.Modality, new Participation(r.ParticipantId, label, stats.GetValueOrDefault(r.ParticipantId)))));
        }

        var honours = new List<(Modality Modality, Honour Value)>();
        foreach (var t in active)
        {
            var honour = new Honour(t.ParticipantId, t.SeasonLabel, t.DivisionName, t.Position, t.Weight, t.HadFinal);
            var modality = ModalityOf(t.SeasonId);
            if (modality == Modality.Clubs)
            {
                // A team title counts for each player of that squad who played at least one match (DP-31).
                var appearances = t.SeasonId is { } id && clubs.TryGetValue(id, out var credit) ? credit.Appearances : [];
                honours.AddRange(ClubsCredit.Honours(honour, appearances).Select(h => (modality, h)));
            }
            else
            {
                honours.Add((modality, honour));
            }
        }

        List<PublicRanking> Rankings(Func<Modality, bool> filter) =>
            HallOfFame.Compute(
                    honours.Where(h => filter(h.Modality)).Select(h => h.Value).ToList(),
                    participations.Where(p => filter(p.Modality)).Select(p => p.Value).ToList(),
                    settings.RankingMinimumMatches)
                .Select(r => new PublicRanking(r.Key, r.Entries.Select(e => new PublicRankingEntry(
                    e.Position, e.ParticipantId, e.Value, e.Tiebreak, e.Composition.Select(c => new PublicRankingPart(c.SeasonLabel, c.Value)).ToList())).ToList()))
                .ToList();

        // DP-30 (03/12/2026): overall rankings sum every modality; one block per modality when there is more than one.
        var present = honours.Select(h => h.Modality).Concat(participations.Select(p => p.Modality)).Distinct().Order().ToList();
        var byModality = present.Count > 1
            ? present.Select(m => new PublicModalityRankings(m.ToString(), Rankings(x => x == m))).ToList()
            : null;

        var podiums = active
            .GroupBy(t => (t.SeasonLabel, t.DivisionName, t.SeasonId, t.DivisionId))
            .Where(g => g.Any(t => t.Position == 1))
            .Select(g =>
            {
                var first = g.Single(t => t.Position == 1);
                return new PublicPodium(
                    g.Key.SeasonLabel, g.Key.DivisionName, first.GameVersion, first.Category.ToString(), first.Weight, first.HadFinal,
                    first.ParticipantId, g.FirstOrDefault(t => t.Position == 2)?.ParticipantId, g.FirstOrDefault(t => t.Position == 3)?.ParticipantId,
                    first.Source.ToString(), first.PublicReason, first.RecordedAt, ModalityOf(first.SeasonId).ToString());
            })
            .OrderByDescending(p => p.RecordedAt)
            .ToList();

        var revoked = titles.Where(t => !t.IsActive)
            .Select(t => new PublicRevokedTitle(t.SeasonLabel, t.DivisionName, t.Position, t.ParticipantId, t.RevokedAt!.Value, t.RevokedReason ?? string.Empty))
            .OrderByDescending(t => t.RevokedAt)
            .ToList();

        return new PublicHallOfFame(PublicHallOfFame.CurrentSchemaVersion, now, settings.RankingMinimumMatches, Rankings(_ => true), podiums, revoked, byModality);
    }

    public static async Task<PublicRivalries> BuildRivalriesAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct, bool includeDemo = false)
    {
        var settings = await db.LeagueSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == LeagueSettings.SingletonId, ct) ?? LeagueSettings.Default();
        var seasons = await CareerSeasonsAsync(db, includeDemo, withClubs: false, ct);
        var versions = await db.GameVersions.AsNoTracking().ToDictionaryAsync(v => v.Id, v => v.Name, ct);
        var demoPeople = includeDemo ? [] : await db.Participants.AsNoTracking().Where(p => p.IsDemo).Select(p => p.Id).ToHashSetAsync(ct);
        var bySeason = seasons.ToDictionary(s => s.Id);
        var seasonIds = bySeason.Keys.ToList();
        var matches = await db.Matches.AsNoTracking().Where(m => seasonIds.Contains(m.SeasonId)).ToListAsync(ct);

        var games = matches
            .Where(m => m.OfficialResult is { BothLose: false } && !demoPeople.Contains(m.HomeId) && !demoPeople.Contains(m.AwayId))
            .Select(m => new H2HMatch(m.Id, m.HomeId, m.AwayId, m.OfficialResult!.HomeGoals, m.OfficialResult.AwayGoals, m.FirstRecordedAt!.Value,
                m.SeasonId, versions.GetValueOrDefault(bySeason[m.SeasonId].GameVersionId, "?")));

        var rivalries = HeadToHead.Compute(games, settings.RivalryMinimumMatches).Select(r => new PublicRivalry(
            r.PlayerA, r.PlayerB, r.Matches, r.WinsA, r.WinsB, r.Draws, r.GoalsA, r.GoalsB,
            r.Recent.Select(s => new PublicScore(s.GoalsA, s.GoalsB)).ToList(),
            r.BiggestWinA is { } a ? new PublicScore(a.GoalsA, a.GoalsB) : null,
            r.BiggestWinB is { } b ? new PublicScore(b.GoalsA, b.GoalsB) : null,
            r.FrequentScores.Select(f => new PublicScoreCount(f.Score.GoalsA, f.Score.GoalsB, f.Count)).ToList(),
            r.Seasons.Select(id => $"{bySeason[id].Name} · {bySeason[id].Edition}").ToList(),
            r.GameVersions,
            r.Label == RivalryLabel.None ? null : r.Label.ToString(),
            r.Dominant)).ToList();

        return new PublicRivalries(PublicRivalries.CurrentSchemaVersion, now, settings.RivalryMinimumMatches, HeadToHead.DominancePercent, rivalries);
    }
}
