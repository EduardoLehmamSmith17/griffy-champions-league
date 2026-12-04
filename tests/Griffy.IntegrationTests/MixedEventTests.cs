using System.Net;
using System.Net.Http.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Participants;
using Griffy.Application.Teams;
using Griffy.Domain.Competition;
using Griffy.Domain.Participants;
using Griffy.Domain.Teams;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>
/// MVP 3 E9 (integration with MVP 2): one event with an Ultimate Team parallel and a Pro Clubs parallel. The category of
/// the participation rules is the modality, so the same person plays one championship of each modality (R1), never
/// two of the same one, and never two teams of the same Pro Clubs championship (R3).
/// </summary>
public sealed class MixedEventTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly ClubsRules Rules = new(MinOnField: 2, MinRoster: 2, MaxRoster: 3, GoalkeeperRequired: true, TransferWindowStart: null, TransferWindowEnd: null);

    [Fact]
    public async Task One_event_holds_an_Ultimate_Team_and_a_Pro_Clubs_parallel_with_the_rules_per_modality()
    {
        var client = api.Client();
        var ps5 = (await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct))).Single(p => p.Code == "PS5").Id;
        var fc27 = (await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct))).Single(v => v.ShortName == "FC 27").Id;

        var person = await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
            new ParticipantInput("Misto Jogador", null, ParticipantStatus.Active, null, false, [ps5], []), ApiWithDatabase.Json, Ct));
        (await client.PutAsJsonAsync($"/api/participants/{person.Id}/ultimate-teams/{fc27}", new UltimateTeamInput("Misto UT"), ApiWithDatabase.Json, Ct))
            .EnsureSuccessStatusCode();

        async Task<SeasonDto> CreateAsync(string name, Modality modality) =>
            await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
                new SeasonInput(name, "Temporada 1", fc27, null, null, null, false, null, null, Modality: modality,
                    ClubsRules: modality == Modality.Clubs ? Rules : null),
                ApiWithDatabase.Json, Ct));

        async Task<HttpResponseMessage> RegisterAsync(SeasonDto season, Guid competitor)
        {
            var current = await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season.Id}", Ct));
            var division = current.Divisions.Single();
            var list = division.Registrations.Append(new RegistrationDto(competitor, ps5, null)).DistinctBy(r => r.ParticipantId).ToList();
            return await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/registrations", list, ApiWithDatabase.Json, Ct);
        }

        async Task<TeamDto> TeamAsync(string name, string code) =>
            await api.ReadAsync<TeamDto>(await client.PostAsJsonAsync("/api/teams",
                new TeamInput(name, code, "#C9A45C", null, ps5, false), ApiWithDatabase.Json, Ct));

        Task<HttpResponseMessage> AddToSquadAsync(SeasonDto season, TeamDto team) =>
            client.PostAsJsonAsync($"/api/seasons/{season.Id}/roster/{team.Id}", new RosterAddInput(person.Id, PlayerPosition.Goalkeeper), ApiWithDatabase.Json, Ct);

        // The mixed event: one Ultimate Team parallel and one Pro Clubs parallel.
        var ut = await CreateAsync("Misto UT A", Modality.UltimateTeam);
        var clubs = await CreateAsync("Misto Clubs A", Modality.Clubs);
        var cup = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync("/api/events", new EventInput("Griffy Cup Misto", null), ApiWithDatabase.Json, Ct));
        await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/competitions", new AttachInput(ut.Id), ApiWithDatabase.Json, Ct));
        var mixed = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/competitions", new AttachInput(clubs.Id), ApiWithDatabase.Json, Ct));
        mixed.Kind.ShouldBe(EventKind.MixedModality);
        mixed.Competitions.Select(c => c.SeasonId).ShouldBe([ut.Id, clubs.Id], ignoreOrder: true);

        // R1 counts per modality: the same person plays the UT parallel and the Pro Clubs parallel.
        (await RegisterAsync(ut, person.Id)).EnsureSuccessStatusCode();
        var lions = await TeamAsync("Misto Leões", "MLE");
        (await RegisterAsync(clubs, lions.Id)).EnsureSuccessStatusCode();
        (await AddToSquadAsync(clubs, lions)).EnsureSuccessStatusCode();

        // R3: never two teams of the same Pro Clubs championship.
        var wolves = await TeamAsync("Misto Lobos", "MLO");
        (await RegisterAsync(clubs, wolves.Id)).EnsureSuccessStatusCode();
        var twoTeams = await AddToSquadAsync(clubs, wolves);
        twoTeams.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await twoTeams.Content.ReadAsStringAsync(Ct)).ShouldContain("R3");

        // R1: a second championship of the same modality in the same event is refused, in both modalities.
        var utB = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/parallels",
            new ParallelInput(ut.Id, "Misto UT B", "Temporada 1"), ApiWithDatabase.Json, Ct));
        var secondUt = await RegisterAsync(await SeasonOfAsync(utB, "Misto UT B"), person.Id);
        secondUt.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var message = await secondUt.Content.ReadAsStringAsync(Ct);
        message.ShouldContain("R1");
        message.ShouldContain("Misto UT A");

        var clubsB = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/parallels",
            new ParallelInput(clubs.Id, "Misto Clubs B", "Temporada 1"), ApiWithDatabase.Json, Ct));
        var otherClubs = await SeasonOfAsync(clubsB, "Misto Clubs B");
        otherClubs.Modality.ShouldBe(Modality.Clubs);
        var eagles = await TeamAsync("Misto Águias", "MAG");
        (await RegisterAsync(otherClubs, eagles.Id)).EnsureSuccessStatusCode();
        var secondClubs = await AddToSquadAsync(otherClubs, eagles);
        secondClubs.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await secondClubs.Content.ReadAsStringAsync(Ct)).ShouldContain("R1");

        // The championships of the event keep their own modality and the event stays mixed.
        var final = await api.ReadAsync<EventDto>(await client.GetAsync($"/api/events/{cup.Id}", Ct));
        final.Kind.ShouldBe(EventKind.MixedModality);
        final.Competitions.Count.ShouldBe(4);
        var modalities = final.Competitions.Select(c => c.Modality).ToList();
        modalities.Count(m => m == Modality.UltimateTeam).ShouldBe(2);
        modalities.Count(m => m == Modality.Clubs).ShouldBe(2);
    }

    private async Task<SeasonDto> SeasonOfAsync(EventDto ev, string name) =>
        await api.ReadAsync<SeasonDto>(await api.Client().GetAsync($"/api/seasons/{ev.Competitions.Single(c => c.Name == name).SeasonId}", Ct));
}
