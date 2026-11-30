using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Competitions;
using Griffy.Application.Matches;
using Griffy.Domain.Matches;
using Shouldly;

namespace Griffy.IntegrationTests;

public sealed class MatchTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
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

    [Fact]
    public async Task Fixtures_follow_the_drawn_groups_once()
    {
        var client = api.Client();
        var (season, matches) = await ArrangeAsync(client, "Fx");

        matches.Count.ShouldBe(12); // 2 groups of 3, home and away (template default)
        matches.ShouldAllBe(m => m.State == MatchState.Scheduled && m.Stage == MatchStage.Group);
        matches.GroupBy(m => m.GroupName).Select(g => g.Count()).ShouldBe([6, 6]);
        var again = await client.PostAsync($"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/fixtures", null, Ct);
        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Fixtures_require_the_confirmed_draw()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonAsync(api, client, "Fnd");
        var response = await client.PostAsync($"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/fixtures", null, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Results_corrections_walkovers_and_voids_drive_the_derived_standings()
    {
        var client = api.Client();
        var (season, matches) = await ArrangeAsync(client, "Std");
        var group = matches.Where(m => m.GroupName == "A").ToList();
        var first = group[0];

        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{first.Id}/confirm", new ScoreInput(1, 1, null, null, "conferido no print")));
        var corrected = await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{first.Id}/correct", new ScoreInput(2, 1, null, "Placar lançado errado.", null)));
        corrected.Events.Count.ShouldBe(2);
        corrected.HomeGoals.ShouldBe(2);

        // DP-07: WO counts in the table like a normal result.
        var wo = await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{group[1].Id}/walkover", new WalkoverInput(group[1].Home.ParticipantId, "Visitante não compareceu no prazo.")));
        wo.State.ShouldBe(MatchState.Walkover);

        var standings = await api.ReadAsync<List<StandingTableDto>>(await client.GetAsync($"/api/seasons/{season.Id}/standings", Ct));
        var table = standings.Single(t => t.Group == "A");
        table.Rows.Sum(r => r.Played).ShouldBe(4);
        table.Rows.Single(r => r.ParticipantId == first.Home.ParticipantId).GoalsFor.ShouldBeGreaterThanOrEqualTo(2);

        // Void: the match leaves the table.
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{first.Id}/void", new VoidInput("Jogado com elenco errado.")));
        standings = await api.ReadAsync<List<StandingTableDto>>(await client.GetAsync($"/api/seasons/{season.Id}/standings", Ct));
        standings.Single(t => t.Group == "A").Rows.Sum(r => r.Played).ShouldBe(2);

        // Published standings follow the same derived numbers.
        var published = await PublishedAsync("standings.json");
        var publishedTable = published.GetProperty("tables").EnumerateArray()
            .Single(t => t.GetProperty("seasonId").GetGuid() == season.Id && t.GetProperty("group").GetString() == "A");
        publishedTable.GetProperty("rows").EnumerateArray().Sum(r => r.GetProperty("played").GetInt32()).ShouldBe(2);
    }

    [Fact]
    public async Task Publication_has_public_history_but_never_private_notes_or_evidence()
    {
        var client = api.Client();
        var (_, matches) = await ArrangeAsync(client, "Prv");
        var match = matches[0];
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{match.Id}/confirm", new ScoreInput(3, 0, null, null, "NOTA-PRIVADA-XYZ")));
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{match.Id}/correct", new ScoreInput(3, 1, null, "Gol do visitante não contado.", null)));
        var withLink = await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{match.Id}/evidence/link", new EvidenceLinkInput("https://video.example/LINK-PRIVADO")));
        withLink.Evidence.Count.ShouldBe(1);

        var raw = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "matches.json"), Ct);
        raw.ShouldNotContain("NOTA-PRIVADA-XYZ");
        raw.ShouldNotContain("LINK-PRIVADO");
        raw.ShouldContain("Gol do visitante não contado.");
    }

    [Fact]
    public async Task Published_matches_and_standings_match_shared_contract_fixtures()
    {
        var client = api.Client();
        var (_, matches) = await ArrangeAsync(client, "Ctm");
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{matches[0].Id}/confirm", new ScoreInput(2, 1, null, null, null)));

        var published = await PublishedAsync("matches.json");
        var fixture = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures", "matches.example.json"), Ct));
        Keys(published).ShouldBe(Keys(fixture));
        var publishedMatch = published.GetProperty("matches").EnumerateArray().Single(m => m.GetProperty("id").GetGuid() == matches[0].Id);
        Keys(publishedMatch).ShouldBe(Keys(fixture.GetProperty("matches")[0]));
        Keys(publishedMatch.GetProperty("history")[0]).ShouldBe(Keys(fixture.GetProperty("matches")[0].GetProperty("history")[0]));

        var standings = await PublishedAsync("standings.json");
        var standingsFixture = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures", "standings.example.json"), Ct));
        Keys(standings).ShouldBe(Keys(standingsFixture));
        Keys(standings.GetProperty("tables")[0]).ShouldBe(Keys(standingsFixture.GetProperty("tables")[0]));
        Keys(standings.GetProperty("tables")[0].GetProperty("rows")[0]).ShouldBe(Keys(standingsFixture.GetProperty("tables")[0].GetProperty("rows")[0]));
    }

    [Fact]
    public async Task Punishments_change_the_table_publicly_and_follow_later_corrections()
    {
        var client = api.Client();
        var (season, matches) = await ArrangeAsync(client, "Pun");
        var groupA = matches.Where(m => m.GroupName == "A").ToList();
        var fixedMatch = groupA[0];

        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{fixedMatch.Id}/collusion", new CollusionInput("Resultado combinado comprovado pela gravação.")));
        var table = (await api.ReadAsync<List<StandingTableDto>>(await client.GetAsync($"/api/seasons/{season.Id}/standings", Ct))).Single(t => t.Group == "A");
        var home = table.Rows.Single(r => r.ParticipantId == fixedMatch.Home.ParticipantId);
        (home.Losses, home.GoalsAgainst, home.Points, home.PenaltyPoints).ShouldBe((1, 3, -3, 3));

        var standings = await PublishedAsync("standings.json");
        standings.GetProperty("penalties").EnumerateArray().Count(p => p.GetProperty("matchId").GetString() == fixedMatch.Id.ToString()).ShouldBe(2);

        // Correcting the punished match revokes its penalties (nothing is deleted).
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{fixedMatch.Id}/correct", new ScoreInput(1, 0, null, "Combinação não confirmada após revisão.", null)));
        table = (await api.ReadAsync<List<StandingTableDto>>(await client.GetAsync($"/api/seasons/{season.Id}/standings", Ct))).Single(t => t.Group == "A");
        table.Rows.ShouldAllBe(r => r.PenaltyPoints == 0);

        // Anti-game: the offender loses 1 x 0.
        var anti = await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{groupA[1].Id}/anti-game", new AntiGameInput(groupA[1].Home.ParticipantId, "Segurou o resultado, provas anexadas.")));
        (anti.State, anti.HomeGoals, anti.AwayGoals).ShouldBe((MatchState.Forfeit, 0, 1));

        // Exclusion: every remaining match of the player becomes a walkover for the opponent.
        var excluded = groupA[2].Away.ParticipantId;
        var after = await api.ReadAsync<List<MatchDto>>(await Post(client, $"/api/seasons/{season.Id}/exclude", new ExcludeInput(excluded, "Reincidência em resultado combinado.")));
        after.Where(m => m.Home.ParticipantId == excluded || m.Away.ParticipantId == excluded).ShouldAllBe(m => m.State != MatchState.Scheduled);
        after.Where(m => m.State == MatchState.Walkover).ShouldAllBe(m => m.Events[m.Events.Count - 1].PublicReason!.StartsWith("Exclusão", StringComparison.Ordinal));
    }

    private static List<string> Keys(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
}
