using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Draws;
using Griffy.Application.Participants;
using Griffy.Domain.Competition;
using Griffy.Domain.Draw;
using Griffy.Domain.Participants;
using Shouldly;

namespace Griffy.IntegrationTests;

public sealed class DrawTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<SeasonDto> ArrangeAsync(HttpClient client, string prefix, bool freeze = true) =>
        Scenarios.SeasonAsync(api, client, prefix, freeze);

    private Task<HttpResponseMessage> Prepare(HttpClient client, SeasonDto season, bool isTest) =>
        client.PostAsJsonAsync($"/api/seasons/{season.Id}/draws", new PrepareDrawInput(season.Divisions.Single().Id, isTest), ApiWithDatabase.Json, Ct);

    private async Task<JsonElement> PublishedDraw(Guid drawId)
    {
        var json = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "transparency.json"), Ct));
        return json.GetProperty("draws").EnumerateArray().Single(d => d.GetProperty("id").GetGuid() == drawId);
    }

    [Fact]
    public async Task Official_draw_publishes_commitment_first_then_seed_and_a_verifiable_result()
    {
        var client = api.Client();
        var season = await ArrangeAsync(client, "Ofc");
        var draw = await api.ReadAsync<DrawSummaryDto>(await Prepare(client, season, isTest: false));

        // Before the event: inputs + commitment are public; seed and result are not.
        var before = await PublishedDraw(draw.Id);
        before.GetProperty("commitment").GetString().ShouldBe(draw.Commitment);
        before.GetProperty("seed").ValueKind.ShouldBe(JsonValueKind.Null);
        before.GetProperty("result").ValueKind.ShouldBe(JsonValueKind.Null);
        before.GetProperty("inputsCanonical").GetString()!.ShouldContain("Ofc Jogador 1");

        // A second official draw cannot be prepared while one is pending.
        (await Prepare(client, season, isTest: false)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var presentation = await api.ReadAsync<DrawPresentationDto>(await client.GetAsync($"/api/draws/{draw.Id}/presentation", Ct));
        presentation.Groups.Select(g => g.ParticipantIds.Count).ShouldBe([3, 3]);
        presentation.Steps.Count.ShouldBe(12); // 6 group reveals + 6 club reveals
        presentation.Seed.ShouldBeNull();

        await api.ReadAsync<DrawSummaryDto>(await client.PostAsync($"/api/draws/{draw.Id}/confirm", null, Ct));

        // After: seed revealed, and anyone can reproduce the result from the published data.
        var after = await PublishedDraw(draw.Id);
        var seed = after.GetProperty("seed").GetString()!;
        var inputs = after.GetProperty("inputsCanonical").GetString()!;
        GriffyDraw.Commitment(seed).ShouldBe(after.GetProperty("commitment").GetString());
        GriffyDraw.InputsHash(inputs).ShouldBe(after.GetProperty("inputsHash").GetString());
        var recomputed = JsonSerializer.SerializeToElement(GriffyDraw.Run(inputs, seed), WebJson);
        recomputed.GetProperty("groups").GetRawText().ShouldBe(after.GetProperty("result").GetProperty("groups").GetRawText());
        recomputed.GetProperty("clubs").GetRawText().ShouldBe(after.GetProperty("result").GetProperty("clubs").GetRawText());

        // Applied to the season: groups, drawn clubs (not "defined by the organizer"), status in progress.
        var updated = await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season.Id}", Ct));
        updated.Status.ShouldBe(SeasonStatus.InProgress);
        updated.Divisions.Single().Registrations.ShouldAllBe(r => r.ClubEditionId != null);
        var seasons = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "seasons.json"), Ct));
        var publishedDivision = seasons.GetProperty("seasons").EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == season.Id).GetProperty("divisions")[0];
        publishedDivision.GetProperty("groups").GetArrayLength().ShouldBe(2);
        publishedDivision.GetProperty("entrants").EnumerateArray().ShouldAllBe(e => !e.GetProperty("clubDefinedByOrganizer").GetBoolean() && e.GetProperty("club").GetString() != null);

        // Confirmed draws are immutable.
        (await client.PostAsJsonAsync($"/api/draws/{draw.Id}/cancel", new CancelDrawInput("Tentativa de cancelar depois."), ApiWithDatabase.Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Test_draws_are_never_published_nor_applied()
    {
        var client = api.Client();
        var season = await ArrangeAsync(client, "Tst", freeze: false);
        var draw = await api.ReadAsync<DrawSummaryDto>(await Prepare(client, season, isTest: true));
        await api.ReadAsync<DrawSummaryDto>(await client.PostAsync($"/api/draws/{draw.Id}/confirm", null, Ct));

        var transparency = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "transparency.json"), Ct);
        transparency.ShouldNotContain(draw.Id.ToString());
        var updated = await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season.Id}", Ct));
        updated.Status.ShouldBe(SeasonStatus.Registration);
        updated.Divisions.Single().Registrations.ShouldAllBe(r => r.ClubEditionId == null);
    }

    [Fact]
    public async Task Official_draw_requires_frozen_rules()
    {
        var client = api.Client();
        var season = await ArrangeAsync(client, "Nfz", freeze: false);
        var response = await Prepare(client, season, isTest: false);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("congelar as regras");
    }

    [Fact]
    public async Task Cancelled_draw_stays_public_with_its_reason_and_a_new_one_can_be_prepared()
    {
        var client = api.Client();
        var season = await ArrangeAsync(client, "Cnc");
        var draw = await api.ReadAsync<DrawSummaryDto>(await Prepare(client, season, isTest: false));

        (await client.PostAsJsonAsync($"/api/draws/{draw.Id}/cancel", new CancelDrawInput("curto"), ApiWithDatabase.Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var cancelled = await api.ReadAsync<DrawSummaryDto>(await client.PostAsJsonAsync($"/api/draws/{draw.Id}/cancel",
            new CancelDrawInput("Queda de energia durante a transmissão do sorteio."), ApiWithDatabase.Json, Ct));
        cancelled.Status.ShouldBe(DrawStatus.Cancelled);

        var published = await PublishedDraw(draw.Id);
        published.GetProperty("status").GetString().ShouldBe("Cancelled");
        published.GetProperty("cancelReason").GetString().ShouldBe("Queda de energia durante a transmissão do sorteio.");
        published.GetProperty("seed").ValueKind.ShouldBe(JsonValueKind.Null);

        (await Prepare(client, season, isTest: false)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Organizer_can_redo_a_confirmed_draw_only_before_any_result()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Red");
        var division = season.Divisions.Single().Id;
        (await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division}/fixtures", null, Ct)).EnsureSuccessStatusCode();
        var first = (await api.ReadAsync<List<DrawSummaryDto>>(await client.GetAsync($"/api/seasons/{season.Id}/draws", Ct))).Single(d => !d.IsTest);

        (await client.PostAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division}/redraw", new CancelDrawInput("curto"), ApiWithDatabase.Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var redone = await api.ReadAsync<DrawSummaryDto>(await client.PostAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division}/redraw",
            new CancelDrawInput("Jogador inscrito na plataforma errada."), ApiWithDatabase.Json, Ct));
        redone.Status.ShouldBe(DrawStatus.Superseded);

        var published = await PublishedDraw(first.Id);
        published.GetProperty("status").GetString().ShouldBe("Superseded");
        published.GetProperty("seed").ValueKind.ShouldBe(JsonValueKind.String); // still verifiable
        var updated = await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season.Id}", Ct));
        updated.Status.ShouldBe(SeasonStatus.Draw);
        (await api.ReadAsync<List<Griffy.Application.Matches.MatchDto>>(await client.GetAsync($"/api/seasons/{season.Id}/matches", Ct))).ShouldBeEmpty();

        // New official draw, new calendar; after the first result the draw is final.
        var second = await api.ReadAsync<DrawSummaryDto>(await Prepare(client, season, isTest: false));
        await api.ReadAsync<DrawSummaryDto>(await client.PostAsync($"/api/draws/{second.Id}/confirm", null, Ct));
        var matches = await api.ReadAsync<List<Griffy.Application.Matches.MatchDto>>(await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division}/fixtures", null, Ct));
        (await client.PostAsJsonAsync($"/api/matches/{matches[0].Id}/confirm", new Griffy.Application.Matches.ScoreInput(1, 0, null, null, null), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division}/redraw", new CancelDrawInput("Tentativa depois do primeiro jogo."), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Late_entry_reopens_registration_until_the_first_result()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Late");
        var division = season.Divisions.Single().Id;
        (await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division}/fixtures", null, Ct)).EnsureSuccessStatusCode();
        var first = (await api.ReadAsync<List<DrawSummaryDto>>(await client.GetAsync($"/api/seasons/{season.Id}/draws", Ct))).Single(d => !d.IsTest);

        var reopen = $"/api/seasons/{season.Id}/reopen-registration";
        (await client.PostAsJsonAsync(reopen, new CancelDrawInput("curto"), ApiWithDatabase.Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var result = await api.ReadAsync<ReopenRegistrationResult>(await client.PostAsJsonAsync(reopen,
            new CancelDrawInput("Inscrição tardia de um jogador antes da 1ª rodada."), ApiWithDatabase.Json, Ct));
        result.ReplacedDraws.ShouldBe(1);

        // The replaced draw stays verifiable; the calendar is gone and the list can be edited again.
        (await PublishedDraw(first.Id)).GetProperty("status").GetString().ShouldBe("Superseded");
        var reopened = await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season.Id}", Ct));
        reopened.Status.ShouldBe(SeasonStatus.Registration);
        (await api.ReadAsync<List<Griffy.Application.Matches.MatchDto>>(await client.GetAsync($"/api/seasons/{season.Id}/matches", Ct))).ShouldBeEmpty();

        // Freeze again, draw again, play: from the first result on, reopening is refused.
        (await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct)).EnsureSuccessStatusCode();
        var second = await api.ReadAsync<DrawSummaryDto>(await Prepare(client, season, isTest: false));
        await api.ReadAsync<DrawSummaryDto>(await client.PostAsync($"/api/draws/{second.Id}/confirm", null, Ct));
        var matches = await api.ReadAsync<List<Griffy.Application.Matches.MatchDto>>(await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division}/fixtures", null, Ct));
        (await client.PostAsJsonAsync($"/api/matches/{matches[0].Id}/confirm", new Griffy.Application.Matches.ScoreInput(1, 0, null, null, null), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync(reopen, new CancelDrawInput("Tentativa depois do primeiro jogo."), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
