using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Competitions;
using Griffy.Domain.Competition;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>MVP 3 E1 (D20, ADR-008): events group championships without touching their results.</summary>
public sealed class EventTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_championship_gets_its_own_standalone_event()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonAsync(api, client, "Ev1", freeze: false);

        season.EventId.ShouldBe(season.Id);
        season.Role.ShouldBe(CompetitionRole.Main);
        var standalone = await api.ReadAsync<EventDto>(await client.GetAsync($"/api/events/{season.Id}", Ct));
        standalone.Name.ShouldBe(season.Name);
        standalone.Kind.ShouldBe(EventKind.Standalone);
        standalone.Competitions.Single().SeasonId.ShouldBe(season.Id);
    }

    [Fact]
    public async Task Parallels_share_an_event_and_a_cloned_parallel_copies_the_configuration_without_players()
    {
        var client = api.Client();
        var first = await Scenarios.SeasonAsync(api, client, "Ev2", freeze: false);
        var second = await Scenarios.SeasonAsync(api, client, "Ev3", freeze: false);
        var cup = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync("/api/events",
            new EventInput("Griffy Cup Teste", "Duas chaves."), ApiWithDatabase.Json, Ct));

        await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/competitions", new AttachInput(first.Id), ApiWithDatabase.Json, Ct));
        var two = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/competitions", new AttachInput(second.Id), ApiWithDatabase.Json, Ct));
        two.Kind.ShouldBe(EventKind.ParallelIndependent);
        two.Competitions.ShouldAllBe(c => c.Role == CompetitionRole.Parallel);
        // The standalone events left empty by the moves are gone.
        (await client.GetAsync($"/api/events/{first.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var three = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/parallels",
            new ParallelInput(first.Id, "Ev2 Paralela C", "Temporada 1"), ApiWithDatabase.Json, Ct));
        var clone = three.Competitions.Single(c => c.Name == "Ev2 Paralela C");
        clone.Registrations.ShouldBe(0);
        var cloned = await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{clone.SeasonId}", Ct));
        cloned.Rules.PointsWin.ShouldBe(first.Rules.PointsWin);
        cloned.Rules.TieBreakers.ShouldBe(first.Rules.TieBreakers);
        cloned.Divisions.Single().Config.ShouldBe(first.Divisions.Single().Config);
        cloned.Modality.ShouldBe(first.Modality);
        cloned.GameVersionId.ShouldBe(first.GameVersionId);
        cloned.EventId.ShouldBe(cup.Id);

        // Back alone: the championship returns to an event of its own and stays intact.
        var left = await api.ReadAsync<EventDto>(await client.DeleteAsync($"/api/events/{cup.Id}/competitions/{second.Id}", Ct));
        left.Competitions.Count.ShouldBe(2);
        var alone = await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{second.Id}", Ct));
        alone.Role.ShouldBe(CompetitionRole.Main);
        alone.EventId.ShouldNotBe(cup.Id);
        alone.Divisions.Single().Registrations.Count.ShouldBe(6);
    }

    [Fact]
    public async Task Archiving_an_event_archives_its_championships_and_restoring_brings_them_back()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonAsync(api, client, "Ev4", freeze: false);
        var cup = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync("/api/events", new EventInput("Copa Arquivo", null), ApiWithDatabase.Json, Ct));
        await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/competitions", new AttachInput(season.Id), ApiWithDatabase.Json, Ct));

        var archived = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/archive",
            new { archive = true }, ApiWithDatabase.Json, Ct));
        archived.IsArchived.ShouldBeTrue();
        archived.Competitions.ShouldAllBe(c => c.IsArchived);
        (await client.PostAsJsonAsync($"/api/events/{cup.Id}/parallels", new ParallelInput(season.Id, "Ev4 Nova", "T1"), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var restored = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/archive",
            new { archive = false }, ApiWithDatabase.Json, Ct));
        restored.Competitions.ShouldAllBe(c => !c.IsArchived);
    }

    [Fact]
    public async Task Events_are_published_with_the_flag_and_match_the_shared_contract()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonAsync(api, client, "Ev5"); // frozen: publicly visible

        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "manifest.json"), Ct));
        manifest.RootElement.GetProperty("features").GetProperty("events").GetBoolean().ShouldBeTrue();
        manifest.RootElement.GetProperty("files").TryGetProperty("events", out _).ShouldBeTrue();

        using var published = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "events.json"), Ct));
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures", "events.example.json"), Ct));
        var publishedEvent = published.RootElement.GetProperty("events").EnumerateArray().First(e => e.GetProperty("id").GetGuid() == season.Id);
        var fixtureEvent = fixture.RootElement.GetProperty("events")[0];
        Keys(published.RootElement).ShouldBe(Keys(fixture.RootElement));
        Keys(publishedEvent).ShouldBe(Keys(fixtureEvent));
        Keys(publishedEvent.GetProperty("competitions")[0]).ShouldBe(Keys(fixtureEvent.GetProperty("competitions")[0]));
        publishedEvent.GetProperty("kind").GetString().ShouldBe("Standalone");
    }

    private static List<string> Keys(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
}
