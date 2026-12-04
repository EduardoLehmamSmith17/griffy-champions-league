using Griffy.Application.Common;
using Griffy.Application.Teams;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Griffy.Domain.Teams;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Public statistics (stats.json): per season, career (all official championships, DP-12) and per game version.
/// Every number comes from <see cref="StatsCalculator"/> over official results; the site only displays them.
/// Contract: packages/contracts (stats schema) and fixtures/stats.example.json.
/// </summary>
public sealed record PublicStats(
    int SchemaVersion,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<PublicSeasonStats> Seasons,
    PublicStatsBlock Career,
    IReadOnlyList<PublicVersionStats> Versions,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<PublicModalityStats>? Modalities = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<PublicClubsCareer>? ClubsCareer = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PublicStatsBlock? ClubsPlayerCareer = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PublicStatsBlock? CombinedCareer = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<PublicCategoryStats>? Categories = null)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "stats.json";
}

public sealed record PublicStatsBlock(IReadOnlyList<PublicPlayerStats> Players, PublicHighlights Highlights);

public sealed record PublicSeasonStats(
    Guid SeasonId,
    IReadOnlyList<PublicPlayerStats> Players,
    PublicHighlights Highlights,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PublicIndividualStats? Individual = null);

/// <summary>
/// D17 individual statistics of a Clubs championship (only when the organizer turned them on; otherwise the block
/// is left out of the JSON). Rankings come from the sheets that add up to the official score.
/// </summary>
public sealed record PublicIndividualStats(IReadOnlyList<PublicIndividualPlayer> Players, IReadOnlyList<PublicGoalkeeper> Goalkeepers, PublicAllStars AllStars);

public sealed record PublicIndividualPlayer(Guid ParticipantId, Guid TeamId, int Matches, int Goals, int Assists, int ManOfTheMatch);

/// <summary>Least conceded ranking: average per match, at least half of the team's played matches.</summary>
public sealed record PublicGoalkeeper(Guid ParticipantId, Guid TeamId, int Matches, int GoalsConceded, decimal Average);

/// <param name="Source">"auto" (suggested by the numbers) or "organizer" (adjusted before publishing).</param>
public sealed record PublicAllStars(string Source, IReadOnlyList<PublicAllStar> Players);

public sealed record PublicAllStar(Guid ParticipantId, string Position);

/// <summary>D17 individual career of a player across official Clubs championships with individual statistics.</summary>
public sealed record PublicClubsCareer(Guid ParticipantId, int Championships, int Matches, int Goals, int Assists, int ManOfTheMatch);

/// <summary>
/// D12: totals per modality, so rankings can be separated (Ultimate Team never mixes into real clubs without asking).
/// Left out of the JSON while every championship is real clubs.
/// </summary>
public sealed record PublicModalityStats(string Modality, IReadOnlyList<PublicPlayerStats> Players, PublicHighlights Highlights);

/// <summary>
/// E6 (D26): consolidated numbers of one category (modality), never mixed with the others. Career, versions and events
/// use official championships (no friendlies); the Griffy Rating also counts friendlies and walkovers (DP-50). In Pro
/// Clubs the competitor is the team (DP-51).
/// </summary>
public sealed record PublicCategoryStats(
    string Modality,
    PublicStatsBlock Career,
    IReadOnlyList<PublicVersionStats> Versions,
    IReadOnlyList<PublicEventStats> Events,
    IReadOnlyList<PublicRating> Ratings);

public sealed record PublicEventStats(Guid EventId, IReadOnlyList<PublicPlayerStats> Players, PublicHighlights Highlights);

/// <summary>Rating rounded to whole points; <see cref="History"/> lists every match that moved it.</summary>
public sealed record PublicRating(Guid ParticipantId, int Rating, int Played, int Wins, int Draws, int Losses, IReadOnlyList<PublicRatingChange> History);

public sealed record PublicRatingChange(Guid MatchId, Guid OpponentId, int Before, int After);

public sealed record PublicVersionStats(string GameVersion, IReadOnlyList<PublicPlayerStats> Players, PublicHighlights Highlights);

