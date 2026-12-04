using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Draws;
using Griffy.Application.Matches;
using Griffy.Application.Participants;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Griffy.Domain.Participants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>MVP 2, M1/M2: modality foundation and a complete Ultimate Team championship (D12, D13).</summary>
public sealed class UltimateTeamTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly SquadRules Squad = new(MaxSquadOverall: 85, MaxPlayersAboveOverall: 2, AboveOverall: 88, Nationality: "Brasil");

    [Fact]
    public async Task Ultimate_team_championship_runs_from_the_draw_to_the_standings()
    {
        var client = api.Client();
        var platforms = await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct));
        var ps5 = platforms.Single(p => p.Code == "PS5").Id;
        var versions = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));
        var fc27 = versions.Single(v => v.ShortName == "FC 27").Id;

        var players = new List<ParticipantDto>();
        for (var i = 1; i <= 4; i++)
        {
            players.Add(await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
                new ParticipantInput($"UT Jogador {i}", null, ParticipantStatus.Active, null, false, [ps5], []), ApiWithDatabase.Json, Ct)));
        }

        // Three players bring their Ultimate Team (one with a crest); the fourth has none yet.
        for (var i = 0; i < 3; i++)
        {
            (await client.PutAsJsonAsync($"/api/participants/{players[i].Id}/ultimate-teams/{fc27}", new UltimateTeamInput($"Time UT {i + 1}"), ApiWithDatabase.Json, Ct))
                .EnsureSuccessStatusCode();
        }

        using (var crest = CatalogAndParticipantsTests.Form(CatalogAndParticipantsTests.Png(), "escudo.png"))
        {
            var withCrest = await api.ReadAsync<UltimateTeamDto>(await client.PostAsync($"/api/participants/{players[0].Id}/ultimate-teams/{fc27}/crest", crest, Ct));
            withCrest.CrestPath.ShouldStartWith("images/crests/");
        }

        (await client.PutAsJsonAsync($"/api/participants/{players[3].Id}/ultimate-teams/{fc27}", new UltimateTeamInput("x"), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // name too short

        var created = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput("Copa UT", "Temporada 1", fc27, null, null, null, false, null, null, Modality: Modality.UltimateTeam, SquadRules: Squad),
            ApiWithDatabase.Json, Ct));
        created.Modality.ShouldBe(Modality.UltimateTeam);
        created.SquadRules!.MaxSquadOverall.ShouldBe(85);
        var division = created.Divisions.Single();
        var league = division.Config with { Format = CompetitionFormat.League, HomeAndAway = false, FirstStagePolicy = PlatformPolicy.CompatiblePlatforms };
        var season = await api.ReadAsync<SeasonDto>(await client.PutAsJsonAsync($"/api/seasons/{created.Id}",
            new SeasonInput("Copa UT", "Temporada 1", fc27, null, null, null, false, null, [new DivisionInput(division.Id, division.Name, league)],
                Modality: Modality.UltimateTeam, SquadRules: Squad),
            ApiWithDatabase.Json, Ct));

        // Nobody receives a catalog club in Ultimate Team.
        var url = $"/api/seasons/{season.Id}/divisions/{division.Id}/registrations";
        var clubId = await AnyClubEditionAsync(client, fc27);
        (await client.PutAsJsonAsync(url, players.Select((p, i) => new RegistrationDto(p.Id, ps5, i == 0 ? clubId : null)).ToList(), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        // Only players with an Ultimate Team for the championship's version can register (decided on 03/12/2026).
        (await client.PutAsJsonAsync(url, players.Select(p => new RegistrationDto(p.Id, ps5, null)).ToList(), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync($"/api/participants/{players[3].Id}/ultimate-teams/{fc27}", new UltimateTeamInput("Time UT 4"), ApiWithDatabase.Json, Ct))
            .EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync(url, players.Select(p => new RegistrationDto(p.Id, ps5, null)).ToList(), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        var preview = await api.ReadAsync<SeasonPreviewDto>(await client.GetAsync($"/api/seasons/{season.Id}/preview", Ct));
        preview.CanFreeze.ShouldBeTrue();
        preview.Divisions.Single().ClubPool.ShouldBeNull();

        var frozen = await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct));
        frozen.FrozenConfigHash.ShouldNotBeNull();

        // The draw has no club stage: it only orders the fixtures of the league.
        var draw = await api.ReadAsync<DrawSummaryDto>(await client.PostAsJsonAsync($"/api/seasons/{season.Id}/draws", new PrepareDrawInput(division.Id, false), ApiWithDatabase.Json, Ct));
        var presentation = await api.ReadAsync<DrawPresentationDto>(await client.GetAsync($"/api/draws/{draw.Id}/presentation", Ct));
        presentation.Clubs.ShouldBeEmpty();
        presentation.Steps.ShouldAllBe(s => s.Kind == "group");
        presentation.Modality.ShouldBe(Modality.UltimateTeam);
        var revealed = presentation.Entrants.Single(e => e.Id == players[0].Id);
        revealed.Team.ShouldBe("Time UT 1"); // the screen shows the player with the UT team and its crest
        revealed.TeamImagePath.ShouldNotBeNull();
        await api.ReadAsync<DrawSummaryDto>(await client.PostAsync($"/api/draws/{draw.Id}/confirm", null, Ct));

        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/fixtures", null, Ct));
        matches.Count.ShouldBe(6); // 4 players, single round robin
        var withTeam = matches.SelectMany(m => new[] { m.Home, m.Away }).First(s => s.ParticipantId == players[0].Id);
        withTeam.Club.ShouldBe("Time UT 1");
        withTeam.CrestPath.ShouldStartWith("images/crests/");
        matches.SelectMany(m => new[] { m.Home, m.Away }).First(s => s.ParticipantId == players[3].Id).Club.ShouldBe("Time UT 4");

        foreach (var match in matches)
        {
            (await client.PostAsJsonAsync($"/api/matches/{match.Id}/confirm", new ScoreInput(2, 1, null, null, null), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        }

        var standings = await api.ReadAsync<List<StandingTableDto>>(await client.GetAsync($"/api/seasons/{season.Id}/standings", Ct));
        standings.Single().Rows.Sum(r => r.Played).ShouldBe(12);
        standings.Single().Rows.Sum(r => r.Points).ShouldBe(18); // 6 wins × 3 points

        // Private squad evidence of a player of the match; never of somebody else.
        using (var squad = CatalogAndParticipantsTests.Form(CatalogAndParticipantsTests.Png(), "elenco.png"))
        {
            var updated = await api.ReadAsync<MatchDto>(await client.PostAsync($"/api/matches/{matches[0].Id}/evidence/squad/{matches[0].Home.ParticipantId}", squad, Ct));
            updated.Evidence.ShouldContain(e => e.Kind == EvidenceKind.Squad && e.ParticipantId == matches[0].Home.ParticipantId);
        }

        var outsider = players.Select(p => p.Id).First(id => id != matches[0].Home.ParticipantId && id != matches[0].Away.ParticipantId);
        using (var squad = CatalogAndParticipantsTests.Form(CatalogAndParticipantsTests.Png(), "elenco.png"))
        {
            (await client.PostAsync($"/api/matches/{matches[0].Id}/evidence/squad/{outsider}", squad, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        // Publication: modality, squad rules and the teams, nothing private.
        using var seasons = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "seasons.json"), Ct));
        var published = seasons.RootElement.GetProperty("seasons").EnumerateArray().Single(s => s.GetProperty("name").GetString() == "Copa UT");
        published.GetProperty("modality").GetString().ShouldBe("UltimateTeam");
        published.GetProperty("squadRules").GetProperty("maxSquadOverall").GetInt32().ShouldBe(85);
        var entrants = published.GetProperty("divisions")[0].GetProperty("entrants").EnumerateArray().ToList();
        entrants.Single(e => e.GetProperty("participantId").GetGuid() == players[1].Id).GetProperty("club").GetString().ShouldBe("Time UT 2");
        entrants.ShouldAllBe(e => !e.GetProperty("clubDefinedByOrganizer").GetBoolean());

        var participantsJson = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "participants.json"), Ct);
        participantsJson.ShouldContain("\"ultimateTeams\":[{\"gameVersion\":");
        participantsJson.ShouldNotContain("elenco");

        using var stats = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "stats.json"), Ct));
        stats.RootElement.GetProperty("modalities").EnumerateArray().Select(m => m.GetProperty("modality").GetString()).ShouldContain("UltimateTeam");
        // E6: categories never mix. The UT rating only has these UT matches; no other category has any of them.
        var ids = matches.Select(m => m.Id).ToHashSet();
        foreach (var category in stats.RootElement.GetProperty("categories").EnumerateArray())
        {
            var used = category.GetProperty("ratings").EnumerateArray()
                .SelectMany(r => r.GetProperty("history").EnumerateArray()).Select(h => h.GetProperty("matchId").GetGuid()).ToList();
            if (category.GetProperty("modality").GetString() == "UltimateTeam")
            {
                ids.ShouldAllBe(id => used.Count(x => x == id) == 2);
                category.GetProperty("career").GetProperty("highlights").GetProperty("matches").GetInt32().ShouldBeGreaterThanOrEqualTo(6);
            }
            else
            {
                used.ShouldNotContain(id => ids.Contains(id));
            }
        }

        var regulation = await client.GetStringAsync($"/api/seasons/{season.Id}/regulation", Ct);
        regulation.ShouldContain("Ultimate Team");
        regulation.ShouldContain("Overall máximo do elenco");
    }

    [Fact]
    public async Task Squad_rules_and_clubs_modality_are_validated()
    {
        var client = api.Client();
        var versions = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));
        var fc27 = versions.Single(v => v.ShortName == "FC 27").Id;

        async Task<HttpStatusCode> CreateAsync(string name, Modality modality, SquadRules? rules) =>
            (await client.PostAsJsonAsync("/api/seasons", new SeasonInput(name, "Temporada 1", fc27, null, null, null, false, null, null, Modality: modality, SquadRules: rules),
                ApiWithDatabase.Json, Ct)).StatusCode;

        (await CreateAsync("Val UT 1", Modality.UltimateTeam, new SquadRules(MaxSquadOverall: 120))).ShouldBe(HttpStatusCode.BadRequest);
        (await CreateAsync("Val UT 2", Modality.UltimateTeam, new SquadRules(MaxPlayersAboveOverall: 2))).ShouldBe(HttpStatusCode.BadRequest); // needs the overall too
        (await CreateAsync("Val UT 3", Modality.RealClubs, Squad)).ShouldBe(HttpStatusCode.BadRequest); // squad rules only exist in UT
        (await CreateAsync("Val Clubs", Modality.Clubs, new SquadRules(MaxSquadOverall: 80))).ShouldBe(HttpStatusCode.BadRequest); // squad rules are Ultimate Team only
        (await CreateAsync("Val UT 4", Modality.UltimateTeam, new SquadRules(FreeText: "  "))).ShouldBe(HttpStatusCode.Created); // empty = no restriction
    }

    [Fact]
    public async Task Real_clubs_championship_keeps_the_mvp1_shape()
    {
        var client = api.Client();
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Reg");
        season.Modality.ShouldBe(Modality.RealClubs);

        // Other tests share the published folder, so only this championship is checked.
        using var published = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "seasons.json"), Ct));
        var entry = published.RootElement.GetProperty("seasons").EnumerateArray()
            .Single(e => e.GetProperty("id").GetGuid() == season.Id);
        entry.TryGetProperty("modality", out _).ShouldBeFalse();
        entry.TryGetProperty("squadRules", out _).ShouldBeFalse();

        // The rules snapshot of real clubs has exactly the MVP 1 keys (same hash rules as before MVP 2).
        using var frozen = JsonDocument.Parse(await FrozenConfigAsync(season.Id));
        frozen.RootElement.EnumerateObject().Select(p => p.Name).ShouldBe(["id", "name", "edition", "gameVersionId", "rules", "divisions"], ignoreOrder: true); // jsonb reorders keys
    }

    private async Task<string> FrozenConfigAsync(Guid seasonId)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Griffy.Infrastructure.Persistence.GriffyDbContext>();
        return await db.Seasons.Where(s => s.Id == seasonId).Select(s => s.FrozenConfig!).SingleAsync(Ct);
    }

    private async Task<Guid> AnyClubEditionAsync(HttpClient client, Guid versionId)
    {
        var csv = "nome;cor_principal;estrelas\nUT Clube 1;#112233;5";
        (await client.PostAsJsonAsync("/api/club-import/commit", new ClubImportRequest(versionId, csv, "Teste", new DateOnly(2026, 12, 2)), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        using var clubs = JsonDocument.Parse(await client.GetStringAsync("/api/clubs", Ct));
        return clubs.RootElement.EnumerateArray().First(c => c.GetProperty("name").GetString() == "UT Clube 1")
            .GetProperty("editions")[0].GetProperty("id").GetGuid();
    }
}
