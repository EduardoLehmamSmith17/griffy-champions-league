using System.Net;
using System.Net.Http.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Participants;
using Griffy.Domain.Participants;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>MVP 3 E2 (D21, ADR-009): participation rules R1, R6, R8 and R9 through the real API and database.</summary>
public sealed class ParticipationTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_person_plays_one_championship_per_modality_until_it_stops_holding_them()
    {
        var client = api.Client();
        var player = await PlayerAsync(client, "R1 Jogador");
        var first = await SeasonAsync(client, "R1 Liga A", player);

        var second = await SeasonAsync(client, "R1 Liga B");
        var refused = await RegisterAsync(client, second, player);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var message = await refused.Content.ReadAsStringAsync(Ct);
        message.ShouldContain("R1");
        message.ShouldContain("R1 Liga A");

        // Archived championships hold nobody: the player is free; restoring the first one is then refused.
        (await client.PostAsync($"/api/seasons/{first.Id}/archive", null, Ct)).EnsureSuccessStatusCode();
        (await RegisterAsync(client, second, player)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/seasons/{first.Id}/restore", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Two_registrations_at_the_same_time_never_both_pass()
    {
        var client = api.Client();
        var player = await PlayerAsync(client, "R9 Jogador");
        var one = await SeasonAsync(client, "R9 Liga A");
        var two = await SeasonAsync(client, "R9 Liga B");

        var results = await Task.WhenAll(RegisterAsync(api.Client(), one, player), RegisterAsync(api.Client(), two, player));

        results.Count(r => r.IsSuccessStatusCode).ShouldBe(1);
        results.Single(r => !r.IsSuccessStatusCode).StatusCode.ShouldBeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task An_identifier_belongs_to_one_person_and_duplicates_are_unified_with_audit()
    {
        var client = api.Client();
        await PlayerAsync(client, "R6 Dono", identity: "r6_gamer");
        var copy = await client.PostAsJsonAsync("/api/participants", Input("R6 Outro", "R6_GAMER"), ApiWithDatabase.Json, Ct);
        copy.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await copy.Content.ReadAsStringAsync(Ct)).ShouldContain("R6");

        var original = await PlayerAsync(client, "R6 João Silva");
        var duplicate = await PlayerAsync(client, "r6 joao silva", identity: "joao_r6");
        var season = await SeasonAsync(client, "R6 Liga", duplicate);

        var pairs = await api.ReadAsync<List<DuplicatePairDto>>(await client.GetAsync("/api/participants/duplicates", Ct));
        var pair = pairs.Single(p => p.KeepId == original.Id);
        pair.DuplicateId.ShouldBe(duplicate.Id);
        pair.Blocker.ShouldBeNull();

        (await client.PostAsJsonAsync($"/api/participants/{original.Id}/merge", new MergeInput(duplicate.Id), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        var kept = await api.ReadAsync<ParticipantDto>(await client.GetAsync($"/api/participants/{original.Id}", Ct));
        kept.Identities.ShouldContain(i => i.Value == "joao_r6");
        (await api.ReadAsync<ParticipantDto>(await client.GetAsync($"/api/participants/{duplicate.Id}", Ct))).IsArchived.ShouldBeTrue();
        var registrations = (await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season.Id}", Ct))).Divisions.Single().Registrations;
        registrations.ShouldContain(r => r.ParticipantId == original.Id);
        registrations.ShouldNotContain(r => r.ParticipantId == duplicate.Id);
    }

    [Fact]
    public async Task A_record_with_matches_is_never_absorbed()
    {
        var client = api.Client();
        var played = await Scenarios.SeasonInProgressAsync(api, client, "R6h");
        var fresh = await PlayerAsync(client, "R6h jogador-1");
        var veteran = played.Divisions.Single().Registrations[0].ParticipantId;

        var response = await client.PostAsJsonAsync($"/api/participants/{fresh.Id}/merge", new MergeInput(veteran), ApiWithDatabase.Json, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("não pode ser absorvido");
    }

    private static ParticipantInput Input(string name, string? identity) =>
        new(name, null, ParticipantStatus.Active, null, false, [],
            identity is null ? [] : [new PlatformIdentityDto(PlatformIdentityKind.Psn, identity, false)]);

    private async Task<ParticipantDto> PlayerAsync(HttpClient client, string name, string? identity = null)
    {
        var ps5 = (await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct))).Single(p => p.Code == "PS5").Id;
        return await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
            Input(name, identity) with { PlatformIds = [ps5] }, ApiWithDatabase.Json, Ct));
    }

    private async Task<SeasonDto> SeasonAsync(HttpClient client, string name, params ParticipantDto[] players)
    {
        var fc27 = (await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct))).Single(v => v.ShortName == "FC 27").Id;
        var season = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput(name, "Temporada 1", fc27, null, null, null, false, null, null), ApiWithDatabase.Json, Ct));
        foreach (var player in players)
        {
            (await RegisterAsync(client, season, player)).EnsureSuccessStatusCode();
        }

        return season;
    }

    private async Task<HttpResponseMessage> RegisterAsync(HttpClient client, SeasonDto season, ParticipantDto player)
    {
        var current = await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season.Id}", Ct));
        var division = current.Divisions.Single();
        var list = division.Registrations.Append(new RegistrationDto(player.Id, player.PlatformIds[0], null)).DistinctBy(r => r.ParticipantId).ToList();
        return await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/registrations", list, ApiWithDatabase.Json, Ct);
    }
}
