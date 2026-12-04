using System.Net.Http.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Draws;
using Griffy.Application.Participants;
using Griffy.Domain.Competition;
using Griffy.Domain.Participants;

namespace Griffy.IntegrationTests;

/// <summary>Shared arrangements for integration tests (one place, reused by every test class).</summary>
internal static class Scenarios
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A season with 6 PS5 players and 8 clubs in FC 27; optionally frozen (status Draw).</summary>
    public static async Task<SeasonDto> SeasonAsync(ApiWithDatabase api, HttpClient client, string prefix, bool freeze = true, ScheduleSettings? schedule = null, CompetitionCategory category = CompetitionCategory.Main)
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
            new SeasonInput($"{prefix} Liga", "Temporada 1", fc27, null, null, null, false, null, null, Category: category, Schedule: schedule), ApiWithDatabase.Json, Ct));
        var division = season.Divisions.Single().Id;
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division}/registrations", registrations, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        season = await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/open-registration", null, Ct));
        if (freeze)
        {
            season = await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct));
        }

        return season;
    }

    /// <summary>A season with a confirmed official draw (2 groups of 3, status InProgress).</summary>
    public static async Task<SeasonDto> SeasonInProgressAsync(ApiWithDatabase api, HttpClient client, string prefix, ScheduleSettings? schedule = null, CompetitionCategory category = CompetitionCategory.Main)
    {
        var season = await SeasonAsync(api, client, prefix, schedule: schedule, category: category);
        var draw = await api.ReadAsync<DrawSummaryDto>(await client.PostAsJsonAsync($"/api/seasons/{season.Id}/draws",
            new PrepareDrawInput(season.Divisions.Single().Id, false), ApiWithDatabase.Json, Ct));
        await api.ReadAsync<DrawSummaryDto>(await client.PostAsync($"/api/draws/{draw.Id}/confirm", null, Ct));
        return await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season.Id}", Ct));
    }
}
