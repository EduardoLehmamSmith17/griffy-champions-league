using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Participants;
using Griffy.Domain.Competition;
using Griffy.Domain.Participants;
using Shouldly;

namespace Griffy.IntegrationTests;

public sealed class SeasonTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Today = new(2026, 11, 28);

    private sealed record Setup(Guid VersionId, Guid Ps5, Guid Pc, Guid Xbox, List<Guid> Participants);

    /// <summary>FC 27 (seeded) with 8 clubs, 5 PS5 players and 1 PC player.</summary>
    private async Task<Setup> ArrangeAsync(HttpClient client, string prefix)
    {
        var platforms = await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct));
        var versions = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));
        var fc27 = versions.Single(v => v.ShortName == "FC 27").Id;

        var csv = "nome;cor_principal;estrelas\n" + string.Join('\n', Enumerable.Range(1, 8).Select(i => $"{prefix} Clube {i};#112233;{(i <= 3 ? "5" : "4,5")}"));
        (await client.PostAsJsonAsync("/api/club-import/commit", new ClubImportRequest(fc27, csv, "Teste", Today), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        var ps5 = platforms.Single(p => p.Code == "PS5").Id;
        var pc = platforms.Single(p => p.Code == "PC").Id;
        var xbox = platforms.Single(p => p.Code == "XBOX_SERIES").Id;
        var ids = new List<Guid>();
        for (var i = 1; i <= 6; i++)
        {
            var created = await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
                new ParticipantInput($"{prefix} Jogador {i}", null, ParticipantStatus.Active, null, false, [i == 6 ? pc : ps5], []), ApiWithDatabase.Json, Ct));
            ids.Add(created.Id);
        }

        return new Setup(fc27, ps5, pc, xbox, ids);
    }

    private static List<RegistrationDto> Registrations(Setup s) =>
        s.Participants.Select((id, i) => new RegistrationDto(id, i == 5 ? s.Pc : s.Ps5, null)).ToList();

    private async Task<SeasonDto> CreateSeasonAsync(HttpClient client, Setup setup, string name) =>
        await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput(name, "Temporada 1", setup.VersionId, null, null, null, false, null, null), ApiWithDatabase.Json, Ct));

    [Fact]
    public async Task New_season_uses_first_edition_defaults()
    {
        var client = api.Client();
        var setup = await ArrangeAsync(client, "Def");
        var season = await CreateSeasonAsync(client, setup, "Liga Defaults");

        season.Status.ShouldBe(SeasonStatus.Draft);
        var division = season.Divisions.Single();
        division.Config.Format.ShouldBe(CompetitionFormat.GroupsThenKnockout);
        division.Config.FirstStagePolicy.ShouldBe(Griffy.Domain.Competition.Engine.PlatformPolicy.SamePlatform);
        division.Config.Knockout.SingleLegFinal.ShouldBeTrue();
        division.Config.Knockout.ThirdPlaceMatch.ShouldBeTrue();
        division.Config.ClubAllocation.ShouldBe(ClubAllocationMode.DrawFromStarPool);
    }

    [Fact]
    public async Task Lonely_platform_blocks_freezing_until_an_authorized_crossplay_merge()
    {
        var client = api.Client();
        var setup = await ArrangeAsync(client, "Mrg");
        var season = await CreateSeasonAsync(client, setup, "Liga Merge");
        var division = season.Divisions.Single().Id;
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division}/registrations", Registrations(setup), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/seasons/{season.Id}/open-registration", null, Ct)).EnsureSuccessStatusCode();

        var blocked = await api.ReadAsync<SeasonPreviewDto>(await client.GetAsync($"/api/seasons/{season.Id}/preview", Ct));
        blocked.CanFreeze.ShouldBeFalse();
        blocked.Divisions.Single().Issues.ShouldContain(i => i.StartsWith("PC: jogadores insuficientes", StringComparison.Ordinal));
        (await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // PS5 + PC share the FC 27 cross-play group: allowed with a public reason (DP-02).
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division}/platform-merges",
            new[] { new PlatformMergeDto([setup.Ps5, setup.Pc], "Só um jogador de PC inscrito nesta edição.") }, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        var preview = await api.ReadAsync<SeasonPreviewDto>(await client.GetAsync($"/api/seasons/{season.Id}/preview", Ct));
        preview.CanFreeze.ShouldBeTrue();
        var d = preview.Divisions.Single();
        d.Pools.Single().GroupSizes.ShouldBe([3, 3]);
        d.GroupStageMatches.ShouldBe(12);
        d.KnockoutQualifiers.ShouldBe(4);
        d.KnockoutMatches.ShouldBe(6); // two-legged semis (4) + single-leg final + third place
        // Other tests in this class add 5-star clubs to the same catalog: assert the invariant, not the split.
        (d.ClubPool!.Guaranteed + d.ClubPool.CutoffSlots).ShouldBe(6);
        d.ClubPool.CutoffBandSize.ShouldBeGreaterThanOrEqualTo(d.ClubPool.CutoffSlots);

        var frozen = await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct));
        frozen.Status.ShouldBe(SeasonStatus.Draw);
        frozen.FrozenConfigHash.ShouldNotBeNull();
        frozen.FrozenConfigHash.Length.ShouldBe(64);

        // Frozen: rules and registrations cannot change any more.
        var edit = await client.PutAsJsonAsync($"/api/seasons/{season.Id}",
            new SeasonInput("Liga Merge", "Temporada 1", setup.VersionId, "mudança", null, null, false, null, null), ApiWithDatabase.Json, Ct);
        edit.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var published = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "seasons.json"), Ct);
        published.ShouldContain("Liga Merge");
        published.ShouldContain("Só um jogador de PC inscrito nesta edição.");
        published.ShouldContain(frozen.FrozenConfigHash);
        var manifest = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "manifest.json"), Ct);
        manifest.ShouldContain("seasons.json");
    }

    [Fact]
    public async Task Merge_outside_the_crossplay_group_is_reported()
    {
        var client = api.Client();
        var setup = await ArrangeAsync(client, "Bad");
        var created = await api.ReadAsync<PlatformDto>(await client.PostAsJsonAsync("/api/platforms", new PlatformInput("PS4_TESTE", "PlayStation 4 (teste)"), ApiWithDatabase.Json, Ct));
        var season = await CreateSeasonAsync(client, setup, "Liga Ruim");
        var division = season.Divisions.Single().Id;
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division}/platform-merges",
            new[] { new PlatformMergeDto([setup.Ps5, created.Id], "Tentativa de unir gerações diferentes.") }, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        var preview = await api.ReadAsync<SeasonPreviewDto>(await client.GetAsync($"/api/seasons/{season.Id}/preview", Ct));
        preview.Divisions.Single().Issues.ShouldContain(i => i.Contains("não têm crossplay", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Drafts_are_not_published_and_demo_participants_cannot_join_official_seasons()
    {
        var client = api.Client();
        var setup = await ArrangeAsync(client, "Dra");
        var season = await CreateSeasonAsync(client, setup, "Liga Rascunho Secreta");
        var demo = await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
            new ParticipantInput("Dra Demo", null, ParticipantStatus.Active, null, true, [], []), ApiWithDatabase.Json, Ct));

        var response = await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/registrations",
            new[] { new RegistrationDto(demo.Id, setup.Ps5, null) }, ApiWithDatabase.Json, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        await client.PostAsync("/api/participants", JsonContent.Create(new { }), Ct); // any change republishes
        var path = Path.Combine(api.PublishRoot, "seasons.json");
        if (File.Exists(path))
        {
            (await File.ReadAllTextAsync(path, Ct)).ShouldNotContain("Liga Rascunho Secreta");
        }
    }

    [Fact]
    public async Task Clone_and_template_copy_structure_but_never_clubs()
    {
        var client = api.Client();
        var setup = await ArrangeAsync(client, "Cln");
        var season = await CreateSeasonAsync(client, setup, "Liga Original");
        var config = season.Divisions.Single().Config with { ClubAllocation = ClubAllocationMode.Manual, TargetGroupSize = 3 };
        season = await api.ReadAsync<SeasonDto>(await client.PutAsJsonAsync($"/api/seasons/{season.Id}",
            new SeasonInput("Liga Original", "Temporada 1", setup.VersionId, null, null, null, false, null,
                [new DivisionInput(season.Divisions.Single().Id, "Série A", config)]), ApiWithDatabase.Json, Ct));
        var clubs = await api.ReadAsync<List<ClubDto>>(await client.GetAsync("/api/clubs?search=cln", Ct));
        var club = clubs.First().Editions.Single(e => e.GameVersionId == setup.VersionId).Id;
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/registrations",
            new[] { new RegistrationDto(setup.Participants[0], setup.Ps5, club), new RegistrationDto(setup.Participants[1], setup.Ps5, null) },
            ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        // R1 (D21): the players are still active in the original championship, so they cannot be copied yet.
        var early = await client.PostAsJsonAsync($"/api/seasons/{season.Id}/clone",
            new CloneInput("Liga Original", "Temporada 2", null, IncludeRegistrations: true), ApiWithDatabase.Json, Ct);
        early.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await early.Content.ReadAsStringAsync(Ct)).ShouldContain("R1");
        (await client.PostAsync($"/api/seasons/{season.Id}/archive", null, Ct)).EnsureSuccessStatusCode();

        var clone = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync($"/api/seasons/{season.Id}/clone",
            new CloneInput("Liga Original", "Temporada 2", null, IncludeRegistrations: true), ApiWithDatabase.Json, Ct));
        clone.ClonedFromSeasonId.ShouldBe(season.Id);
        clone.Status.ShouldBe(SeasonStatus.Draft);
        var cloned = clone.Divisions.Single();
        cloned.Name.ShouldBe("Série A");
        cloned.Config.TargetGroupSize.ShouldBe(3);
        cloned.Registrations.Count.ShouldBe(2);
        cloned.Registrations.ShouldAllBe(r => r.ClubEditionId == null);

        var template = await api.ReadAsync<TemplateDto>(await client.PostAsJsonAsync($"/api/seasons/{season.Id}/save-as-template",
            new { name = "Modelo Série A" }, ApiWithDatabase.Json, Ct));
        var fromTemplate = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/competition-templates/create-season",
            new FromTemplateInput(template.Id, "Liga do Modelo", "Temporada 1", setup.VersionId), ApiWithDatabase.Json, Ct));
        fromTemplate.Divisions.Single().Name.ShouldBe("Série A");
        fromTemplate.Divisions.Single().Registrations.ShouldBeEmpty();
    }

    [Fact]
    public async Task Automatic_club_allocation_is_rejected_until_its_rule_is_defined()
    {
        var client = api.Client();
        var setup = await ArrangeAsync(client, "Aut");
        var season = await CreateSeasonAsync(client, setup, "Liga Auto");
        var config = season.Divisions.Single().Config with { ClubAllocation = ClubAllocationMode.AutomaticByStars };
        var response = await client.PutAsJsonAsync($"/api/seasons/{season.Id}",
            new SeasonInput("Liga Auto", "Temporada 1", setup.VersionId, null, null, null, false, null,
                [new DivisionInput(season.Divisions.Single().Id, "Divisão única", config)]), ApiWithDatabase.Json, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("ainda não tem regra definida");
    }

    [Fact]
    public async Task Draft_freezes_directly_with_prize_platform_check_and_chosen_clubs()
    {
        var client = api.Client();
        var setup = await ArrangeAsync(client, "Prz");
        var season = await CreateSeasonAsync(client, setup, "Liga Prêmio");
        var division = season.Divisions.Single();
        var ps5Only = Registrations(setup).Take(4).ToList();

        // The platform must be one of the player's own platforms.
        var wrong = ps5Only.Select((r, i) => i == 0 ? r with { PlatformId = setup.Pc } : r).ToList();
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/registrations", wrong, ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/registrations", ps5Only, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        // Only two clubs chosen for four players: the preview asks for more.
        using var clubs = JsonDocument.Parse(await client.GetStringAsync("/api/clubs", Ct));
        var editions = clubs.RootElement.EnumerateArray()
            .Where(c => c.GetProperty("name").GetString()!.StartsWith("Prz ", StringComparison.Ordinal))
            .SelectMany(c => c.GetProperty("editions").EnumerateArray().Select(e => e.GetProperty("id").GetGuid()))
            .ToList();
        var config = division.Config with { Format = CompetitionFormat.League, EntryFeeCents = 1000, ClubPool = editions.Take(2).ToList() };
        async Task SaveAsync(DivisionConfig c) => (await client.PutAsJsonAsync($"/api/seasons/{season.Id}",
            new SeasonInput("Liga Prêmio", "Temporada 1", setup.VersionId, null, null, null, false, null, [new DivisionInput(division.Id, division.Name, c)]),
            ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        await SaveAsync(config);
        var short_ = await api.ReadAsync<SeasonPreviewDto>(await client.GetAsync($"/api/seasons/{season.Id}/preview", Ct));
        short_.Divisions.Single().Issues.ShouldContain(i => i.StartsWith("Clubes escolhidos insuficientes", StringComparison.Ordinal));

        await SaveAsync(config with { ClubPool = editions.Take(5).ToList() });
        var preview = await api.ReadAsync<SeasonPreviewDto>(await client.GetAsync($"/api/seasons/{season.Id}/preview", Ct));
        preview.CanFreeze.ShouldBeTrue();
        preview.Divisions.Single().Prize!.ChampionCents.ShouldBe(2000); // 4 × R$ 10 = R$ 40: 50% / 30% / 20%

        // Straight from draft to frozen, without publishing open registrations first.
        var frozen = await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct));
        frozen.Status.ShouldBe(SeasonStatus.Draw);
        var published = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "seasons.json"), Ct);
        published.ShouldContain("\"championCents\":2000");
        published.ShouldContain("\"administrationCents\":800");
    }

    [Fact]
    public async Task Published_seasons_match_shared_contract_fixture()
    {
        var client = api.Client();
        var setup = await ArrangeAsync(client, "Ctr");
        var season = await CreateSeasonAsync(client, setup, "Liga Contrato");
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/registrations",
            Registrations(setup).Take(2).ToList(), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/seasons/{season.Id}/open-registration", null, Ct)).EnsureSuccessStatusCode();

        using var published = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "seasons.json"), Ct));
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures", "seasons.example.json"), Ct));

        var publishedSeason = published.RootElement.GetProperty("seasons").EnumerateArray().First(s => s.GetProperty("name").GetString() == "Liga Contrato");
        var fixtureSeason = fixture.RootElement.GetProperty("seasons")[0];
        Keys(published.RootElement).ShouldBe(Keys(fixture.RootElement));
        Keys(publishedSeason).ShouldBe(Keys(fixtureSeason));
        Keys(publishedSeason.GetProperty("rules")).ShouldBe(Keys(fixtureSeason.GetProperty("rules")));
        Keys(publishedSeason.GetProperty("divisions")[0]).ShouldBe(Keys(fixtureSeason.GetProperty("divisions")[0]));
        Keys(publishedSeason.GetProperty("divisions")[0].GetProperty("entrants")[0]).ShouldBe(Keys(fixtureSeason.GetProperty("divisions")[0].GetProperty("entrants")[0]));
    }

    private static List<string> Keys(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
}
