using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Draws;
using Griffy.Application.Inbox;
using Griffy.Application.Matches;
using Griffy.Application.Participants;
using Griffy.Application.Teams;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Inbox;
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

    [Fact]
    public async Task Clubs_titles_and_numbers_count_for_each_player_who_played()
    {
        var (client, season, teams, players, matches) = await SetupAsync("Carreira", individualStats: true);
        var (winner, loser) = (teams[0].Id, teams[1].Id);
        var (winnerKeeper, winnerForward, loserKeeper, loserForward) = (players[0].Id, players[1].Id, players[2].Id, players[3].Id);

        // The winners take both matches 1 x 0; the losing forward is in no sheet (never played).
        foreach (var match in matches)
        {
            var winnerHome = match.Home.ParticipantId == winner;
            (await client.PostAsJsonAsync($"/api/matches/{match.Id}/confirm", new ScoreInput(winnerHome ? 1 : 0, winnerHome ? 0 : 1, null, null, null), ApiWithDatabase.Json, Ct))
                .EnsureSuccessStatusCode();
            var sheet = new SheetInput(
                [
                    new SheetLine(winnerKeeper, winner, Goalkeeper: true),
                    new SheetLine(winnerForward, winner, Goals: 1),
                    new SheetLine(loserKeeper, loser, Goalkeeper: true),
                ],
                0,
                0,
                null);
            (await api.ReadAsync<MatchSheetDto>(await client.PutAsJsonAsync($"/api/matches/{match.Id}/sheet", sheet, ApiWithDatabase.Json, Ct))).Consistent.ShouldBeTrue();
        }

        var proposal = await api.ReadAsync<Griffy.Application.Honours.ClosingProposalDto>(await client.GetAsync($"/api/seasons/{season.Id}/closing", Ct));
        var podium = proposal.Divisions.Single();
        podium.ChampionId.ShouldBe(winner);
        await api.ReadAsync<Griffy.Application.Honours.ClosingProposalDto>(await client.PostAsJsonAsync($"/api/seasons/{season.Id}/close",
            new Griffy.Application.Honours.CloseSeasonInput([new Griffy.Application.Honours.DivisionPodiumInput(podium.DivisionId, winner, loser, null, null)]),
            ApiWithDatabase.Json, Ct));

        // M9 arts: champion card with the team and scorers card with the players of the sheets.
        (await client.GetAsync($"/api/arts?kind=Champion&format=Square&seasonId={season.Id}&divisionId={podium.DivisionId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var scorers = await client.GetAsync($"/api/arts?kind=TopScorers&format=Square&seasonId={season.Id}", Ct);
        scorers.StatusCode.ShouldBe(HttpStatusCode.OK);
        scorers.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");

        // Hall of Fame (DP-31): the title goes to both winners who played, the runner-up place to the loser who played.
        using (var hall = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "hall-of-fame.json"), Ct)))
        {
            List<Guid> Ranked(string key) => [.. hall.RootElement.GetProperty("rankings").EnumerateArray()
                .Single(r => r.GetProperty("key").GetString() == key).GetProperty("entries").EnumerateArray()
                .Select(e => e.GetProperty("participantId").GetGuid())];
            Ranked("champions").ShouldContain(winnerKeeper);
            Ranked("champions").ShouldContain(winnerForward);
            Ranked("champions").ShouldNotContain(winner); // a team is not a person in the Hall of Fame
            Ranked("runnersUp").ShouldContain(loserKeeper);
            Ranked("runnersUp").ShouldNotContain(loserForward);
            hall.RootElement.GetProperty("podiums").EnumerateArray()
                .Single(p => p.GetProperty("championId").GetGuid() == winner).GetProperty("modality").GetString().ShouldBe("Clubs");
        }

        // Profile numbers (stats.json): Clubs apart and summed with the 1x1 career.
        using var stats = await StatsAsync();
        JsonElement Player(string block, Guid id) => stats.RootElement.GetProperty(block).GetProperty("players").EnumerateArray()
            .Single(p => p.GetProperty("participantId").GetGuid() == id);
        Player("clubsPlayerCareer", winnerForward).GetProperty("played").GetInt32().ShouldBe(2);
        Player("clubsPlayerCareer", winnerForward).GetProperty("wins").GetInt32().ShouldBe(2);
        Player("clubsPlayerCareer", loserKeeper).GetProperty("losses").GetInt32().ShouldBe(2);
        Player("combinedCareer", winnerForward).GetProperty("played").GetInt32().ShouldBeGreaterThanOrEqualTo(2);
        stats.RootElement.GetProperty("clubsPlayerCareer").GetProperty("players").EnumerateArray()
            .ShouldNotContain(p => p.GetProperty("participantId").GetGuid() == loserForward || p.GetProperty("participantId").GetGuid() == winner);
    }

    [Fact]
    public async Task A_sheet_sent_by_link_names_a_man_of_the_match_from_the_two_teams_only()
    {
        var (client, season, teams, players, matches) = await SetupAsync("Craque", individualStats: true, teamCount: 3,
            schedule: new ScheduleSettings(CompetitorResults: true));
        var match = matches[0];
        var home = match.Home.ParticipantId;
        var outsider = teams.Single(t => t.Id != home && t.Id != match.Away.ParticipantId).Id;
        Guid Player(Guid team, int slot) => players[(teams.FindIndex(t => t.Id == team) * 2) + slot].Id;
        var invite = (await api.ReadAsync<InviteCreatedDto>(await client.PostAsJsonAsync("/api/invites",
            new InviteInput(season.Id, home, InviteKind.Captain), ApiWithDatabase.Json, Ct))).Invite.Id;

        Dictionary<string, object?> Result(Guid mvp) => new()
        {
            ["kind"] = "MatchResult",
            ["seasonId"] = season.Id,
            ["teamId"] = home,
            ["matchId"] = match.Id,
            ["homeGoals"] = 1,
            ["awayGoals"] = 0,
            ["shootoutWinnerId"] = null,
            ["sheet"] = new Dictionary<string, object?>
            {
                ["lines"] = new[]
                {
                    new Dictionary<string, object?> { ["participantId"] = Player(home, 0), ["goals"] = 0, ["assists"] = 0, ["goalkeeper"] = true },
                    new Dictionary<string, object?> { ["participantId"] = Player(home, 1), ["goals"] = 1, ["assists"] = 0, ["goalkeeper"] = false },
                },
                ["ownGoalsFor"] = 0,
                ["manOfTheMatchId"] = mvp,
            },
        };

        void Submit(Dictionary<string, object?> payload)
        {
            var submission = new RemoteSubmission(Guid.CreateVersion7(), invite, "MatchResult", JsonSerializer.Serialize(payload), true,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            api.Inbox.Queue.Add(submission);
            api.Inbox.Images[submission.Id] = CatalogAndParticipantsTests.Png();
        }

        // A player of a third team of the championship is not the man of this match.
        Submit(Result(Player(outsider, 1)));
        (await api.ReadAsync<PullResultDto>(await client.PostAsync("/api/inbox/pull", null, Ct))).Refused.ShouldBe(1);
        api.Inbox.Reported.ShouldContain(r => r.Reason != null && r.Reason.Contains("fora do elenco"));

        Submit(Result(Player(home, 1)));
        var second = await api.ReadAsync<PullResultDto>(await client.PostAsync("/api/inbox/pull", null, Ct));
        second.Refused.ShouldBe(0);
        second.Received.ShouldBe(1);
    }

    private async Task<JsonDocument> StatsAsync() => JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "stats.json"), Ct));

    private static JsonElement SeasonStats(JsonDocument stats, Guid seasonId) =>
        stats.RootElement.GetProperty("seasons").EnumerateArray().Single(x => x.GetProperty("seasonId").GetGuid() == seasonId);

    /// <summary>Clubs league of 2 teams (home and away), squads of goalkeeper (captain) + forward, frozen and drawn.</summary>
    private async Task<(HttpClient Client, SeasonDto Season, List<TeamDto> Teams, List<ParticipantDto> Players, List<MatchDto> Matches)> SetupAsync(string tag, bool individualStats, int teamCount = 2, ScheduleSettings? schedule = null)
    {
        var client = api.Client();
        var platforms = await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct));
        var ps5 = platforms.Single(p => p.Code == "PS5").Id;
        var versions = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));
        var fc27 = versions.Single(v => v.ShortName == "FC 27").Id;

        var teams = new List<TeamDto>();
        for (var i = 1; i <= teamCount; i++)
        {
            teams.Add(await api.ReadAsync<TeamDto>(await client.PostAsJsonAsync("/api/teams",
                new TeamInput($"Súmula {tag} {i}", $"S{tag[0]}{i}", "#C9A45C", null, ps5, false), ApiWithDatabase.Json, Ct)));
        }

        var players = new List<ParticipantDto>();
        for (var i = 1; i <= teamCount * 2; i++)
        {
            players.Add(await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
                new ParticipantInput($"Súmula {tag} Jogador {i}", null, ParticipantStatus.Active, null, false, [ps5], []), ApiWithDatabase.Json, Ct)));
        }

        var rules = new ClubsRules(IndividualStats: individualStats);
        var created = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput($"Liga Súmula {tag}", "1", fc27, null, null, null, false, null, null, Modality: Modality.Clubs, Schedule: schedule, ClubsRules: rules), ApiWithDatabase.Json, Ct));
        created.ClubsRules!.IndividualStats.ShouldBe(individualStats);
        var division = created.Divisions.Single();
        var league = division.Config with { Format = CompetitionFormat.League, HomeAndAway = true, FirstStagePolicy = PlatformPolicy.CompatiblePlatforms };
        var season = await api.ReadAsync<SeasonDto>(await client.PutAsJsonAsync($"/api/seasons/{created.Id}",
            new SeasonInput($"Liga Súmula {tag}", "1", fc27, null, null, null, false, null, [new DivisionInput(division.Id, division.Name, league)], Modality: Modality.Clubs, Schedule: schedule, ClubsRules: rules),
            ApiWithDatabase.Json, Ct));
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/registrations", teams.Select(t => new RegistrationDto(t.Id, ps5, null)).ToList(), ApiWithDatabase.Json, Ct))
            .EnsureSuccessStatusCode();

        var roster = $"/api/seasons/{season.Id}/roster";
        for (var t = 0; t < teamCount; t++)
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
        matches.Count.ShouldBe(teamCount * (teamCount - 1));
        return (client, season, teams, players, matches);
    }
}
