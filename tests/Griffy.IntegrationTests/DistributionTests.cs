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

/// <summary>MVP 3 E3: verifiable distribution between parallels and the shared and tiered club pools.</summary>
public sealed class DistributionTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_random_distribution_stays_secret_until_confirmed_then_registers_everyone_and_is_verifiable()
    {
        var client = api.Client();
        var (cup, a, b) = await EventWithParallelsAsync(client, "Dst1");
        var players = await PlayersAsync(client, "Dst1", 6);

        var prepared = await api.ReadAsync<DistributionDto>(await client.PostAsJsonAsync($"/api/events/{cup}/distributions",
            new DistributionInput(GriffyDistribution.Random, true, [.. players.Select(p => new DistributionEntry(p, null))]), ApiWithDatabase.Json, Ct));
        prepared.Status.ShouldBe(DrawStatus.Committed);
        prepared.Targets.ShouldAllBe(t => t.Members.Count == 0);
        (await RegistrationsAsync(client, a)).ShouldBeEmpty();

        var confirmed = await api.ReadAsync<DistributionDto>(await client.PostAsync($"/api/events/{cup}/distributions/{prepared.Id}/confirm", null, Ct));
        confirmed.Status.ShouldBe(DrawStatus.Confirmed);
        var inA = await RegistrationsAsync(client, a);
        var inB = await RegistrationsAsync(client, b);
        inA.Count.ShouldBe(3);
        inB.Count.ShouldBe(3);
        inA.Concat(inB).Select(r => r.ParticipantId).Order().ShouldBe(players.Order());

        // Published in the transparency page with the revealed seed, like a draw.
        using var transparency = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "transparency.json"), Ct));
        var published = transparency.RootElement.GetProperty("draws").EnumerateArray().Single(d => d.GetProperty("id").GetGuid() == prepared.Id);
        published.GetProperty("algorithm").GetString().ShouldBe(GriffyDistribution.Algorithm);
        var seed = published.GetProperty("seed").GetString()!;
        GriffyDraw.Commitment(seed).ShouldBe(prepared.Commitment);
        var recomputed = GriffyDistribution.Run(published.GetProperty("inputsCanonical").GetString()!, seed);
        recomputed.Groups[0].ParticipantIds.Order().ShouldBe(inA.Select(r => r.ParticipantId).Order());
    }

    [Fact]
    public async Task Zigzag_follows_the_ranking_of_the_list()
    {
        var client = api.Client();
        var (cup, a, b) = await EventWithParallelsAsync(client, "Dst2");
        var players = await PlayersAsync(client, "Dst2", 4);

        var prepared = await api.ReadAsync<DistributionDto>(await client.PostAsJsonAsync($"/api/events/{cup}/distributions",
            new DistributionInput(GriffyDistribution.ZigZag, false, [.. players.Select(p => new DistributionEntry(p, null))]), ApiWithDatabase.Json, Ct));
        (await client.PostAsync($"/api/events/{cup}/distributions/{prepared.Id}/confirm", null, Ct)).EnsureSuccessStatusCode();

        (await RegistrationsAsync(client, a)).Select(r => r.ParticipantId).ShouldBe([players[0], players[3]]);
        (await RegistrationsAsync(client, b)).Select(r => r.ParticipantId).ShouldBe([players[1], players[2]]);
    }

    [Fact]
    public async Task Confirming_is_all_or_nothing_and_respects_R1()
    {
        var client = api.Client();
        var (cup, a, b) = await EventWithParallelsAsync(client, "Dst3");
        var players = await PlayersAsync(client, "Dst3", 4);
        var elsewhere = await SeasonAsync(client, "Dst3 Outra Liga");
        (await client.PutAsJsonAsync($"/api/seasons/{elsewhere.Id}/divisions/{elsewhere.Divisions.Single().Id}/registrations",
            new[] { new RegistrationDto(players[3], await Ps5Async(client), null) }, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        var prepared = await api.ReadAsync<DistributionDto>(await client.PostAsJsonAsync($"/api/events/{cup}/distributions",
            new DistributionInput(GriffyDistribution.Random, false, [.. players.Select(p => new DistributionEntry(p, null))]), ApiWithDatabase.Json, Ct));
        var refused = await client.PostAsync($"/api/events/{cup}/distributions/{prepared.Id}/confirm", null, Ct);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("R1");
        (await RegistrationsAsync(client, a)).ShouldBeEmpty();
        (await RegistrationsAsync(client, b)).ShouldBeEmpty();

        var cancelled = await api.ReadAsync<DistributionDto>(await client.PostAsJsonAsync($"/api/events/{cup}/distributions/{prepared.Id}/cancel",
            new { reason = "Jogador já inscrito em outra liga." }, ApiWithDatabase.Json, Ct));
        cancelled.Status.ShouldBe(DrawStatus.Cancelled);
    }

    [Fact]
    public async Task A_shared_pool_is_fixed_by_the_largest_parallel_and_never_repeats_a_club_inside_a_competition()
    {
        var client = api.Client();
        await ClubsAsync(client, "Shr", [50, 50, 50, 50, 50, 50, 50, 50]);
        var (cup, a, b) = await EventWithParallelsAsync(client, "Dst4", ClubPoolMode.Shared);
        var players = await PlayersAsync(client, "Dst4", 14);
        await RegisterAndFreezeAsync(client, a, players[..8]);
        await RegisterAndFreezeAsync(client, b, players[8..]);

        var early = await client.PostAsJsonAsync($"/api/seasons/{b}/draws", new PrepareDrawInput(await DivisionAsync(client, b), false), ApiWithDatabase.Json, Ct);
        early.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await early.Content.ReadAsStringAsync(Ct)).ShouldContain("Pool compartilhado");

        await DrawAsync(client, a);
        await DrawAsync(client, b);
        var clubsA = (await RegistrationsAsync(client, a)).Select(r => r.ClubEditionId!.Value).ToList();
        var clubsB = (await RegistrationsAsync(client, b)).Select(r => r.ClubEditionId!.Value).ToList();
        clubsA.Distinct().Count().ShouldBe(8);
        clubsB.Distinct().Count().ShouldBe(6);
        clubsB.ShouldAllBe(c => clubsA.Contains(c));
        _ = cup;
    }

    [Fact]
    public async Task A_tiered_pool_starts_at_the_band_and_goes_down_half_a_star_when_short()
    {
        var client = api.Client();
        await ClubsAsync(client, "Tier", [45, 45, 40, 40, 40, 40, 40, 40]);
        var (_, a, _) = await EventWithParallelsAsync(client, "Dst5", ClubPoolMode.Tiered);
        var season = await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{a}", Ct));
        var division = season.Divisions.Single();
        (await client.PutAsJsonAsync($"/api/seasons/{a}",
            new SeasonInput(season.Name, season.Edition, season.GameVersionId, null, null, null, false, null,
                [new DivisionInput(division.Id, division.Name, division.Config with { MinimumStarsTenths = 45, MaximumStarsTenths = 45 })]),
            ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        await RegisterAndFreezeAsync(client, a, await PlayersAsync(client, "Dst5", 6));

        await DrawAsync(client, a);

        var stars = await StarsAsync(client);
        var assigned = (await RegistrationsAsync(client, a)).Select(r => stars[r.ClubEditionId!.Value]).ToList();
        assigned.Count(s => s == 45).ShouldBe(2);
        assigned.Count(s => s == 40).ShouldBe(4);
    }

    [Fact]
    public async Task Ultimate_Team_parallels_are_distributed_with_the_same_rules()
    {
        // E9: the distribution works per modality; Ultimate Team needs a UT team for the version, like a manual registration.
        var client = api.Client();
        var (cup, a, b) = await EventWithParallelsAsync(client, "Dst6", modality: Modality.UltimateTeam);
        var players = await PlayersAsync(client, "Dst6", 4);
        var fc27 = (await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct))).Single(v => v.ShortName == "FC 27").Id;

        var withoutTeam = await client.PostAsJsonAsync($"/api/events/{cup}/distributions",
            new DistributionInput(GriffyDistribution.ZigZag, false, [.. players.Select(p => new DistributionEntry(p, null))]), ApiWithDatabase.Json, Ct);
        if (withoutTeam.IsSuccessStatusCode)
        {
            var draft = await api.ReadAsync<DistributionDto>(withoutTeam);
            (await client.PostAsync($"/api/events/{cup}/distributions/{draft.Id}/confirm", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await client.PostAsJsonAsync($"/api/events/{cup}/distributions/{draft.Id}/cancel", new { reason = "Faltava time UT." }, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        }

        (await RegistrationsAsync(client, a)).ShouldBeEmpty(); // all or nothing

        for (var i = 0; i < players.Count; i++)
        {
            (await client.PutAsJsonAsync($"/api/participants/{players[i]}/ultimate-teams/{fc27}", new UltimateTeamInput($"Dst6 UT {i + 1}"), ApiWithDatabase.Json, Ct))
                .EnsureSuccessStatusCode();
        }

        var prepared = await api.ReadAsync<DistributionDto>(await client.PostAsJsonAsync($"/api/events/{cup}/distributions",
            new DistributionInput(GriffyDistribution.ZigZag, false, [.. players.Select(p => new DistributionEntry(p, null))]), ApiWithDatabase.Json, Ct));
        (await client.PostAsync($"/api/events/{cup}/distributions/{prepared.Id}/confirm", null, Ct)).EnsureSuccessStatusCode();
        (await RegistrationsAsync(client, a)).Select(r => r.ParticipantId).ShouldBe([players[0], players[3]]);
        (await RegistrationsAsync(client, b)).Select(r => r.ParticipantId).ShouldBe([players[1], players[2]]);
        (await RegistrationsAsync(client, a)).ShouldAllBe(r => r.ClubEditionId == null); // no catalog clubs in UT
    }

    private async Task<(Guid Event, Guid A, Guid B)> EventWithParallelsAsync(HttpClient client, string prefix, ClubPoolMode pool = ClubPoolMode.Separate, Modality modality = Modality.RealClubs)
    {
        var first = await SeasonAsync(client, $"{prefix} Chave A", modality);
        var cup = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync("/api/events", new EventInput($"{prefix} Cup", null, pool), ApiWithDatabase.Json, Ct));
        cup.ClubPool.ShouldBe(pool);
        (await client.PostAsJsonAsync($"/api/events/{cup.Id}/competitions", new AttachInput(first.Id), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        var both = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/parallels",
            new ParallelInput(first.Id, $"{prefix} Chave B", "Temporada 1"), ApiWithDatabase.Json, Ct));
        return (cup.Id, first.Id, both.Competitions.Single(c => c.SeasonId != first.Id).SeasonId);
    }

    private async Task<SeasonDto> SeasonAsync(HttpClient client, string name, Modality modality = Modality.RealClubs)
    {
        var fc27 = (await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct))).Single(v => v.ShortName == "FC 27").Id;
        return await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput(name, "Temporada 1", fc27, null, null, null, false, null, null, Modality: modality), ApiWithDatabase.Json, Ct));
    }

    private async Task<Guid> Ps5Async(HttpClient client) =>
        (await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct))).Single(p => p.Code == "PS5").Id;

    private async Task<List<Guid>> PlayersAsync(HttpClient client, string prefix, int count)
    {
        var ps5 = await Ps5Async(client);
        var ids = new List<Guid>();
        for (var i = 1; i <= count; i++)
        {
            ids.Add((await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
                new ParticipantInput($"{prefix} Jogador {i}", null, ParticipantStatus.Active, null, false, [ps5], []), ApiWithDatabase.Json, Ct))).Id);
        }

        return ids;
    }

    private async Task ClubsAsync(HttpClient client, string prefix, int[] stars)
    {
        var fc27 = (await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct))).Single(v => v.ShortName == "FC 27").Id;
        var csv = "nome;cor_principal;estrelas\n" + string.Join('\n', stars.Select((s, i) => $"{prefix} Clube {i + 1};#112233;{s / 10}{(s % 10 == 5 ? ",5" : "")}"));
        (await client.PostAsJsonAsync("/api/club-import/commit", new ClubImportRequest(fc27, csv, "Teste", new DateOnly(2026, 12, 3)), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
    }

    private async Task<Dictionary<Guid, int>> StarsAsync(HttpClient client) =>
        (await api.ReadAsync<List<ClubDto>>(await client.GetAsync("/api/clubs", Ct))).SelectMany(c => c.Editions).ToDictionary(e => e.Id, e => e.StarsTenths);

    private async Task<Guid> DivisionAsync(HttpClient client, Guid season) =>
        (await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season}", Ct))).Divisions.Single().Id;

    private async Task<IReadOnlyList<RegistrationDto>> RegistrationsAsync(HttpClient client, Guid season) =>
        (await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season}", Ct))).Divisions.Single().Registrations;

    private async Task RegisterAndFreezeAsync(HttpClient client, Guid season, IReadOnlyList<Guid> players)
    {
        var ps5 = await Ps5Async(client);
        (await client.PutAsJsonAsync($"/api/seasons/{season}/divisions/{await DivisionAsync(client, season)}/registrations",
            players.Select(p => new RegistrationDto(p, ps5, null)).ToList(), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/seasons/{season}/open-registration", null, Ct)).EnsureSuccessStatusCode();
        var frozen = await client.PostAsync($"/api/seasons/{season}/freeze", null, Ct);
        frozen.IsSuccessStatusCode.ShouldBeTrue(await frozen.Content.ReadAsStringAsync(Ct));
    }

    private async Task DrawAsync(HttpClient client, Guid season)
    {
        var draw = await api.ReadAsync<DrawSummaryDto>(await client.PostAsJsonAsync($"/api/seasons/{season}/draws",
            new PrepareDrawInput(await DivisionAsync(client, season), false), ApiWithDatabase.Json, Ct));
        (await client.PostAsync($"/api/draws/{draw.Id}/confirm", null, Ct)).EnsureSuccessStatusCode();
    }
}
