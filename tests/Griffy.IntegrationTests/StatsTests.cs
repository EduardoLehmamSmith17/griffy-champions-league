using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Announcements;
using Griffy.Application.Competitions;
using Griffy.Application.Matches;
using Griffy.Application.Statistics;
using Shouldly;

namespace Griffy.IntegrationTests;

public sealed class StatsTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(SeasonDto Season, List<MatchDto> Matches)> ArrangeAsync(HttpClient client, string prefix)
    {
        var season = await Scenarios.SeasonInProgressAsync(api, client, prefix);
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync(
            $"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/fixtures", null, Ct));
        return (season, matches);
    }

    private Task<HttpResponseMessage> Post<T>(HttpClient client, string url, T body) => client.PostAsJsonAsync(url, body, ApiWithDatabase.Json, Ct);

    private async Task<JsonElement> PublishedAsync(string file) =>
        JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, file), Ct));

    private static JsonElement Player(JsonElement block, Guid id) =>
        block.GetProperty("players").EnumerateArray().Single(p => p.GetProperty("participantId").GetGuid() == id);

    [Fact]
    public async Task Stats_use_corrected_scores_ignore_voids_and_count_walkovers()
    {
        var client = api.Client();
        var (season, matches) = await ArrangeAsync(client, "Sts");
        var group = matches.Where(m => m.GroupName == "A").ToList();
        var corrected = group[0];
        var voided = group[1];
        var walkover = group[2];
        var home = corrected.Home.ParticipantId;

        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{corrected.Id}/confirm", new ScoreInput(1, 0, null, null, null)));
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{corrected.Id}/correct", new ScoreInput(4, 0, null, "Placar lançado errado.", null)));
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{voided.Id}/confirm", new ScoreInput(9, 9, null, null, null)));
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{voided.Id}/void", new VoidInput("Jogado com elenco errado.")));
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{walkover.Id}/walkover", new WalkoverInput(walkover.Away.ParticipantId, "Mandante não compareceu.")));

        var stats = await PublishedAsync("stats.json");
        var block = stats.GetProperty("seasons").EnumerateArray().Single(s => s.GetProperty("seasonId").GetGuid() == season.Id);
        var highlights = block.GetProperty("highlights");
        highlights.GetProperty("matches").GetInt32().ShouldBe(2); // corrected + walkover; the void is out
        highlights.GetProperty("goals").GetInt32().ShouldBe(5); // 4x0 + WO 1x0; never the voided 9x9

        var player = Player(block, home);
        player.GetProperty("goalsFor").GetInt32().ShouldBeGreaterThanOrEqualTo(4);
        player.GetProperty("biggestWin").GetProperty("goalsFor").GetInt32().ShouldBe(4);
        Player(block, walkover.Away.ParticipantId).GetProperty("wins").GetInt32().ShouldBeGreaterThanOrEqualTo(1);

        // Career sums every real championship, so it includes these numbers too.
        Player(stats.GetProperty("career"), home).GetProperty("goalsFor").GetInt32().ShouldBeGreaterThanOrEqualTo(4);
        // E6: the same official results feed every level of the category (event, version, career) and the rating.
        var category = stats.GetProperty("categories").EnumerateArray().Single(c => c.GetProperty("modality").GetString() == "RealClubs");
        var eventBlock = category.GetProperty("events").EnumerateArray().Single(e => e.GetProperty("eventId").GetGuid() == season.Id);
        eventBlock.GetProperty("highlights").GetProperty("matches").GetInt32().ShouldBe(2);
        eventBlock.GetProperty("highlights").GetProperty("goals").GetInt32().ShouldBe(5);
        foreach (var level in new[] { category.GetProperty("career") }.Concat(category.GetProperty("versions").EnumerateArray()).Append(eventBlock))
        {
            // Consolidated totals are the sum of the matches: every goal scored is a goal for someone.
            level.GetProperty("players").EnumerateArray().Sum(p => p.GetProperty("goalsFor").GetInt32())
                .ShouldBe(level.GetProperty("highlights").GetProperty("goals").GetInt32());
        }

        var histories = category.GetProperty("ratings").EnumerateArray()
            .SelectMany(r => r.GetProperty("history").EnumerateArray().Select(h => (Id: r.GetProperty("participantId").GetGuid(), Change: h)))
            .ToList();
        histories.ShouldNotContain(h => h.Change.GetProperty("matchId").GetGuid() == voided.Id);
        histories.Count(h => h.Change.GetProperty("matchId").GetGuid() == walkover.Id).ShouldBe(2);
        var win = histories.Single(h => h.Id == home && h.Change.GetProperty("matchId").GetGuid() == corrected.Id).Change;
        win.GetProperty("after").GetInt32().ShouldBeGreaterThan(win.GetProperty("before").GetInt32());

        // The admin sees the same current rating (zigzag "ordenar pelo Griffy Rating"), best first.
        var ratings = await api.ReadAsync<List<RatingDto>>(await client.GetAsync("/api/ratings/RealClubs", Ct));
        ratings.Select(r => r.Rating).ShouldBeInOrder(SortDirection.Descending);
        var published = category.GetProperty("ratings").EnumerateArray().Single(r => r.GetProperty("participantId").GetGuid() == home);
        ratings.Single(r => r.ParticipantId == home).Rating.ShouldBe(published.GetProperty("rating").GetInt32());
    }

    [Fact]
    public async Task Friendlies_move_the_griffy_rating_but_stay_out_of_the_consolidated_numbers()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Fri", category: Griffy.Domain.Competition.CompetitionCategory.Friendly);
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync(
            $"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/fixtures", null, Ct));
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{matches[0].Id}/confirm", new ScoreInput(3, 0, null, null, null)));

        var stats = await PublishedAsync("stats.json");
        var category = stats.GetProperty("categories").EnumerateArray().Single(c => c.GetProperty("modality").GetString() == "RealClubs");
        category.GetProperty("events").EnumerateArray().ShouldNotContain(e => e.GetProperty("eventId").GetGuid() == season.Id);
        var rating = category.GetProperty("ratings").EnumerateArray().Single(r => r.GetProperty("participantId").GetGuid() == matches[0].Home.ParticipantId);
        rating.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("matchId").GetGuid()).ShouldContain(matches[0].Id);
        rating.GetProperty("rating").GetInt32().ShouldBeGreaterThan(1500);
        category.GetProperty("career").GetProperty("players").EnumerateArray()
            .ShouldNotContain(p => p.GetProperty("participantId").GetGuid() == matches[0].Home.ParticipantId);
    }

    [Fact]
    public async Task Dashboard_summarises_the_current_season_and_only_active_real_notices()
    {
        var client = api.Client();
        var (season, matches) = await ArrangeAsync(client, "Dsh");
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{matches[0].Id}/confirm", new ScoreInput(2, 2, null, null, null)));

        await api.ReadAsync<AnnouncementDto>(await Post(client, "/api/announcements", new AnnouncementInput("Rodada liberada", "Prazo até domingo.", null, false)));
        await api.ReadAsync<AnnouncementDto>(await Post(client, "/api/announcements", new AnnouncementInput("Aviso vencido", "Já passou.", new DateOnly(2020, 1, 1), false)));
        await api.ReadAsync<AnnouncementDto>(await Post(client, "/api/announcements", new AnnouncementInput("Aviso de teste", "Demonstração.", null, true)));

        var dashboard = await PublishedAsync("dashboard.json");
        var current = dashboard.GetProperty("currentSeason");
        current.GetProperty("seasonId").GetGuid().ShouldBe(season.Id);
        current.GetProperty("participants").GetInt32().ShouldBe(6);
        current.GetProperty("played").GetInt32().ShouldBe(1);
        current.GetProperty("pending").GetInt32().ShouldBe(matches.Count - 1);
        current.GetProperty("goals").GetInt32().ShouldBe(4);
        current.GetProperty("recentMatchIds")[0].GetGuid().ShouldBe(matches[0].Id);
        current.GetProperty("upcomingMatchIds").GetArrayLength().ShouldBe(5);

        var titles = dashboard.GetProperty("announcements").EnumerateArray().Select(a => a.GetProperty("title").GetString()).ToList();
        titles.ShouldContain("Rodada liberada");
        titles.ShouldNotContain("Aviso vencido");
        titles.ShouldNotContain("Aviso de teste");

        // Admin sees the same numbers (same builder) plus names.
        var admin = await api.ReadAsync<AdminDashboard>(await client.GetAsync("/api/dashboard", Ct));
        admin.Dashboard.CurrentSeason!.Goals.ShouldBe(4);
        var adminStats = await api.ReadAsync<AdminStats>(await client.GetAsync("/api/stats", Ct));
        adminStats.Names[matches[0].Home.ParticipantId].ShouldStartWith("Dsh Jogador");
    }

    [Fact]
    public async Task Announcements_are_validated_as_plain_text()
    {
        var client = api.Client();
        var response = await Post(client, "/api/announcements", new AnnouncementInput("x", "", null, false));
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Published_stats_and_dashboard_match_shared_contract_fixtures()
    {
        var client = api.Client();
        var (_, matches) = await ArrangeAsync(client, "Cts");
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{matches[0].Id}/confirm", new ScoreInput(2, 1, null, null, null)));
        await api.ReadAsync<AnnouncementDto>(await Post(client, "/api/announcements", new AnnouncementInput("Aviso contrato", "Texto.", new DateOnly(2099, 1, 1), false)));

        var stats = await PublishedAsync("stats.json");
        var fixture = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures", "stats.example.json"), Ct));
        Keys(stats).ShouldBe(Keys(fixture));
        var season = stats.GetProperty("seasons")[0];
        var fixtureSeason = fixture.GetProperty("seasons")[0];
        Keys(season).ShouldBe(Keys(fixtureSeason));
        Keys(season.GetProperty("players")[0]).ShouldBe(Keys(fixtureSeason.GetProperty("players")[0]));
        Keys(season.GetProperty("highlights")).ShouldBe(Keys(fixtureSeason.GetProperty("highlights")));
        Keys(season.GetProperty("highlights").GetProperty("topScorer")).ShouldBe(Keys(fixtureSeason.GetProperty("highlights").GetProperty("topScorer")));
        Keys(season.GetProperty("highlights").GetProperty("biggestWin")).ShouldBe(Keys(fixtureSeason.GetProperty("highlights").GetProperty("biggestWin")));
        var category = stats.GetProperty("categories")[0];
        var fixtureCategory = fixture.GetProperty("categories")[0];
        Keys(category).ShouldBe(Keys(fixtureCategory));
        Keys(category.GetProperty("versions")[0]).ShouldBe(Keys(fixtureCategory.GetProperty("versions")[0]));
        Keys(category.GetProperty("events")[0]).ShouldBe(Keys(fixtureCategory.GetProperty("events")[0]));
        Keys(category.GetProperty("ratings")[0]).ShouldBe(Keys(fixtureCategory.GetProperty("ratings")[0]));
        Keys(category.GetProperty("ratings")[0].GetProperty("history")[0]).ShouldBe(Keys(fixtureCategory.GetProperty("ratings")[0].GetProperty("history")[0]));

        var dashboard = await PublishedAsync("dashboard.json");
        var dashboardFixture = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures", "dashboard.example.json"), Ct));
        Keys(dashboard).ShouldBe(Keys(dashboardFixture));
        Keys(dashboard.GetProperty("currentSeason")).ShouldBe(Keys(dashboardFixture.GetProperty("currentSeason")));
        Keys(dashboard.GetProperty("announcements")[0]).ShouldBe(Keys(dashboardFixture.GetProperty("announcements")[0]));
    }

    private static List<string> Keys(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
}
