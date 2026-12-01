using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Honours;
using Griffy.Application.Regulations;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>PROMPT 09: versioned regulation frozen with the rules, brand settings and the audit log.</summary>
public sealed class RegulationTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Regulation_shows_engine_rules_freezes_with_the_season_and_versions_publicly()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonAsync(api, client, "Reg", freeze: false);

        var draft = await api.ReadAsync<RegulationDto>(await client.GetAsync($"/api/seasons/{season.Id}/regulation", Ct));
        draft.IsDefault.ShouldBeTrue();
        draft.Source.ShouldContain("{{regras-do-motor}}");
        draft.Rendered.ShouldContain("vitória **3**");
        draft.Rendered.ShouldContain("**4 minutos**");
        draft.Rendered.ShouldContain("derrota dupla por 0 x 3");

        // Free edits while registrations are open (no reason needed).
        var edited = draft.Source + "\n\n## 6. Premiação\n\n- Troféu simbólico.";
        (await api.ReadAsync<RegulationDto>(await client.PutAsJsonAsync($"/api/seasons/{season.Id}/regulation", new RegulationInput(edited, null), ApiWithDatabase.Json, Ct))).Versions.Count.ShouldBe(1);

        // Closing registrations freezes it; later changes are new public versions with a reason.
        (await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct)).EnsureSuccessStatusCode();
        var frozen = await api.ReadAsync<RegulationDto>(await client.GetAsync($"/api/seasons/{season.Id}/regulation", Ct));
        frozen.IsFrozen.ShouldBeTrue();
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/regulation", new RegulationInput(edited + " Ajuste.", null), ApiWithDatabase.Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var v2 = await api.ReadAsync<RegulationDto>(await client.PutAsJsonAsync($"/api/seasons/{season.Id}/regulation",
            new RegulationInput(edited + " Ajuste.", "Correção de digitação na premiação."), ApiWithDatabase.Json, Ct));
        v2.Versions.Select(v => v.Number).ShouldBe([1, 2]);

        var published = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "regulations.json"), Ct));
        var regulation = published.GetProperty("regulations").EnumerateArray().Single(r => r.GetProperty("seasonId").GetGuid() == season.Id);
        regulation.GetProperty("version").GetInt32().ShouldBe(2);
        regulation.GetProperty("markdown").GetString()!.ShouldNotContain("{{regras-do-motor}}");
        regulation.GetProperty("history")[1].GetProperty("publicReason").GetString().ShouldBe("Correção de digitação na premiação.");
    }

    [Fact]
    public async Task Brand_goes_to_the_manifest_and_every_change_is_audited()
    {
        var client = api.Client();
        await api.ReadAsync<BrandDto>(await client.PutAsJsonAsync("/api/settings/brand", new BrandDto("Liga dos Amigos", "Todo domingo tem final"), ApiWithDatabase.Json, Ct));
        var manifest = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "manifest.json"), Ct));
        manifest.GetProperty("league").GetProperty("name").GetString().ShouldBe("Liga dos Amigos");
        manifest.GetProperty("league").GetProperty("tagline").GetString().ShouldBe("Todo domingo tem final");

        // Instagram (with or without @) and logo go to the manifest; the logo is re-encoded under images/brand.
        (await client.PutAsJsonAsync("/api/settings/brand", new BrandDto("Liga dos Amigos", null, "conta inválida!"), ApiWithDatabase.Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var withInstagram = await api.ReadAsync<BrandDto>(await client.PutAsJsonAsync("/api/settings/brand", new BrandDto("Liga dos Amigos", "Todo domingo tem final", "@griffy.fc"), ApiWithDatabase.Json, Ct));
        withInstagram.Instagram.ShouldBe("griffy.fc");
        using var logo = CatalogAndParticipantsTests.Form(CatalogAndParticipantsTests.Png(), "logo.png");
        var withLogo = await api.ReadAsync<BrandDto>(await client.PostAsync("/api/settings/brand/logo", logo, Ct));
        withLogo.LogoPath.ShouldNotBeNull().ShouldStartWith("images/brand/");
        manifest = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "manifest.json"), Ct));
        manifest.GetProperty("league").GetProperty("instagram").GetString().ShouldBe("griffy.fc");
        manifest.GetProperty("league").GetProperty("logoPath").GetString().ShouldBe(withLogo.LogoPath);
        File.Exists(Path.Combine(api.PublishRoot, withLogo.LogoPath)).ShouldBeTrue();
        (await api.ReadAsync<BrandDto>(await client.DeleteAsync("/api/settings/brand/logo", Ct))).LogoPath.ShouldBeNull();

        var audit = await api.ReadAsync<List<JsonElement>>(await client.GetAsync("/api/audit?entity=LeagueSettings", Ct));
        audit.ShouldContain(a => a.GetProperty("fields").GetString()!.Contains("LeagueName", StringComparison.Ordinal));
        audit.ShouldAllBe(a => !a.GetRawText().Contains("Liga dos Amigos", StringComparison.Ordinal)); // names only, never values
    }
}
