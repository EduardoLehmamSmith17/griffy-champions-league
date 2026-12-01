using System.Net;
using System.Net.Http.Json;
using Griffy.Application.Arts;
using Griffy.Application.Matches;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>PROMPT 08: arts only from confirmed data, and link previews regenerated at every publication.</summary>
public sealed class ArtTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Arts_use_only_confirmed_data_and_link_previews_are_published()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Art");
        var division = season.Divisions.Single().Id;
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division}/fixtures", null, Ct));
        var match = matches[0];

        // A scheduled match can be a pre-game art, but never a result art.
        (await client.GetAsync($"/api/arts?kind=PreMatch&format=Square&matchId={match.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync($"/api/arts?kind=Result&format=Square&matchId={match.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.GetAsync($"/api/arts?kind=Champion&format=Square&seasonId={season.Id}&divisionId={division}", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await client.PostAsJsonAsync($"/api/matches/{match.Id}/confirm", new ScoreInput(2, 1, null, null, null), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        var result = await client.GetAsync($"/api/arts?kind=Result&format=Story&matchId={match.Id}", Ct);
        result.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");

        // The pre-game art stays available after the result (organizer request, 01/12/2026).
        (await client.GetAsync($"/api/arts?kind=PreMatch&format=Square&matchId={match.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var targets = await api.ReadAsync<ArtTargets>(await client.GetAsync($"/api/seasons/{season.Id}/arts", Ct));
        targets.Targets.ShouldContain(t => t.Request.Kind == ArtKind.Result && t.Request.MatchId == match.Id);
        targets.Targets.ShouldContain(t => t.Request.Kind == ArtKind.Draw);
        targets.Targets.ShouldNotContain(t => t.Request.Kind == ArtKind.Champion);
        targets.Targets.ShouldContain(t => t.Request.Kind == ArtKind.Overview);
        targets.Targets.ShouldContain(t => t.Request.Kind == ArtKind.RoundFixtures);
        targets.Targets.ShouldContain(t => t.Request.Kind == ArtKind.RoundResults && t.Request.Round == match.Round);
        targets.Targets.ShouldContain(t => t.Request.Kind == ArtKind.BestDefence);

        // Every offered art renders, and the share kit gives a caption for it (PROMPT 10).
        foreach (var t in targets.Targets)
        {
            var parts = new Dictionary<string, string?>
            {
                ["kind"] = t.Request.Kind.ToString(),
                ["format"] = "Square",
                ["seasonId"] = season.Id.ToString(),
                ["divisionId"] = t.Request.DivisionId?.ToString(),
                ["group"] = t.Request.Group,
                ["matchId"] = t.Request.MatchId?.ToString(),
                ["drawId"] = t.Request.DrawId?.ToString(),
                ["round"] = t.Request.Round?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            };
            var query = string.Join('&', parts.Where(x => x.Value is not null).Select(x => $"{x.Key}={Uri.EscapeDataString(x.Value!)}"));
            (await client.GetAsync($"/api/arts?{query}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, t.Label);
            var share = await api.ReadAsync<ArtShare>(await client.GetAsync($"/api/arts/share?{query}", Ct));
            share.Caption.ShouldEndWith("#GriffyChampionsLeague", customMessage: t.Label);
        }

        var resultShare = await api.ReadAsync<ArtShare>(await client.GetAsync($"/api/arts/share?kind=Result&format=Square&matchId={match.Id}", Ct));
        resultShare.Caption.ShouldStartWith("📣 Resultado oficial:");
        resultShare.Caption.ShouldContain(" 2 x 1 ");

        foreach (var slug in new[] { "inicio", "jogos", "hall-da-fama" })
        {
            File.Exists(Path.Combine(api.PublishRoot, "og", $"{slug}.png")).ShouldBeTrue(slug);
        }
    }
}
