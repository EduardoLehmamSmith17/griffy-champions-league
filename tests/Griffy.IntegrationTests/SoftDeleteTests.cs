using System.Net;
using System.Net.Http.Json;
using Griffy.Application.Announcements;
using Griffy.Application.Competitions;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>Nothing is erased: championships, templates and notices are archived (soft delete) and can be restored.</summary>
public sealed class SoftDeleteTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Archived_season_leaves_lists_and_the_public_site_and_can_be_restored()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonAsync(api, client, "Arq", freeze: false);

        await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/archive", null, Ct));
        var list = await api.ReadAsync<List<SeasonSummaryDto>>(await client.GetAsync("/api/seasons", Ct));
        list.Single(s => s.Id == season.Id).IsArchived.ShouldBeTrue();
        (await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "seasons.json"), Ct)).ShouldNotContain(season.Id.ToString());

        await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/restore", null, Ct));
        (await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "seasons.json"), Ct)).ShouldContain(season.Id.ToString());
    }

    [Fact]
    public async Task Started_seasons_cannot_be_archived()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Arn");
        var response = await client.PostAsync($"/api/seasons/{season.Id}/archive", null, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Notices_are_archived_instead_of_deleted()
    {
        var client = api.Client();
        var notice = await api.ReadAsync<AnnouncementDto>(await client.PostAsJsonAsync("/api/announcements",
            new AnnouncementInput("Aviso arquivável", "Texto.", null, false), ApiWithDatabase.Json, Ct));
        (await client.DeleteAsync($"/api/announcements/{notice.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);

        var archived = await api.ReadAsync<AnnouncementDto>(await client.PostAsync($"/api/announcements/{notice.Id}/archive", null, Ct));
        archived.IsArchived.ShouldBeTrue();
        (await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "dashboard.json"), Ct)).ShouldNotContain("Aviso arquivável");
        (await api.ReadAsync<List<AnnouncementDto>>(await client.GetAsync("/api/announcements", Ct))).ShouldContain(a => a.Id == notice.Id);
    }
}
