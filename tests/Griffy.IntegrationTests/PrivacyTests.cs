using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Common;
using Griffy.Application.Competitions;
using Griffy.Application.Honours;
using Griffy.Application.Matches;
using Griffy.Application.Privacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>E8 (LGPD): export, removal by anonymization, evidence retention, contact e-mail and flagged terms.</summary>
public sealed class PrivacyTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<HttpResponseMessage> Post<T>(HttpClient client, string url, T body) => client.PostAsJsonAsync(url, body, ApiWithDatabase.Json, Ct);

    [Fact]
    public async Task Export_then_anonymize_keeps_results_and_removes_personal_data()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Prv");
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync(
            $"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/fixtures", null, Ct));
        var match = matches[0];
        var id = match.Home.ParticipantId;
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{match.Id}/confirm", new ScoreInput(3, 1, null, null, null)));

        var export = await api.ReadAsync<ParticipantExport>(await client.GetAsync($"/api/participants/{id}/export", Ct));
        export.DisplayName.ShouldStartWith("Prv Jogador");
        export.Registrations.ShouldContain(r => r.SeasonId == season.Id);
        export.Matches.ShouldContain(m => m.MatchId == match.Id && m.HomeGoals == 3);

        var result = await api.ReadAsync<AnonymizeResult>(await client.PostAsync($"/api/participants/{id}/anonymize", null, Ct));
        result.DisplayName.ShouldStartWith("Participante removido");

        var after = await api.ReadAsync<ParticipantExport>(await client.GetAsync($"/api/participants/{id}/export", Ct));
        (after.FullName, after.AdminNotes, after.HasPhoto).ShouldBe((null, null, false));
        after.Identities.ShouldBeEmpty();
        after.Platforms.ShouldBeEmpty();
        after.AnonymizedAt.ShouldNotBeNull();
        after.Matches.Single(m => m.MatchId == match.Id).HomeGoals.ShouldBe(3); // the result stays

        // Published files never carry the old name; the result is still there.
        (await client.PostAsync("/api/publication/manifest", null, Ct)).EnsureSuccessStatusCode();
        var participants = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "participants.json"), Ct);
        participants.ShouldNotContain(export.DisplayName + "\"");
        var published = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "matches.json"), Ct));
        published.GetProperty("matches").EnumerateArray().ShouldContain(m => m.GetProperty("id").GetGuid() == match.Id);

        // Every change is audited (fields only).
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        (await db.AuditEntries.AnyAsync(a => a.EntityKey == id.ToString() && a.Entity == "Participant", Ct)).ShouldBeTrue();
    }

    [Fact]
    public async Task Unknown_participant_is_404()
    {
        var client = api.Client();
        (await client.GetAsync($"/api/participants/{Guid.NewGuid()}/export", Ct)).StatusCode.ShouldBe(System.Net.HttpStatusCode.NotFound);
        (await client.PostAsync($"/api/participants/{Guid.NewGuid()}/anonymize", null, Ct)).StatusCode.ShouldBe(System.Net.HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Contact_email_is_validated_and_published_and_flagged_terms_are_saved()
    {
        var client = api.Client();
        (await client.PutAsJsonAsync("/api/settings/brand", new BrandDto("Griffy Champions League", null, "griffy.fc", null, "not-an-email"), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync("/api/settings/brand", new BrandDto("Griffy Champions League", null, "griffy.fc", null, "contato@griffy.test"), ApiWithDatabase.Json, Ct))
            .EnsureSuccessStatusCode();
        (await client.PostAsync("/api/publication/manifest", null, Ct)).EnsureSuccessStatusCode();
        var manifest = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "manifest.json"), Ct));
        manifest.GetProperty("league").GetProperty("contactEmail").GetString().ShouldBe("contato@griffy.test");

        var terms = await api.ReadAsync<FlaggedTermsDto>(await client.PutAsJsonAsync("/api/settings/flagged-terms",
            new FlaggedTermsDto(["palavrao", " Palavrao ", "xingamento"]), ApiWithDatabase.Json, Ct));
        terms.Terms.ShouldBe(["palavrao", "xingamento"]);
        (await client.PutAsJsonAsync("/api/settings/flagged-terms", new FlaggedTermsDto(["x"]), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Evidence_of_a_championship_closed_over_180_days_ago_is_purged()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Ret");
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync(
            $"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/fixtures", null, Ct));
        await api.ReadAsync<MatchDto>(await Post(client, $"/api/matches/{matches[0].Id}/evidence/link", new { url = "https://example.com/video" }));

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var service = new RetentionService(db, TimeProvider.System);
        (await service.PurgeAsync(Ct)).Evidence.ShouldBe(0); // not finished: kept

        await db.Seasons.Where(s => s.Id == season.Id).ExecuteUpdateAsync(x => x
            .SetProperty(s => s.Status, Griffy.Domain.Competition.SeasonStatus.Finished)
            .SetProperty(s => s.FinishedAt, DateTimeOffset.UtcNow.AddDays(-181)), Ct);
        (await service.PurgeAsync(Ct)).Evidence.ShouldBe(1);
        (await db.MatchEvidence.AnyAsync(e => e.MatchId == matches[0].Id, Ct)).ShouldBeFalse();
    }
}
