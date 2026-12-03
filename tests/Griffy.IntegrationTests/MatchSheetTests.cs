using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Draws;
using Griffy.Application.Matches;
using Griffy.Application.Participants;
using Griffy.Application.Teams;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Griffy.Domain.Participants;
using Griffy.Domain.Teams;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>MVP 2, M5 (D17): Clubs match sheets, individual rankings, team of the championship and publication.</summary>
public sealed class MatchSheetTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Clubs_without_individual_stats_has_no_sheet_and_publishes_nothing_of_it()
    {
        var (client, season, teams, players, matches) = await SetupAsync("Desligado", individualStats: false);
        (await client.PostAsJsonAsync($"/api/matches/{matches[0].Id}/confirm", new ScoreInput(1, 0, null, null, null), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        (await client.PutAsJsonAsync($"/api/matches/{matches[0].Id}/sheet", new SheetInput([new SheetLine(players[1].Id, teams[0].Id, Goals: 1)], 0, 0, null), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using (var print = CatalogAndParticipantsTests.Form(CatalogAndParticipantsTests.Png(), "sumula.png"))
        {
            (await client.PostAsync($"/api/matches/{matches[0].Id}/evidence/sheet", print, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        (await api.ReadAsync<IndividualStatsDto>(await client.GetAsync($"/api/seasons/{season.Id}/individual-stats", Ct))).Enabled.ShouldBeFalse();
        using var stats = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "stats.json"), Ct));
        stats.RootElement.GetProperty("seasons").EnumerateArray().Single(x => x.GetProperty("seasonId").GetGuid() == season.Id)
            .TryGetProperty("individual", out _).ShouldBeFalse();
        using var seasons = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "seasons.json"), Ct));
        seasons.RootElement.GetProperty("seasons").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == season.Id)
            .GetProperty("clubsRules").TryGetProperty("individualStats", out _).ShouldBeFalse();
        (await client.GetStringAsync($"/api/seasons/{season.Id}/regulation", Ct)).ShouldNotContain("Estatísticas individuais");
    }

    [Fact]
    public async Task Clubs_match_sheets_feed_individual_rankings_and_follow_corrections()
    {
        var (client, season, teams, players, matches) = await SetupAsync("Ligado", individualStats: true);
        var match = matches[0];
        var (home, away) = (match.Home.ParticipantId, match.Away.ParticipantId);
        Guid Keeper(Guid team) => players[teams.FindIndex(t => t.Id == team) * 2].Id;
        Guid Forward(Guid team) => players[(teams.FindIndex(t => t.Id == team) * 2) + 1].Id;

        // 3 x 0: two goals by the home forward and one own goal by the away side.
        var sheet = new SheetInput(
            [
                new SheetLine(Keeper(home), home, Goalkeeper: true),
                new SheetLine(Forward(home), home, Goals: 2),
                new SheetLine(Keeper(away), away, Goalkeeper: true),
                new SheetLine(Forward(away), away),
            ],
            HomeOwnGoals: 0,
            AwayOwnGoals: 1,
            ManOfTheMatchId: Forward(home));
        (await client.PutAsJsonAsync($"/api/matches/{match.Id}/sheet", sheet, ApiWithDatabase.Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // no result yet

        (await client.PostAsJsonAsync($"/api/matches/{match.Id}/confirm", new ScoreInput(3, 0, null, null, null), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"/api/matches/{match.Id}/sheet", sheet with { AwayOwnGoals = 0 }, ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // 2 goals on the sheet, 3 on the score
        (await api.ReadAsync<MatchSheetDto>(await client.PutAsJsonAsync($"/api/matches/{match.Id}/sheet", sheet, ApiWithDatabase.Json, Ct))).Consistent.ShouldBeTrue();
        using (var print = CatalogAndParticipantsTests.Form(CatalogAndParticipantsTests.Png(), "sumula.png"))
        {
            var withPrint = await api.ReadAsync<MatchDto>(await client.PostAsync($"/api/matches/{match.Id}/evidence/sheet", print, Ct));
            withPrint.Evidence.ShouldContain(e => e.Kind == EvidenceKind.Sheet);
        }

        var stats = await api.ReadAsync<IndividualStatsDto>(await client.GetAsync($"/api/seasons/{season.Id}/individual-stats", Ct));
        stats.Enabled.ShouldBeTrue();
        stats.Players[0].ParticipantId.ShouldBe(Forward(home));
        stats.Players[0].Goals.ShouldBe(2);
        stats.Players[0].ManOfTheMatch.ShouldBe(1);
        stats.Players.Sum(p => p.Goals).ShouldBe(2); // the own goal counts for nobody
        stats.Goalkeepers.Select(g => g.ParticipantId).ShouldBe([Keeper(home), Keeper(away)]);
        var scorer = Forward(home);
        stats.Suggestion.ShouldContain(p => p.ParticipantId == scorer && p.Position == PlayerPosition.Forward);
        stats.Selection.ShouldBeNull();

        // Published: individual block, Clubs career and the regulation line; the sheet print stays private.
        using (var published = await StatsAsync())
        {
            var individual = SeasonStats(published, season.Id).GetProperty("individual");
            individual.GetProperty("players")[0].GetProperty("goals").GetInt32().ShouldBe(2);
            individual.GetProperty("allStars").GetProperty("source").GetString().ShouldBe("auto");
            published.RootElement.GetProperty("clubsCareer").EnumerateArray().ShouldContain(c => c.GetProperty("participantId").GetGuid() == scorer);
        }

        (await client.GetStringAsync($"/api/seasons/{season.Id}/regulation", Ct)).ShouldContain("Estatísticas individuais");

        // The organizer adjusts the team of the championship; reset goes back to the suggestion.
        var adjusted = await api.ReadAsync<IndividualStatsDto>(await client.PutAsJsonAsync($"/api/seasons/{season.Id}/individual-stats/all-stars",
            new AllStarInput([new AllStarPick(Forward(away), PlayerPosition.Forward)]), ApiWithDatabase.Json, Ct));
        adjusted.Selection!.Single().ParticipantId.ShouldBe(Forward(away));
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/individual-stats/all-stars",
            new AllStarInput([new AllStarPick(Keeper(home), PlayerPosition.Goalkeeper), new AllStarPick(Keeper(away), PlayerPosition.Goalkeeper)]), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using (var published = await StatsAsync())
        {
            SeasonStats(published, season.Id).GetProperty("individual").GetProperty("allStars").GetProperty("source").GetString().ShouldBe("organizer");
        }

        (await api.ReadAsync<IndividualStatsDto>(await client.DeleteAsync($"/api/seasons/{season.Id}/individual-stats/all-stars", Ct))).Selection.ShouldBeNull();

        // A correction that changes the score takes the sheet out of the rankings until it is fixed; a void too.
        (await client.PostAsJsonAsync($"/api/matches/{match.Id}/correct", new ScoreInput(2, 0, null, "Placar digitado errado", null), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        stats = await api.ReadAsync<IndividualStatsDto>(await client.GetAsync($"/api/seasons/{season.Id}/individual-stats", Ct));
        stats.Players.ShouldBeEmpty();
        stats.InconsistentMatchIds.ShouldBe([match.Id]);
        (await api.ReadAsync<MatchSheetDto>(await client.PutAsJsonAsync($"/api/matches/{match.Id}/sheet", sheet with { AwayOwnGoals = 0 }, ApiWithDatabase.Json, Ct)))
            .Consistent.ShouldBeTrue();
        (await api.ReadAsync<IndividualStatsDto>(await client.GetAsync($"/api/seasons/{season.Id}/individual-stats", Ct))).Players.Sum(p => p.Goals).ShouldBe(2);

        (await client.PostAsJsonAsync($"/api/matches/{match.Id}/void", new VoidInput("Partida anulada pela organização"), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        (await api.ReadAsync<IndividualStatsDto>(await client.GetAsync($"/api/seasons/{season.Id}/individual-stats", Ct))).Players.ShouldBeEmpty();
        using (var published = await StatsAsync())
        {
            SeasonStats(published, season.Id).GetProperty("individual").GetProperty("players").GetArrayLength().ShouldBe(0);
        }

        (await api.ReadAsync<List<MatchSheetDto>>(await client.DeleteAsync($"/api/matches/{match.Id}/sheet", Ct))).ShouldBeEmpty();
    }

    private async Task<JsonDocument> StatsAsync() => JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "stats.json"), Ct));

    private static JsonElement SeasonStats(JsonDocument stats, Guid seasonId) =>
        stats.RootElement.GetProperty("seasons").EnumerateArray().Single(x => x.GetProperty("seasonId").GetGuid() == seasonId);

    /// <summary>Clubs league of 2 teams (home and away), squads of goalkeeper (captain) + forward, frozen and drawn.</summary>
    private async Task<(HttpClient Client, SeasonDto Season, List<TeamDto> Teams, List<ParticipantDto> Players, List<MatchDto> Matches)> SetupAsync(string tag, bool individualStats)
    {
        var client = api.Client();
        var platforms = await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct));
        var ps5 = platforms.Single(p => p.Code == "PS5").Id;
        var versions = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));
        var fc27 = versions.Single(v => v.ShortName == "FC 27").Id;

        var teams = new List<TeamDto>();
        for (var i = 1; i <= 2; i++)
        {
            teams.Add(await api.ReadAsync<TeamDto>(await client.PostAsJsonAsync("/api/teams",
                new TeamInput($"Súmula {tag} {i}", $"S{tag[0]}{i}", "#C9A45C", null, ps5, false), ApiWithDatabase.Json, Ct)));
        }

        var players = new List<ParticipantDto>();
        for (var i = 1; i <= 4; i++)
        {
            players.Add(await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
                new ParticipantInput($"Súmula {tag} Jogador {i}", null, ParticipantStatus.Active, null, false, [ps5], []), ApiWithDatabase.Json, Ct)));
        }

        var rules = new ClubsRules(IndividualStats: individualStats);
        var created = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput($"Liga Súmula {tag}", "1", fc27, null, null, null, false, null, null, Modality: Modality.Clubs, ClubsRules: rules), ApiWithDatabase.Json, Ct));
        created.ClubsRules!.IndividualStats.ShouldBe(individualStats);
        var division = created.Divisions.Single();
        var league = division.Config with { Format = CompetitionFormat.League, HomeAndAway = true, FirstStagePolicy = PlatformPolicy.CompatiblePlatforms };
        var season = await api.ReadAsync<SeasonDto>(await client.PutAsJsonAsync($"/api/seasons/{created.Id}",
            new SeasonInput($"Liga Súmula {tag}", "1", fc27, null, null, null, false, null, [new DivisionInput(division.Id, division.Name, league)], Modality: Modality.Clubs, ClubsRules: rules),
            ApiWithDatabase.Json, Ct));
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/registrations", teams.Select(t => new RegistrationDto(t.Id, ps5, null)).ToList(), ApiWithDatabase.Json, Ct))
            .EnsureSuccessStatusCode();

        var roster = $"/api/seasons/{season.Id}/roster";
        for (var t = 0; t < 2; t++)
        {
            var added = await api.ReadAsync<List<RosterEntryDto>>(await client.PostAsJsonAsync($"{roster}/{teams[t].Id}", new RosterAddInput(players[t * 2].Id, PlayerPosition.Goalkeeper), ApiWithDatabase.Json, Ct));
            await api.ReadAsync<List<RosterEntryDto>>(await client.PostAsJsonAsync($"{roster}/{teams[t].Id}", new RosterAddInput(players[(t * 2) + 1].Id, PlayerPosition.Forward), ApiWithDatabase.Json, Ct));
            var keeper = added.Single(e => e.ParticipantId == players[t * 2].Id);
            await api.ReadAsync<List<RosterEntryDto>>(await client.PutAsJsonAsync($"{roster}/entries/{keeper.Id}", new RosterUpdateInput(PlayerPosition.Goalkeeper, RosterRole.Captain), ApiWithDatabase.Json, Ct));
        }

        await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct));
        var draw = await api.ReadAsync<DrawSummaryDto>(await client.PostAsJsonAsync($"/api/seasons/{season.Id}/draws", new PrepareDrawInput(division.Id, false), ApiWithDatabase.Json, Ct));
        await api.ReadAsync<DrawSummaryDto>(await client.PostAsync($"/api/draws/{draw.Id}/confirm", null, Ct));
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/fixtures", null, Ct));
        matches.Count.ShouldBe(2);
        return (client, season, teams, players, matches);
    }
}
