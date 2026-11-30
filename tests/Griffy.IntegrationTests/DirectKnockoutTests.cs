using System.Net.Http.Json;
using Griffy.Application.Competitions;
using Griffy.Application.Draws;
using Griffy.Application.Matches;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>DP-23 (knockout without groups, from the verifiable draw) and DP-27 (double defeat → repechage).</summary>
public sealed class DirectKnockoutTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<HttpResponseMessage> Post<T>(HttpClient client, string url, T body) => client.PostAsJsonAsync(url, body, ApiWithDatabase.Json, Ct);

    [Fact]
    public async Task Direct_knockout_starts_from_the_draw_and_a_fixed_result_sends_the_place_to_the_best_loser()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonAsync(api, client, "Kod", freeze: false);
        var division = season.Divisions.Single();
        var config = division.Config with
        {
            Format = CompetitionFormat.Knockout,
            Knockout = new KnockoutConfig(TwoLeggedRounds: false, SingleLegFinal: true, ThirdPlaceMatch: false),
        };
        await api.ReadAsync<SeasonDto>(await client.PutAsJsonAsync($"/api/seasons/{season.Id}",
            new SeasonInput(season.Name, season.Edition, season.GameVersionId, null, null, null, false, season.Rules, [new DivisionInput(division.Id, division.Name, config)]),
            ApiWithDatabase.Json, Ct));
        (await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct)).EnsureSuccessStatusCode();
        var draw = await api.ReadAsync<DrawSummaryDto>(await Post(client, $"/api/seasons/{season.Id}/draws", new PrepareDrawInput(division.Id, false)));
        await api.ReadAsync<DrawSummaryDto>(await client.PostAsync($"/api/draws/{draw.Id}/confirm", null, Ct));

        // 6 players: preliminary round (2 ties) + 2 byes, then a fixed bracket (≤ 8 players).
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/fixtures", null, Ct));
        var prelim = matches.Where(m => m.Stage == MatchStage.Knockout).ToList();
        prelim.Count.ShouldBe(2);

        // Fixed result in the first tie: both out; the other tie is normal.
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{prelim[0].Id}/collusion", new CollusionInput("Resultado combinado comprovado pela gravação.")));
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{prelim[1].Id}/confirm", new ScoreInput(2, 0, null, null, null)));

        // The only other loser of the round takes the vacant place (repechage with a single eligible player).
        var after = await api.ReadAsync<List<MatchDto>>(await client.GetAsync($"/api/seasons/{season.Id}/matches", Ct));
        var semis = after.Where(m => m.RoundName == "Semifinal").ToList();
        semis.Count.ShouldBe(2);
        var bestLoser = prelim[1].Away.ParticipantId;
        semis.ShouldContain(m => m.Home.ParticipantId == bestLoser || m.Away.ParticipantId == bestLoser);
        semis.ShouldNotContain(m => m.Home.ParticipantId == prelim[0].Home.ParticipantId || m.Away.ParticipantId == prelim[0].Home.ParticipantId);
        semis.ShouldNotContain(m => m.Home.ParticipantId == prelim[0].Away.ParticipantId || m.Away.ParticipantId == prelim[0].Away.ParticipantId);
        BracketProgress.RepechageId("P1").ShouldStartWith("RP-");
    }
}
