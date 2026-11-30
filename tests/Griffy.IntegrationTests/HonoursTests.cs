using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Competitions;
using Griffy.Application.Honours;
using Griffy.Application.Matches;
using Griffy.Domain.Competition;
using Griffy.Domain.Matches;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>PROMPT 07 end to end: groups → knockout (DP-22) → shootouts → closing → Hall of Fame → audited reopening.</summary>
public sealed class HonoursTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<HttpResponseMessage> Post<T>(HttpClient client, string url, T body) => client.PostAsJsonAsync(url, body, ApiWithDatabase.Json, Ct);

    private async Task<JsonElement> PublishedAsync(string file) =>
        JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, file), Ct));

    private async Task<List<MatchDto>> MatchesAsync(HttpClient client, Guid seasonId) =>
        await api.ReadAsync<List<MatchDto>>(await client.GetAsync($"/api/seasons/{seasonId}/matches", Ct));

    /// <summary>Plays the whole group stage: inside each group the earlier-drawn player always wins (2x0 in A, 3x0 in B), so every position is clear.</summary>
    private async Task<(SeasonDto Season, Guid Division)> GroupStageDoneAsync(HttpClient client, string prefix)
    {
        var season = await Scenarios.SeasonInProgressAsync(api, client, prefix);
        var division = season.Divisions.Single().Id;
        (await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division}/fixtures", null, Ct)).EnsureSuccessStatusCode();
        var matches = await MatchesAsync(client, season.Id);
        var order = matches.GroupBy(m => m.GroupName!).ToDictionary(g => g.Key, g => g.SelectMany(m => new[] { m.Home.ParticipantId, m.Away.ParticipantId }).Distinct().OrderBy(id => id).ToList());

        foreach (var m in matches)
        {
            var strength = order[m.GroupName!];
            var homeStronger = strength.IndexOf(m.Home.ParticipantId) < strength.IndexOf(m.Away.ParticipantId);
            var margin = m.GroupName == "A" ? 2 : 3;
            (await Post(client, $"/api/matches/{m.Id}/confirm", new ScoreInput(homeStronger ? margin : 0, homeStronger ? 0 : margin, null, null, null))).EnsureSuccessStatusCode();
        }

        return (season, division);
    }

    [Fact]
    public async Task Knockout_closing_hall_of_fame_and_reopening_work_end_to_end()
    {
        var client = api.Client();
        var (season, division) = await GroupStageDoneAsync(client, "Hof");

        // DP-22: 1st x 2nd of the other group, never the same group in the semifinals.
        var all = await api.ReadAsync<List<MatchDto>>(await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division}/knockout", null, Ct));
        var semis = all.Where(m => m.Stage == MatchStage.Knockout).ToList();
        semis.Count.ShouldBe(4); // two two-legged semifinals
        semis.ShouldAllBe(m => m.RoundName == "Semifinal");
        var groupOf = all.Where(m => m.Stage == MatchStage.Group).SelectMany(m => new[] { (m.Home.ParticipantId, m.GroupName), (m.Away.ParticipantId, m.GroupName) }).Distinct().ToDictionary(x => x.Item1, x => x.Item2);
        semis.ShouldAllBe(m => groupOf[m.Home.ParticipantId] != groupOf[m.Away.ParticipantId]);
        (await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division}/knockout", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Group results are locked once the bracket exists.
        var groupMatch = all.First(m => m.Stage == MatchStage.Group);
        (await Post(client, $"/api/matches/{groupMatch.Id}/correct", new ScoreInput(5, 5, null, "Tentativa depois do mata-mata.", null))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Semifinal 1 decided on aggregate; semifinal 2 level on aggregate → shootout required on the second leg.
        var ties = semis.GroupBy(m => m.TieId!).OrderBy(g => g.Key).ToList();
        foreach (var leg in ties[0].OrderBy(m => m.Leg))
        {
            (await Post(client, $"/api/matches/{leg.Id}/confirm", new ScoreInput(leg.Leg == 1 ? 0 : 2, 0, null, null, null))).EnsureSuccessStatusCode();
        }

        var first = ties[1].Single(m => m.Leg == 1);
        var second = ties[1].Single(m => m.Leg == 2);
        (await Post(client, $"/api/matches/{first.Id}/confirm", new ScoreInput(1, 0, null, null, null))).EnsureSuccessStatusCode();
        (await Post(client, $"/api/matches/{second.Id}/confirm", new ScoreInput(1, 0, null, null, null))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Post(client, $"/api/matches/{second.Id}/confirm", new ScoreInput(1, 0, second.Away.ParticipantId, null, null))).EnsureSuccessStatusCode();

        // Final and third-place match appear automatically.
        var knockout = (await MatchesAsync(client, season.Id)).Where(m => m.Stage == MatchStage.Knockout).ToList();
        var final = knockout.Single(m => m.RoundName == "Final");
        var third = knockout.Single(m => m.TieId == "3P");
        final.Away.ParticipantId.ShouldBe(second.Away.ParticipantId); // shootout winner went through
        (await Post(client, $"/api/matches/{final.Id}/confirm", new ScoreInput(1, 1, final.Away.ParticipantId, null, null))).EnsureSuccessStatusCode();
        (await Post(client, $"/api/matches/{third.Id}/confirm", new ScoreInput(2, 0, null, null, null))).EnsureSuccessStatusCode();

        // Closing: the system proposes the podium from the bracket; confirming it needs no reason.
        var proposal = await api.ReadAsync<ClosingProposalDto>(await client.GetAsync($"/api/seasons/{season.Id}/closing", Ct));
        proposal.CanClose.ShouldBeTrue();
        var podium = proposal.Divisions.Single();
        podium.Computed.ShouldBeTrue();
        podium.ChampionId.ShouldBe(final.Away.ParticipantId);
        podium.ThirdId.ShouldBe(third.Home.ParticipantId);
        podium.TitleWeight.ShouldBe(5);

        (await Post(client, $"/api/seasons/{season.Id}/close", new CloseSeasonInput([new DivisionPodiumInput(division, final.Home.ParticipantId, final.Away.ParticipantId, null, null)])))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // different from the proposal without a reason
        await api.ReadAsync<ClosingProposalDto>(await Post(client, $"/api/seasons/{season.Id}/close",
            new CloseSeasonInput([new DivisionPodiumInput(division, podium.ChampionId!.Value, podium.RunnerUpId, podium.ThirdId, null)])));

        var finished = await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season.Id}", Ct));
        finished.Status.ShouldBe(SeasonStatus.Finished);
        (await Post(client, $"/api/matches/{final.Id}/correct", new ScoreInput(2, 1, null, "Tentativa depois de encerrar.", null))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var hall = await PublishedAsync("hall-of-fame.json");
        var champions = hall.GetProperty("rankings").EnumerateArray().Single(r => r.GetProperty("key").GetString() == "champions").GetProperty("entries");
        var top = champions.EnumerateArray().Single(e => e.GetProperty("participantId").GetGuid() == podium.ChampionId);
        top.GetProperty("value").GetDecimal().ShouldBe(5m);
        top.GetProperty("composition")[0].GetProperty("label").GetString()!.ShouldContain("Hof Liga");
        hall.GetProperty("podiums").EnumerateArray().ShouldContain(p => p.GetProperty("championId").GetGuid() == podium.ChampionId && p.GetProperty("hadFinal").GetBoolean());

        // Audited reopening: titles are revoked with the public reason, never deleted.
        (await Post(client, $"/api/seasons/{season.Id}/reopen", new ReopenSeasonInput("x"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await api.ReadAsync<ClosingProposalDto>(await Post(client, $"/api/seasons/{season.Id}/reopen", new ReopenSeasonInput("Final jogada com elenco errado.")));
        hall = await PublishedAsync("hall-of-fame.json");
        hall.GetProperty("revoked").EnumerateArray().ShouldContain(r => r.GetProperty("reason").GetString() == "Final jogada com elenco errado.");
        hall.GetProperty("podiums").EnumerateArray().ShouldNotContain(p => p.GetProperty("season").GetString()!.StartsWith("Hof Liga", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rivalries_show_numbers_and_label_only_from_the_configured_minimum()
    {
        var client = api.Client();
        await GroupStageDoneAsync(client, "Riv");

        var rivalries = await PublishedAsync("rivalries.json");
        rivalries.GetProperty("minimumMatches").GetInt32().ShouldBe(10);
        // Only pairs from this test's championship (other tests in the class add their own matches).
        static bool OnlyRiv(JsonElement r) => r.GetProperty("seasons").EnumerateArray().All(x => x.GetString()!.StartsWith("Riv ", StringComparison.Ordinal));
        var pair = rivalries.GetProperty("rivalries").EnumerateArray().First(OnlyRiv);
        pair.GetProperty("matches").GetInt32().ShouldBe(2);
        pair.GetProperty("label").ValueKind.ShouldBe(JsonValueKind.Null); // 2 matches < 10

        await api.ReadAsync<SettingsDto>(await client.PutAsJsonAsync("/api/settings", new SettingsDto(2, 1), ApiWithDatabase.Json, Ct));
        rivalries = await PublishedAsync("rivalries.json");
        var labelled = rivalries.GetProperty("rivalries").EnumerateArray().First(OnlyRiv);
        labelled.GetProperty("label").GetString().ShouldBe("Dominance"); // 2 x 0: the stronger player is the "carrasco"
        labelled.GetProperty("dominant").ValueKind.ShouldBe(JsonValueKind.String);

        (await client.PutAsJsonAsync("/api/settings", new SettingsDto(1, 1), ApiWithDatabase.Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Historical_titles_import_by_player_name_and_rejects_unknown_players()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonAsync(api, client, "His", freeze: false);
        var names = (await api.ReadAsync<List<Griffy.Application.Participants.ParticipantDto>>(await client.GetAsync("/api/participants", Ct)))
            .Where(p => p.DisplayName.StartsWith("His ", StringComparison.Ordinal)).Select(p => p.DisplayName).Order(StringComparer.Ordinal).ToList();
        season.Id.ShouldNotBe(Guid.Empty);

        var header = string.Join(';', HonoursService.HistoricalColumns);
        var bad = await api.ReadAsync<HistoricalImportResult>(await Post(client, "/api/historical-import/preview",
            new HistoricalImportRequest($"{header}\nCopa Antiga · 2023;Única;FC 23;copa;3;Ninguém Cadastrado;;;nao\n", "Planilha do grupo")));
        bad.Rows.Single().Errors.ShouldContain(e => e.Contains("Ninguém Cadastrado", StringComparison.Ordinal));

        var csv = $"{header}\nLiga Antiga · 2024;Divisão 1;FC 24;principal;5;{names[0]};{names[1]};{names[2]};sim\n";
        var preview = await api.ReadAsync<HistoricalImportResult>(await Post(client, "/api/historical-import/preview", new HistoricalImportRequest(csv, "Planilha do grupo")));
        preview.Applied.ShouldBeFalse();
        preview.Titles.ShouldBe(3);
        var commit = await api.ReadAsync<HistoricalImportResult>(await Post(client, "/api/historical-import/commit", new HistoricalImportRequest(csv, "Planilha do grupo")));
        commit.Applied.ShouldBeTrue();

        var hall = await PublishedAsync("hall-of-fame.json");
        hall.GetProperty("podiums").EnumerateArray().ShouldContain(p => p.GetProperty("season").GetString() == "Liga Antiga · 2024" && p.GetProperty("source").GetString() == "Historical");
    }

    [Fact]
    public async Task Published_hall_of_fame_and_rivalries_match_shared_contract_fixtures()
    {
        var client = api.Client();
        await GroupStageDoneAsync(client, "Ctf");
        var header = string.Join(';', HonoursService.HistoricalColumns);
        var names = (await api.ReadAsync<List<Griffy.Application.Participants.ParticipantDto>>(await client.GetAsync("/api/participants", Ct)))
            .Where(p => p.DisplayName.StartsWith("Ctf ", StringComparison.Ordinal)).Select(p => p.DisplayName).Order(StringComparer.Ordinal).ToList();
        await api.ReadAsync<HistoricalImportResult>(await Post(client, "/api/historical-import/commit",
            new HistoricalImportRequest($"{header}\nContrato · 2024;Única;FC 24;principal;5;{names[0]};{names[1]};;sim\n", "Teste de contrato")));

        foreach (var (file, fixture) in new[] { ("hall-of-fame.json", "hall-of-fame.example.json"), ("rivalries.json", "rivalries.example.json") })
        {
            var published = await PublishedAsync(file);
            var expected = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures", fixture), Ct));
            Keys(published).ShouldBe(Keys(expected));
            foreach (var array in expected.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Array && p.Value.GetArrayLength() > 0))
            {
                if (published.GetProperty(array.Name).GetArrayLength() > 0)
                {
                    Keys(published.GetProperty(array.Name)[0]).ShouldBe(Keys(array.Value[0]), $"{file}: {array.Name}");
                }
            }
        }
    }

    private static List<string> Keys(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
}