public sealed record PublicPlayerStats(
    Guid ParticipantId,
    int Played,
    int Wins,
    int Draws,
    int Losses,
    int GoalsFor,
    int GoalsAgainst,
    int GoalDifference,
    int Points,
    int PossiblePoints,
    decimal PointsPercentage,
    int LongestWinStreak,
    int LongestUnbeatenStreak,
    int LongestWinlessStreak,
    IReadOnlyList<string> RecentForm,
    PublicStatMatch? BiggestWin,
    PublicStatMatch? BiggestLoss);

public sealed record PublicStatMatch(Guid MatchId, Guid ParticipantId, Guid OpponentId, int GoalsFor, int GoalsAgainst);

public sealed record PublicLeader(IReadOnlyList<Guid> ParticipantIds, int Value, int Played);

public sealed record PublicHighlights(
    int Matches,
    int Goals,
    decimal AverageGoals,
    PublicLeader? TopScorer,
    PublicLeader? BestDefence,
    PublicLeader? MostWins,
    PublicLeader? MostPlayed,
    PublicLeader? BestCampaign,
    PublicLeader? LongestWinStreak,
    PublicLeader? LongestUnbeatenStreak,
    PublicStatMatch? BiggestWin);

public static class PublicStatsBuilder
{
    /// <summary>
    /// Builds statistics. <paramref name="includeDemo"/> (admin only) adds demo seasons to the per-season list;
    /// career and game-version totals always use real championships only.
    /// </summary>
    public static async Task<PublicStats> BuildAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct, bool includeDemo = false)
    {
        var seasons = await db.Seasons.AsNoTracking()
            .Where(s => s.Status != SeasonStatus.Draft && s.ArchivedAt == null && (includeDemo || !s.IsDemo))
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
        var seasonIds = seasons.Select(s => s.Id).ToList();
        var matches = await db.Matches.AsNoTracking().Where(m => seasonIds.Contains(m.SeasonId)).ToListAsync(ct);
        var versions = await db.GameVersions.AsNoTracking().ToDictionaryAsync(v => v.Id, v => v.Name, ct);
        var demoParticipants = includeDemo ? [] : await db.Participants.AsNoTracking().Where(p => p.IsDemo).Select(p => p.Id).ToHashSetAsync(ct);

        var bySeason = seasons.ToDictionary(s => s.Id, s => ToStatMatches(s, matches.Where(m => m.SeasonId == s.Id), demoParticipants));
        var individual = new Dictionary<Guid, SeasonIndividual>();
        foreach (var season in seasons.Where(SheetRules.IsOn))
        {
            individual[season.Id] = await IndividualStatsService.LoadAsync(db, season, ct);
        }

        var clubsCareer = ClubsCareer(seasons.Where(s => !s.IsDemo && s.Category != CompetitionCategory.Friendly && individual.ContainsKey(s.Id))
            .Select(s => individual[s.Id]));
        // 1x1 career (real clubs and Ultimate Team): the competitor is the player.
        var real = seasons.Where(s => !s.IsDemo && s.Category != CompetitionCategory.Friendly && s.Modality != Modality.Clubs).ToList();
        // DP-31 (03/12/2026): Clubs numbers of each player who played (team results in the matches they played),
        // shown apart from the 1x1 career and summed with it on the profile.
        var officialClubs = seasons.Where(s => !s.IsDemo && s.Category != CompetitionCategory.Friendly && s.Modality == Modality.Clubs).ToList();
        var clubs = await ClubsHistory.LoadAsync(db, officialClubs, matches, demoParticipants, ct);
        var clubsPlayers = clubs.Values.SelectMany(c => c.Players).ToHashSet();
        var clubsMatches = clubs.Values.SelectMany(c => c.PlayerMatches).ToList();
        var teamIds = officialClubs.SelectMany(s => s.Divisions).SelectMany(d => d.Registrations).Select(r => r.ParticipantId).ToHashSet();
        PublicStatsBlock? PlayersOnly(IEnumerable<StatMatch> statMatches) => Block(statMatches, (players, highlights) =>
            new PublicStatsBlock(players.Where(p => !teamIds.Contains(p.ParticipantId)).ToList(), highlights));

        return new PublicStats(
            PublicStats.CurrentSchemaVersion,
            now,
            seasons.Select(s => Block(bySeason[s.Id], (players, highlights) =>
                new PublicSeasonStats(s.Id, players, highlights, individual.TryGetValue(s.Id, out var data) ? Individual(data) : null))).ToList(),
            Block(real.SelectMany(s => bySeason[s.Id]), (players, highlights) => new PublicStatsBlock(players, highlights)),
            real.GroupBy(s => s.GameVersionId)
                .Select(g => Block(g.SelectMany(s => bySeason[s.Id]), (players, highlights) => new PublicVersionStats(versions.GetValueOrDefault(g.Key, "?"), players, highlights)))
                .OrderBy(v => v.GameVersion, StringComparer.Ordinal)
                .ToList(),
            real.All(x => x.Modality == Modality.RealClubs)
                ? null
                : real.GroupBy(x => x.Modality).OrderBy(g => g.Key)
                    .Select(g => Block(g.SelectMany(x => bySeason[x.Id]), (players, highlights) => new PublicModalityStats(g.Key.ToString(), players, highlights)))
                    .ToList(),
            clubsCareer.Count == 0 ? null : clubsCareer,
            clubsPlayers.Count == 0 ? null : PlayersOnly(clubsMatches),
            clubsPlayers.Count == 0 ? null : PlayersOnly(real.SelectMany(s => bySeason[s.Id]).Concat(clubsMatches)),
            Categories(seasons.Where(s => !s.IsDemo).ToList(), bySeason, versions));
    }

    /// <summary>
    /// E6 (D26): per category, career, game versions and events from official championships, and the Griffy Rating
    /// from every non-demo result of the category (friendlies and walkovers included).
    /// </summary>
    private static List<PublicCategoryStats> Categories(List<Season> seasons, Dictionary<Guid, List<StatMatch>> bySeason, Dictionary<Guid, string> versions) =>
        seasons.GroupBy(s => s.Modality).OrderBy(g => g.Key)
            .Select(g =>
            {
                var official = g.Where(s => s.Category != CompetitionCategory.Friendly).ToList();
                return new PublicCategoryStats(
                    g.Key.ToString(),
                    Block(official.SelectMany(s => bySeason[s.Id]), (players, highlights) => new PublicStatsBlock(players, highlights)),
                    official.GroupBy(s => s.GameVersionId)
                        .Select(v => Block(v.SelectMany(s => bySeason[s.Id]), (players, highlights) => new PublicVersionStats(versions.GetValueOrDefault(v.Key, "?"), players, highlights)))
                        .OrderBy(v => v.GameVersion, StringComparer.Ordinal)
                        .ToList(),
                    official.GroupBy(s => s.EventId)
                        .Select(e => Block(e.SelectMany(s => bySeason[s.Id]), (players, highlights) => new PublicEventStats(e.Key, players, highlights)))
                        .Where(e => e.Highlights.Matches > 0)
                        .OrderBy(e => e.EventId)
                        .ToList(),
                    Ratings(g.SelectMany(s => bySeason[s.Id])));
            })
            .Where(c => c.Ratings.Count > 0)
            .ToList();

    /// <summary>
    /// Current Griffy Rating of every competitor of one category, the same numbers stats.json publishes (used by the
    /// zigzag distribution and by the final criterion, DP-52). Competitors without matches are not listed (they are at 1500).
    /// </summary>
    public static async Task<Dictionary<Guid, RatingEntry>> CurrentRatingsAsync(IAppDbContext db, Modality modality, CancellationToken ct)
    {
        var seasons = await db.Seasons.AsNoTracking()
            .Where(s => s.Status != SeasonStatus.Draft && s.ArchivedAt == null && !s.IsDemo && s.Modality == modality)
            .ToListAsync(ct);
        var ids = seasons.Select(s => s.Id).ToList();
        var matches = await db.Matches.AsNoTracking().Where(m => ids.Contains(m.SeasonId)).ToListAsync(ct);
        var demo = await db.Participants.AsNoTracking().Where(p => p.IsDemo).Select(p => p.Id).ToHashSetAsync(ct);
        return GriffyRating.Calculate(seasons.SelectMany(s => ToStatMatches(s, matches.Where(m => m.SeasonId == s.Id), demo)))
            .ToDictionary(e => e.ParticipantId);
    }

    public static List<PublicRating> Ratings(IEnumerable<StatMatch> matches) =>
        GriffyRating.Calculate(matches)
            .Select(e => new PublicRating(e.ParticipantId, Round(e.Rating), e.Played, e.Wins, e.Draws, e.Losses,
                e.History.Select(h => new PublicRatingChange(h.MatchId, h.OpponentId, Round(h.Before), Round(h.After))).ToList()))
            .ToList();

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static PublicIndividualStats Individual(SeasonIndividual data) => new(
        data.Summary.Players.Select(p => new PublicIndividualPlayer(p.ParticipantId, p.TeamId, p.Matches, p.Goals, p.Assists, p.ManOfTheMatch)).ToList(),
        data.Summary.Goalkeepers.Select(g => new PublicGoalkeeper(g.ParticipantId, g.TeamId, g.Matches, g.GoalsConceded, g.Average)).ToList(),
        data.Selection is { } selection
            ? new PublicAllStars("organizer", selection.Players.Select(p => new PublicAllStar(p.ParticipantId, p.Position.ToString())).ToList())
            : new PublicAllStars("auto", data.Summary.AllStars.Select(p => new PublicAllStar(p.ParticipantId, p.Position.ToString())).ToList()));

    private static List<PublicClubsCareer> ClubsCareer(IEnumerable<SeasonIndividual> seasons) =>
        seasons.SelectMany(s => s.Summary.Players)
            .GroupBy(p => p.ParticipantId)
            .Select(g => new PublicClubsCareer(g.Key, g.Count(), g.Sum(p => p.Matches), g.Sum(p => p.Goals), g.Sum(p => p.Assists), g.Sum(p => p.ManOfTheMatch)))
            .OrderByDescending(p => p.Goals)
            .ThenByDescending(p => p.Assists)
            .ThenBy(p => p.ParticipantId)
            .ToList();

    /// <summary>Official results only (confirmed, corrected or walkover); voided and scheduled matches are ignored.</summary>
    public static List<StatMatch> ToStatMatches(Season season, IEnumerable<Match> matches, IReadOnlySet<Guid> excluded) =>
        matches
            .Where(m => m.OfficialResult is not null && !excluded.Contains(m.HomeId) && !excluded.Contains(m.AwayId))
            .Select(m => new StatMatch(
                m.Id, m.HomeId, m.AwayId, m.OfficialResult!.HomeGoals, m.OfficialResult.AwayGoals, m.FirstRecordedAt!.Value,
                season.Rules.PointsWin, season.Rules.PointsDraw, season.Rules.PointsLoss, m.OfficialResult.BothLose))
            .ToList();

    private static T Block<T>(IEnumerable<StatMatch> matches, Func<IReadOnlyList<PublicPlayerStats>, PublicHighlights, T> create)
    {
        var players = StatsCalculator.Players(matches);
        var h = StatsCalculator.Highlight(players);
        var ordered = players
            .OrderByDescending(p => p.Points)
            .ThenByDescending(p => p.GoalDifference)
            .ThenByDescending(p => p.GoalsFor)
            .ThenBy(p => p.ParticipantId)
            .Select(ToPublic)
            .ToList();
        return create(ordered, new PublicHighlights(
            h.Matches,
            h.Goals,
            h.Matches == 0 ? 0 : Math.Round((decimal)h.Goals / h.Matches, 2, MidpointRounding.AwayFromZero),
            Leader(h.TopScorer),
            Leader(h.BestDefence),
            Leader(h.MostWins),
            Leader(h.MostPlayed),
            Leader(h.BestCampaign),
            Leader(h.LongestWinStreak),
            Leader(h.LongestUnbeatenStreak),
            Match(h.BiggestWin)));
    }

    private static PublicPlayerStats ToPublic(PlayerStats p) => new(
        p.ParticipantId, p.Played, p.Wins, p.Draws, p.Losses, p.GoalsFor, p.GoalsAgainst, p.GoalDifference, p.Points, p.PossiblePoints,
        p.PointsPercentage, p.LongestWinStreak, p.LongestUnbeatenStreak, p.LongestWinlessStreak,
        p.RecentForm.Select(o => o.ToString()).ToList(), Match(p.BiggestWin), Match(p.BiggestLoss));

    private static PublicLeader? Leader(Leader? l) => l is null ? null : new PublicLeader(l.ParticipantIds, l.Value, l.Played);

    private static PublicStatMatch? Match(PlayerMatch? m) =>
        m is null ? null : new PublicStatMatch(m.MatchId, m.ParticipantId, m.OpponentId, m.GoalsFor, m.GoalsAgainst);
}
