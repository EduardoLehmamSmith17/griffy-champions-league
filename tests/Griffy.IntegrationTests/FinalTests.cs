using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Draws;
using Griffy.Application.Honours;
using Griffy.Application.Matches;
using Griffy.Application.Participants;
using Griffy.Application.Teams;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Draw;
using Griffy.Domain.Participants;
using Griffy.Domain.Teams;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>MVP 3 E4: finals fed by the competitions of an event, club conflicts and promotion between series.</summary>
public sealed class FinalTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_final_waits_for_every_slot_takes_the_champions_and_holds_them()
    {
        var client = api.Client();
        await ClubsAsync(client, "Fin1", 8);
        var (cup, a, b, final) = await EventWithFinalAsync(client, "Fin1");
        await SetRulesAsync(client, cup, ClubConflictRule.Mirror);
        var pa = await PlayersAsync(client, "Fin1 A", 2);
        var pb = await PlayersAsync(client, "Fin1 B", 2);

        // Registrations of the final come only from its slots; freezing waits for every slot.
        (await client.PutAsJsonAsync($"/api/seasons/{final}/divisions/{await DivisionAsync(client, final)}/registrations",
            new[] { new RegistrationDto(pa[0], await Ps5Async(client), null) }, ApiWithDatabase.Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/seasons/{final}/open-registration", null, Ct)).EnsureSuccessStatusCode();
        var early = await client.PostAsync($"/api/seasons/{final}/freeze", null, Ct);
        early.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await early.Content.ReadAsStringAsync(Ct)).ShouldContain("Vagas da final");

        await PlayAndCloseAsync(client, a, pa);
        var half = await FinalAsync(client, cup);
        half.Complete.ShouldBeFalse();
        half.Slots.Single(s => s.SourceSeasonId == a).ParticipantId.ShouldBe(pa[0]);
        (await RegistrationsAsync(client, final)).Select(r => r.ParticipantId).ShouldBe([pa[0]]); // R4: held at once

        // R4: the finalist cannot join another championship of the modality while the final is open.
        var other = await SeasonAsync(client, "Fin1 Outra Liga");
        var refused = await client.PutAsJsonAsync($"/api/seasons/{other}/divisions/{await DivisionAsync(client, other)}/registrations",
            new[] { new RegistrationDto(pa[0], await Ps5Async(client), null) }, ApiWithDatabase.Json, Ct);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("R1");

        await PlayAndCloseAsync(client, b, pb);
        var full = await FinalAsync(client, cup);
        full.Complete.ShouldBeTrue();
        (await RegistrationsAsync(client, final)).Select(r => r.ParticipantId).Order().ShouldBe(new[] { pa[0], pb[0] }.Order());
        (await RegistrationsAsync(client, final)).ShouldAllBe(r => r.ClubEditionId != null); // mirror: each brings its club

        (await client.PostAsync($"/api/seasons/{final}/freeze", null, Ct)).EnsureSuccessStatusCode();
        await DrawAsync(client, final); // a league with the finalists' clubs only draws the order
        (await client.PostAsJsonAsync($"/api/events/{cup}/final/decline", new DeclineInput(pa[0], "Tarde demais."), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_decline_passes_the_slot_to_the_next_and_can_be_undone()
    {
        var client = api.Client();
        await ClubsAsync(client, "Fin2", 8);
        var (cup, a, _, final) = await EventWithFinalAsync(client, "Fin2");
        await SetRulesAsync(client, cup, ClubConflictRule.Mirror);
        var pa = await PlayersAsync(client, "Fin2 A", 2);
        await PlayAndCloseAsync(client, a, pa);

        var declined = await api.ReadAsync<FinalDto>(await client.PostAsJsonAsync($"/api/events/{cup}/final/decline",
            new DeclineInput(pa[0], "Viagem marcada."), ApiWithDatabase.Json, Ct));
        var slot = declined.Slots.Single(s => s.SourceSeasonId == a);
        slot.ParticipantId.ShouldBe(pa[1]);
        slot.Substitute.ShouldBeTrue();
        (await RegistrationsAsync(client, final)).Select(r => r.ParticipantId).ShouldBe([pa[1]]);

        // E5: the slots and the decision are public in events.json once the final leaves the draft.
        (await client.PostAsync($"/api/seasons/{final}/open-registration", null, Ct)).EnsureSuccessStatusCode();
        using (var events = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "events.json"), Ct)))
        {
            var published = events.RootElement.GetProperty("events").EnumerateArray().Single(e => e.GetProperty("id").GetGuid() == cup).GetProperty("final");
            published.GetProperty("seasonId").GetGuid().ShouldBe(final);
            var slot0 = published.GetProperty("slots").EnumerateArray().Single(x => x.GetProperty("sourceSeasonId").GetGuid() == a);
            slot0.GetProperty("participantId").GetGuid().ShouldBe(pa[1]);
            slot0.GetProperty("substitute").GetBoolean().ShouldBeTrue();
            var note = published.GetProperty("decisions")[0];
            note.GetProperty("kind").GetString().ShouldBe("Decline");
            note.GetProperty("publicNote").GetString().ShouldBe("Viagem marcada.");
        }

        var decision = declined.Decisions.Single();
        var undone = await api.ReadAsync<FinalDto>(await client.PostAsync($"/api/events/{cup}/final/decisions/{decision.Id}/revoke", null, Ct));
        undone.Slots.Single(s => s.SourceSeasonId == a).ParticipantId.ShouldBe(pa[0]);
        undone.Decisions.Single().IsActive.ShouldBeFalse(); // kept in the public history
    }

    [Fact]
    public async Task Finalists_with_the_same_club_get_new_clubs_of_the_same_stars_in_a_verifiable_draw()
    {
        var client = api.Client();
        await ClubsAsync(client, "Fin3", 8);
        var (cup, a, b, final) = await EventWithFinalAsync(client, "Fin3", ClubPoolMode.Shared);
        var pa = await PlayersAsync(client, "Fin3 A", 2);
        var pb = await PlayersAsync(client, "Fin3 B", 2);
        (await client.PutAsJsonAsync($"/api/events/{cup}/final/rules",
            QualificationRules.Default with { PerCompetition = 2, ClubConflict = ClubConflictRule.ConflictDraw }, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        // Shared pool: both parallels play with the same two clubs, so every club is in conflict.
        await PlayAndCloseAsync(client, a, pa);
        await PlayAndCloseAsync(client, b, pb);
        var sourceClubs = (await RegistrationsAsync(client, a)).Concat(await RegistrationsAsync(client, b)).ToDictionary(r => r.ParticipantId, r => r.ClubEditionId!.Value);

        var waiting = await FinalAsync(client, cup);
        waiting.Complete.ShouldBeTrue();
        waiting.NeedClub.Count.ShouldBe(4);
        (await client.PostAsync($"/api/seasons/{final}/open-registration", null, Ct)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/seasons/{final}/freeze", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var prepared = await api.ReadAsync<FinalDto>(await client.PostAsync($"/api/events/{cup}/final/club-draw", null, Ct));
        prepared.PendingClubDrawId.ShouldNotBeNull();
        var confirmed = await api.ReadAsync<FinalDto>(await client.PostAsync($"/api/events/{cup}/final/club-draw/{prepared.PendingClubDrawId}/confirm", null, Ct));
        confirmed.NeedClub.ShouldBeEmpty();

        var stars = await StarsAsync(client);
        var finalists = await RegistrationsAsync(client, final);
        finalists.Count.ShouldBe(4);
        finalists.Select(r => r.ClubEditionId!.Value).Distinct().Count().ShouldBe(4);
        finalists.ShouldAllBe(r => r.ClubEditionId != sourceClubs[r.ParticipantId] && stars[r.ClubEditionId!.Value] == stars[sourceClubs[r.ParticipantId]]);

        using var transparency = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "transparency.json"), Ct));
        var published = transparency.RootElement.GetProperty("draws").EnumerateArray().Single(d => d.GetProperty("id").GetGuid() == prepared.PendingClubDrawId);
        published.GetProperty("algorithm").GetString().ShouldBe(GriffyClubDraw.Algorithm);
        var recomputed = GriffyClubDraw.Run(published.GetProperty("inputsCanonical").GetString()!, published.GetProperty("seed").GetString()!);
        recomputed.Clubs.ShouldAllBe(c => finalists.Any(r => r.ParticipantId == c.ParticipantId && r.ClubEditionId == c.ClubId));

        (await client.PostAsync($"/api/seasons/{final}/freeze", null, Ct)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task The_next_edition_moves_players_up_and_down_between_series()
    {
        var client = api.Client();
        await ClubsAsync(client, "Ser", 8);
        var (cup, a, b) = await EventWithParallelsAsync(client, "Ser");
        await api.ReadAsync<EventDto>(await client.PutAsJsonAsync($"/api/events/{cup}/competitions/{a}/role", new RoleInput(CompetitionRole.Division, 1), ApiWithDatabase.Json, Ct));
        await api.ReadAsync<EventDto>(await client.PutAsJsonAsync($"/api/events/{cup}/competitions/{b}/role", new RoleInput(CompetitionRole.Division, 2), ApiWithDatabase.Json, Ct));
        await api.ReadAsync<EventDto>(await client.PutAsJsonAsync($"/api/events/{cup}/promotion", new PromotionInput(1, 1), ApiWithDatabase.Json, Ct));
        var pa = await PlayersAsync(client, "Ser A", 3);
        var pb = await PlayersAsync(client, "Ser B", 3);

        (await client.PostAsJsonAsync($"/api/events/{cup}/next-edition", new NextEditionInput("Ser Cup", "Temporada 2"), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // every series must be closed

        await PlayAndCloseAsync(client, a, pa);
        await PlayAndCloseAsync(client, b, pb);
        var next = await api.ReadAsync<NextEditionResult>(await client.PostAsJsonAsync($"/api/events/{cup}/next-edition",
            new NextEditionInput("Ser Cup", "Temporada 2"), ApiWithDatabase.Json, Ct));

        next.Warnings.ShouldBeEmpty();
        var series = next.Event.Competitions.OrderBy(c => c.Level).ToList();
        series.Select(c => c.Level).ShouldBe([1, 2]);
        series.ShouldAllBe(c => c.Role == CompetitionRole.Division && c.Status == SeasonStatus.Draft);
        (await RegistrationsAsync(client, series[0].SeasonId)).Select(r => r.ParticipantId).Order().ShouldBe(new[] { pa[0], pa[1], pb[0] }.Order());
        (await RegistrationsAsync(client, series[1].SeasonId)).Select(r => r.ParticipantId).Order().ShouldBe(new[] { pb[1], pb[2], pa[2] }.Order());
    }

    [Fact]
    public async Task A_Pro_Clubs_team_that_gets_a_slot_passed_on_keeps_players_active_elsewhere()
    {
        // DP-57 (03/12/2026): a team that reaches the final through a slot passed on keeps the players who already play
        // another Pro Clubs championship; in the normal flow R1 still holds.
        var client = api.Client();
        var (cup, a, _, final) = await EventWithFinalAsync(client, "Fin5", modality: Modality.Clubs);
        var first = await ProClubsTeamAsync(client, "Fin5 Leões", "F5L");
        var second = await ProClubsTeamAsync(client, "Fin5 Lobos", "F5B");
        await PlayAndCloseAsync(client, a, [first.Team, second.Team]);
        (await RegistrationsAsync(client, final)).Select(r => r.ParticipantId).ShouldBe([first.Team]);

        // The runner-up team joins another Pro Clubs championship once its parallel is over.
        var other = await SeasonAsync(client, "Fin5 Outra Copa", Modality.Clubs);
        (await client.PutAsJsonAsync($"/api/seasons/{other}/divisions/{await DivisionAsync(client, other)}/registrations",
            new[] { new RegistrationDto(second.Team, await Ps5Async(client), null) }, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        // The champion declines: the slot passes to the runner-up, whose players stay in both championships.
        var declined = await api.ReadAsync<FinalDto>(await client.PostAsJsonAsync($"/api/events/{cup}/final/decline",
            new DeclineInput(first.Team, "Time desfeito."), ApiWithDatabase.Json, Ct));
        var slot = declined.Slots.Single(s => s.SourceSeasonId == a);
        slot.ParticipantId.ShouldBe(second.Team);
        slot.Substitute.ShouldBeTrue();
        (await RegistrationsAsync(client, final)).Select(r => r.ParticipantId).ShouldBe([second.Team]);
        var squad = await api.ReadAsync<List<RosterEntryDto>>(await client.GetAsync($"/api/seasons/{final}/roster", Ct));
        squad.Where(e => e.TeamId == second.Team).Select(e => e.ParticipantId).Order().ShouldBe(second.Players.Order());
        var elsewhere = await api.ReadAsync<List<RosterEntryDto>>(await client.GetAsync($"/api/seasons/{other}/roster", Ct));
        elsewhere.Select(e => e.ParticipantId).Order().ShouldBe(second.Players.Order());

        // R1 still holds for a third championship.
        var third = await SeasonAsync(client, "Fin5 Terceira Copa", Modality.Clubs);
        var stranger = await api.ReadAsync<TeamDto>(await client.PostAsJsonAsync("/api/teams",
            new TeamInput("Fin5 Águias", "F5A", null, null, await Ps5Async(client), false), ApiWithDatabase.Json, Ct));
        (await client.PutAsJsonAsync($"/api/seasons/{third}/divisions/{await DivisionAsync(client, third)}/registrations",
            new[] { new RegistrationDto(stranger.Id, await Ps5Async(client), null) }, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        var refused = await client.PostAsJsonAsync($"/api/seasons/{third}/roster/{stranger.Id}", new RosterAddInput(second.Players[1], PlayerPosition.Forward), ApiWithDatabase.Json, Ct);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("R1");
    }

    /// <summary>A Pro Clubs team with a permanent squad of two (goalkeeper captain and forward).</summary>
    private async Task<(Guid Team, List<Guid> Players)> ProClubsTeamAsync(HttpClient client, string name, string code)
    {
        var ps5 = await Ps5Async(client);
        var team = await api.ReadAsync<TeamDto>(await client.PostAsJsonAsync("/api/teams",
            new TeamInput(name, code, null, null, ps5, false), ApiWithDatabase.Json, Ct));
        var players = await PlayersAsync(client, name, 2);
        await api.ReadAsync<List<TeamMemberDto>>(await client.PutAsJsonAsync($"/api/participants/{players[0]}/pro-clubs", new ProClubsInput([team.Id], PlayerPosition.Goalkeeper), ApiWithDatabase.Json, Ct));
        var members = await api.ReadAsync<List<TeamMemberDto>>(await client.PutAsJsonAsync($"/api/participants/{players[1]}/pro-clubs", new ProClubsInput([team.Id], PlayerPosition.Forward), ApiWithDatabase.Json, Ct));
        var keeper = members.Single(m => m.ParticipantId == players[0]);
        await api.ReadAsync<List<TeamMemberDto>>(await client.PutAsJsonAsync($"/api/teams/{team.Id}/members/{keeper.Id}", new RosterUpdateInput(PlayerPosition.Goalkeeper, RosterRole.Captain), ApiWithDatabase.Json, Ct));
        return (team.Id, players);
    }

    private async Task SetRulesAsync(HttpClient client, Guid cup, ClubConflictRule rule) =>
        (await client.PutAsJsonAsync($"/api/events/{cup}/final/rules", QualificationRules.Default with { ClubConflict = rule }, ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

    private async Task<FinalDto> FinalAsync(HttpClient client, Guid cup) => await api.ReadAsync<FinalDto>(await client.GetAsync($"/api/events/{cup}/final", Ct));

    private async Task<(Guid Event, Guid A, Guid B, Guid Final)> EventWithFinalAsync(HttpClient client, string prefix, ClubPoolMode pool = ClubPoolMode.Separate, Modality modality = Modality.RealClubs)
    {
        var (cup, a, b) = await EventWithParallelsAsync(client, prefix, pool, modality);
        var withFinal = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup}/final",
            new ParallelInput(a, $"{prefix} Final", "Temporada 1"), ApiWithDatabase.Json, Ct));
        var final = withFinal.Competitions.Single(c => c.Role == CompetitionRole.Final).SeasonId;
        (await client.PostAsJsonAsync($"/api/events/{cup}/final", new ParallelInput(a, $"{prefix} Final 2", "Temporada 1"), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // one final per event
        return (cup, a, b, final);
    }

    /// <summary>Two parallels in a league of a single round (quick to play).</summary>
    private async Task<(Guid Event, Guid A, Guid B)> EventWithParallelsAsync(HttpClient client, string prefix, ClubPoolMode pool = ClubPoolMode.Separate, Modality modality = Modality.RealClubs)
    {
        var first = await SeasonAsync(client, $"{prefix} Chave A", modality);
        var cup = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync("/api/events", new EventInput($"{prefix} Cup", null, pool), ApiWithDatabase.Json, Ct));
        (await client.PostAsJsonAsync($"/api/events/{cup.Id}/competitions", new AttachInput(first), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        var both = await api.ReadAsync<EventDto>(await client.PostAsJsonAsync($"/api/events/{cup.Id}/parallels",
            new ParallelInput(first, $"{prefix} Chave B", "Temporada 1"), ApiWithDatabase.Json, Ct));
        return (cup.Id, first, both.Competitions.Single(c => c.SeasonId != first).SeasonId);
    }

    private static readonly ClubsRules SmallSquads = new(MinOnField: 2, MinRoster: 2, MaxRoster: 3, GoalkeeperRequired: true, TransferWindowStart: null, TransferWindowEnd: null);

    private async Task<Guid> SeasonAsync(HttpClient client, string name, Modality modality = Modality.RealClubs)
    {
        var fc27 = (await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct))).Single(v => v.ShortName == "FC 27").Id;
        var clubsRules = modality == Modality.Clubs ? SmallSquads : null;
        var season = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput(name, "Temporada 1", fc27, null, null, null, false, null, null, Modality: modality, ClubsRules: clubsRules), ApiWithDatabase.Json, Ct));
        var division = season.Divisions.Single();
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}",
            new SeasonInput(season.Name, season.Edition, season.GameVersionId, null, null, null, false, null,
                [new DivisionInput(division.Id, division.Name, division.Config with { Format = CompetitionFormat.League, HomeAndAway = false, FirstStagePolicy = PlatformPolicy.CompatiblePlatforms })],
                Modality: modality, ClubsRules: clubsRules),
            ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        return season.Id;
    }

    private async Task<Guid> Ps5Async(HttpClient client) =>
        (await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct))).Single(p => p.Code == "PS5").Id;

    private async Task<List<Guid>> PlayersAsync(HttpClient client, string prefix, int count)
    {
        var ps5 = await Ps5Async(client);
        var ids = new List<Guid>();
        for (var i = 1; i <= count; i++)
        {
            ids.Add((await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
                new ParticipantInput($"{prefix} Jogador {i}", null, ParticipantStatus.Active, null, false, [ps5], []), ApiWithDatabase.Json, Ct))).Id);
        }

        return ids;
    }

    private async Task ClubsAsync(HttpClient client, string prefix, int count)
    {
        var fc27 = (await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct))).Single(v => v.ShortName == "FC 27").Id;
        var csv = "nome;cor_principal;estrelas\n" + string.Join('\n', Enumerable.Range(1, count).Select(i => $"{prefix} Clube {i};#112233;5"));
        (await client.PostAsJsonAsync("/api/club-import/commit", new ClubImportRequest(fc27, csv, "Teste", new DateOnly(2026, 12, 3)), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
    }

    private async Task<Dictionary<Guid, int>> StarsAsync(HttpClient client) =>
        (await api.ReadAsync<List<ClubDto>>(await client.GetAsync("/api/clubs", Ct))).SelectMany(c => c.Editions).ToDictionary(e => e.Id, e => e.StarsTenths);

    private async Task<Guid> DivisionAsync(HttpClient client, Guid season) =>
        (await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season}", Ct))).Divisions.Single().Id;

    private async Task<IReadOnlyList<RegistrationDto>> RegistrationsAsync(HttpClient client, Guid season) =>
        (await api.ReadAsync<SeasonDto>(await client.GetAsync($"/api/seasons/{season}", Ct))).Divisions.Single().Registrations;

    private async Task DrawAsync(HttpClient client, Guid season)
    {
        var draw = await api.ReadAsync<DrawSummaryDto>(await client.PostAsJsonAsync($"/api/seasons/{season}/draws",
            new PrepareDrawInput(await DivisionAsync(client, season), false), ApiWithDatabase.Json, Ct));
        (await client.PostAsync($"/api/draws/{draw.Id}/confirm", null, Ct)).EnsureSuccessStatusCode();
    }

    /// <summary>Registers, freezes, draws and plays a single-round league where an earlier player always beats a later one, then closes it.</summary>
    private async Task PlayAndCloseAsync(HttpClient client, Guid season, IReadOnlyList<Guid> players)
    {
        var ps5 = await Ps5Async(client);
        var division = await DivisionAsync(client, season);
        (await client.PutAsJsonAsync($"/api/seasons/{season}/divisions/{division}/registrations",
            players.Select(p => new RegistrationDto(p, ps5, null)).ToList(), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/seasons/{season}/open-registration", null, Ct)).EnsureSuccessStatusCode();
        var frozen = await client.PostAsync($"/api/seasons/{season}/freeze", null, Ct);
        frozen.IsSuccessStatusCode.ShouldBeTrue(await frozen.Content.ReadAsStringAsync(Ct));
        await DrawAsync(client, season);
        (await client.PostAsync($"/api/seasons/{season}/divisions/{division}/fixtures", null, Ct)).EnsureSuccessStatusCode();
        var matches = await api.ReadAsync<List<MatchDto>>(await client.GetAsync($"/api/seasons/{season}/matches", Ct));
        foreach (var m in matches)
        {
            var homeStronger = players.ToList().IndexOf(m.Home.ParticipantId) < players.ToList().IndexOf(m.Away.ParticipantId);
            (await client.PostAsJsonAsync($"/api/matches/{m.Id}/confirm", new ScoreInput(homeStronger ? 1 : 0, homeStronger ? 0 : 1, null, null, null), ApiWithDatabase.Json, Ct))
                .EnsureSuccessStatusCode();
        }

        var proposal = await api.ReadAsync<ClosingProposalDto>(await client.GetAsync($"/api/seasons/{season}/closing", Ct));
        var podium = proposal.Divisions.Single();
        var closed = await client.PostAsJsonAsync($"/api/seasons/{season}/close",
            new CloseSeasonInput([new DivisionPodiumInput(division, podium.ChampionId!.Value, podium.RunnerUpId, podium.ThirdId, null)]), ApiWithDatabase.Json, Ct);
        closed.IsSuccessStatusCode.ShouldBeTrue(await closed.Content.ReadAsStringAsync(Ct));
    }
}
