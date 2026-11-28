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

    /// <summary>A season with 6 PS5 players and 8 clubs in FC 27; optionally frozen (status Draw).</summary>
    private async Task<SeasonDto> ArrangeAsync(HttpClient client, string prefix, bool freeze = true)
    {
        var platforms = await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct));
        var ps5 = platforms.Single(p => p.Code == "PS5").Id;
        var versions = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));
        var fc27 = versions.Single(v => v.ShortName == "FC 27").Id;
        var csv = "nome;cor_principal;estrelas\n" + string.Join('\n', Enumerable.Range(1, 8).Select(i => $"{prefix} Clube {i};#112233;5"));
        (await client.PostAsJsonAsync("/api/club-import/commit", new ClubImportRequest(fc27, csv, "Teste", new DateOnly(2026, 11, 28)), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        var registrations = new List<RegistrationDto>();
        for (var i = 1; i <= 6; i++)
        {
            var p = await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
                new ParticipantInput($"{prefix} Jogador {i}", null, ParticipantStatus.Active, null, false, [ps5], []), ApiWithDatabase.Json, Ct));
            registrations.Add(new RegistrationDto(p.Id, ps5, null));
        }

        var season = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput($"{prefix} Liga", "Temporada 1", fc27, null, null, null, false, null, null), ApiWithDatabase.Json, Ct));
        var division = season.Divisions.Single().Id;
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division}/registrations", registrations, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        season = await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/open-registration", null, Ct));
        if (freeze)
        {
            season = await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct));
        }

        return season;
    }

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
}
