using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Participants;
using Griffy.Domain.Catalog;
using Griffy.Domain.Participants;
using Shouldly;
using SkiaSharp;

namespace Griffy.IntegrationTests;

public sealed class CatalogAndParticipantsTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<IReadOnlyList<PlatformDto>> PlatformsAsync(HttpClient client) =>
        await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct));

    private static Guid Code(IReadOnlyList<PlatformDto> platforms, string code) => platforms.Single(p => p.Code == code).Id;

    [Fact]
    public async Task Seeded_platforms_are_the_fc27_ps5_crossplay_group()
    {
        var client = api.Client();
        var platforms = await PlatformsAsync(client);
        platforms.Select(p => p.Code).ShouldBe(["PC", "PS5", "XBOX_SERIES"], ignoreOrder: true);

        var versions = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));
        var fc27 = versions.Single(v => v.ShortName == "FC 27");
        fc27.CompatibilityGroups.Single().PlatformIds.ShouldBe(platforms.Select(p => p.Id), ignoreOrder: true);
    }

    [Fact]
    public async Task Game_version_with_compatibility_groups_round_trips()
    {
        var client = api.Client();
        var platforms = await PlatformsAsync(client);
        var input = new GameVersionInput("EA SPORTS FC 26", "FC 26", 2025, GameVersionStatus.Active,
            [new CompatibilityGroupDto("Geração atual", [Code(platforms, "PS5"), Code(platforms, "XBOX_SERIES"), Code(platforms, "PC")])]);

        var created = await api.ReadAsync<GameVersionDto>(await client.PostAsJsonAsync("/api/game-versions", input, ApiWithDatabase.Json, Ct));
        var listed = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));

        listed.Single(v => v.Id == created.Id).CompatibilityGroups.Single().PlatformIds.Count.ShouldBe(3);
    }

    [Fact]
    public async Task Invalid_input_returns_field_errors_in_portuguese()
    {
        var response = await api.Client().PostAsJsonAsync("/api/clubs",
            new ClubInput("", null, null, null, ClubType.Club, "vermelho", null), ApiWithDatabase.Json, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var errors = problem.RootElement.GetProperty("errors");
        errors.GetProperty("name")[0].GetString().ShouldBe("Nome é obrigatório.");
        errors.GetProperty("primaryColor")[0].GetString().ShouldBe("Cor principal deve estar no formato #RRGGBB.");
    }

    [Fact]
    public async Task Csv_import_previews_then_commits_all_or_nothing()
    {
        var client = api.Client();
        var version = await api.ReadAsync<GameVersionDto>(await client.PostAsJsonAsync("/api/game-versions",
            new GameVersionInput("EA SPORTS FC 28", "FC 28", 2027, GameVersionStatus.Active, []), ApiWithDatabase.Json, Ct));

        const string bad = "nome;cor_principal;estrelas\nAlfa FC;#112233;5\nBeta FC;#445566;4,3\n";
        var rejected = await client.PostAsJsonAsync("/api/club-import/commit",
            new ClubImportRequest(version.Id, bad, "Planilha do organizador", new DateOnly(2026, 11, 28)), ApiWithDatabase.Json, Ct);
        rejected.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await api.ReadAsync<List<ClubDto>>(await client.GetAsync("/api/clubs?search=alfa", Ct))).ShouldBeEmpty();

        const string good = "nome;pais;cor_principal;estrelas\nAlfa FC;Brasil;#112233;5\nBeta FC;Brasil;#445566;4,5\n";
        var request = new ClubImportRequest(version.Id, good, "Planilha do organizador", new DateOnly(2026, 11, 28));
        var preview = await api.ReadAsync<ClubImportResult>(await client.PostAsJsonAsync("/api/club-import/preview", request, ApiWithDatabase.Json, Ct));
        preview.Applied.ShouldBeFalse();
        preview.Created.ShouldBe(2);

        var committed = await api.ReadAsync<ClubImportResult>(await client.PostAsJsonAsync("/api/club-import/commit", request, ApiWithDatabase.Json, Ct));
        committed.Applied.ShouldBeTrue();

        var beta = (await api.ReadAsync<List<ClubDto>>(await client.GetAsync("/api/clubs?search=beta", Ct))).Single();
        var edition = beta.Editions.Single(e => e.GameVersionId == version.Id);
        edition.StarsTenths.ShouldBe(45);
        edition.Source.ShouldBe("Planilha do organizador");

        // Re-importing updates instead of duplicating.
        var again = await api.ReadAsync<ClubImportResult>(await client.PostAsJsonAsync("/api/club-import/commit", request, ApiWithDatabase.Json, Ct));
        again.Updated.ShouldBe(2);
        (await api.ReadAsync<List<ClubDto>>(await client.GetAsync("/api/clubs?search=fc", Ct))).Count(c => c.Name is "Alfa FC" or "Beta FC").ShouldBe(2);
    }

    [Fact]
    public async Task Crest_upload_accepts_png_and_rejects_svg()
    {
        var client = api.Client();
        var club = await api.ReadAsync<ClubDto>(await client.PostAsJsonAsync("/api/clubs",
            new ClubInput("Gama FC", "GAM", "Brasil", null, ClubType.Club, "#000000", null), ApiWithDatabase.Json, Ct));

        using var svg = Form("<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray(), "escudo.png");
        (await client.PostAsync($"/api/clubs/{club.Id}/crest", svg, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var png = Form(Png(), "escudo.png");
        var updated = await api.ReadAsync<ClubDto>(await client.PostAsync($"/api/clubs/{club.Id}/crest", png, Ct));
        updated.CrestUrl.ShouldNotBeNull();
        updated.CrestUrl.ShouldMatch("^images/crests/[a-f0-9]{64}\\.webp$");
        File.Exists(Path.Combine(api.PublishRoot, updated.CrestUrl)).ShouldBeTrue();
    }

    [Fact]
    public async Task Public_participants_json_never_contains_private_or_demo_data()
    {
        var client = api.Client();
        var platforms = await PlatformsAsync(client);

        var visible = await client.PostAsJsonAsync("/api/participants", new ParticipantInput(
            "Craque Público", "Nome Completo Secreto", ParticipantStatus.Suspended, "Observação secreta", IsDemo: false,
            [Code(platforms, "PS5")],
            [new PlatformIdentityDto(PlatformIdentityKind.Psn, "psn-autorizada", true),
             new PlatformIdentityDto(PlatformIdentityKind.EaId, "ea-id-secreto", false)]), ApiWithDatabase.Json, Ct);
        visible.StatusCode.ShouldBe(HttpStatusCode.Created);
        visible.Headers.GetValues("X-Griffy-Publication").ShouldBe(["ok"]);

        var demo = await client.PostAsJsonAsync("/api/participants", new ParticipantInput(
            "Jogador Demo", null, ParticipantStatus.Active, null, IsDemo: true, [], []), ApiWithDatabase.Json, Ct);
        demo.StatusCode.ShouldBe(HttpStatusCode.Created);

        var json = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "participants.json"), Ct);
        json.ShouldContain("Craque Público");
        json.ShouldContain("psn-autorizada");
        json.ShouldContain("PS5");
        foreach (var secret in new[] { "Nome Completo Secreto", "Observação secreta", "ea-id-secreto", "Jogador Demo", "Suspended", "status", "fullName", "adminNotes", "isDemo" })
        {
            json.ShouldNotContain(secret, Case.Insensitive);
        }

        var manifest = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "manifest.json"), Ct);
        manifest.ShouldContain("participants.json");
    }

    [Fact]
    public async Task Published_participants_match_shared_contract_fixture()
    {
        var client = api.Client();
        await client.PostAsJsonAsync("/api/participants", new ParticipantInput(
            "Contrato", null, ParticipantStatus.Active, null, false, [], []), ApiWithDatabase.Json, Ct);

        using var published = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "participants.json"), Ct));
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures", "participants.example.json"), Ct));

        Keys(published.RootElement).ShouldBe(Keys(fixture.RootElement));
        var publishedItem = published.RootElement.GetProperty("participants").EnumerateArray().First();
        var fixtureItem = fixture.RootElement.GetProperty("participants")[0];
        Keys(publishedItem).ShouldBe(Keys(fixtureItem));
    }

    private static List<string> Keys(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();

    internal static MultipartFormDataContent Form(byte[] bytes, string fileName)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        content.Add(file, "file", fileName);
        return content;
    }

    internal static byte[] Png()
    {
        using var bitmap = new SKBitmap(64, 64);
        bitmap.Erase(new SKColor(201, 164, 92));
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
