using System.Net;
using System.Net.Http.Json;
using Griffy.Application.Announcements;
using Griffy.Application.Competitions;
using Griffy.Application.Honours;
using Griffy.Application.Matches;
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
    public async Task Archived_started_season_leaves_statistics_and_rivalries_until_restored()
    {
        // Decided on 03/12/2026: archiving any championship takes its numbers out of everything; restoring brings them back.
        var client = api.Client();
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Arn");
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync(
            $"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/fixtures", null, Ct));
        var match = matches[0];
        await api.ReadAsync<MatchDto>(await client.PostAsJsonAsync($"/api/matches/{match.Id}/confirm", new ScoreInput(2, 1, null, null, null), ApiWithDatabase.Json, Ct));
        var home = match.Home.ParticipantId.ToString();

        async Task<string> Published(string file) => await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, file), Ct);
        (await Published("stats.json")).ShouldContain(home);

        await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/archive", null, Ct));
        (await Published("stats.json")).ShouldNotContain(home);
        (await Published("stats.json")).ShouldNotContain(season.Id.ToString());

        await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/restore", null, Ct));
        (await Published("stats.json")).ShouldContain(home);
    }

    [Fact]
    public async Task Archived_finished_season_leaves_the_hall_of_fame_until_restored()
    {
        // DP-35: an archived championship leaves the Hall of Fame too (titles and podiums); restoring brings it back.
        var client = api.Client();
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Arh");
        var division = season.Divisions.Single().Id;
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division}/fixtures", null, Ct));
        foreach (var m in matches)
        {
            (await client.PostAsJsonAsync($"/api/matches/{m.Id}/confirm", new ScoreInput(1, 0, null, null, null), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        }

        // Group stage only: the organizer confirms the podium with a public reason.
        var closed = await client.PostAsJsonAsync($"/api/seasons/{season.Id}/close",
            new CloseSeasonInput([new DivisionPodiumInput(division, matches[0].Home.ParticipantId, matches[0].Away.ParticipantId, null, "Encerrado na fase de grupos.")]),
            ApiWithDatabase.Json, Ct);
        closed.IsSuccessStatusCode.ShouldBeTrue(await closed.Content.ReadAsStringAsync(Ct));
        var champion = matches[0].Home.ParticipantId.ToString();

        async Task<string> HallOfFame() => await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "hall-of-fame.json"), Ct);
        (await HallOfFame()).ShouldContain(champion);

        await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/archive", null, Ct));
        (await HallOfFame()).ShouldNotContain(champion);

        await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/restore", null, Ct));
        (await HallOfFame()).ShouldContain(champion);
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
