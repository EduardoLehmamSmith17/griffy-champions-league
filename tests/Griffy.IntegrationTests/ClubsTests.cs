using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Draws;
using Griffy.Application.Matches;
using Griffy.Application.Participants;
using Griffy.Application.Teams;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Griffy.Domain.Participants;
using Griffy.Domain.Teams;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>MVP 2, M3/M4: a complete Clubs short tournament with squads, grid, pending walkover and calendars.</summary>
public sealed class ClubsTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly ClubsRules Rules = new(MinOnField: 2, MinRoster: 2, MaxRoster: 3, GoalkeeperRequired: true, TransferWindowStart: null, TransferWindowEnd: null);

    [Fact]
    public async Task Clubs_short_tournament_runs_from_squads_to_published_calendars()
    {
        var client = api.Client();
        var platforms = await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct));
        var ps5 = platforms.Single(p => p.Code == "PS5").Id;
        var versions = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));
        var fc27 = versions.Single(v => v.ShortName == "FC 27").Id;

        var teams = new List<TeamDto>();
        for (var i = 1; i <= 4; i++)
        {
            teams.Add(await api.ReadAsync<TeamDto>(await client.PostAsJsonAsync("/api/teams",
                new TeamInput($"Clubs Time {i}", $"CT{i}", "#C9A45C", null, ps5, false), ApiWithDatabase.Json, Ct)));
        }

        (await client.PostAsJsonAsync("/api/teams", new TeamInput("Clubs Time 1", "DUP", "#C9A45C", null, ps5, false), ApiWithDatabase.Json, Ct))
            .IsSuccessStatusCode.ShouldBeFalse(); // unique name
        using (var crest = CatalogAndParticipantsTests.Form(CatalogAndParticipantsTests.Png(), "escudo.png"))
        {
            (await api.ReadAsync<TeamDto>(await client.PostAsync($"/api/teams/{teams[0].Id}/crest", crest, Ct))).CrestPath.ShouldStartWith("images/crests/");
        }

        var players = new List<ParticipantDto>();
        for (var i = 1; i <= 9; i++)
        {
            players.Add(await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
                new ParticipantInput($"Clubs Jogador {i}", null, ParticipantStatus.Active, null, false, [ps5], []), ApiWithDatabase.Json, Ct)));
        }

        var schedule = new ScheduleSettings(ToleranceMinutes: 10);
        var created = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput("Copa Clubs", "Tiro curto 1", fc27, null, null, null, false, null, null, Modality: Modality.Clubs,
                EventType: EventType.ShortTournament, Schedule: schedule, ClubsRules: Rules),
            ApiWithDatabase.Json, Ct));
        created.EventType.ShouldBe(EventType.ShortTournament);
        created.Schedule!.ToleranceMinutes.ShouldBe(10);
        var division = created.Divisions.Single();
        var league = division.Config with { Format = CompetitionFormat.League, HomeAndAway = false, FirstStagePolicy = PlatformPolicy.CompatiblePlatforms };
        var season = await api.ReadAsync<SeasonDto>(await client.PutAsJsonAsync($"/api/seasons/{created.Id}",
            new SeasonInput("Copa Clubs", "Tiro curto 1", fc27, null, null, null, false, null, [new DivisionInput(division.Id, division.Name, league)],
                Modality: Modality.Clubs, EventType: EventType.ShortTournament, Schedule: schedule, ClubsRules: Rules),
            ApiWithDatabase.Json, Ct));

        // Teams compete, not players: a participant id is not a team.
        var url = $"/api/seasons/{season.Id}/divisions/{division.Id}/registrations";
        (await client.PutAsJsonAsync(url, new[] { new RegistrationDto(players[0].Id, ps5, null), new RegistrationDto(teams[0].Id, ps5, null) }, ApiWithDatabase.Json, Ct))
            .IsSuccessStatusCode.ShouldBeFalse();
        (await client.PutAsJsonAsync(url, teams.Select(t => new RegistrationDto(t.Id, ps5, null)).ToList(), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        // Squads: 2 players each (goalkeeper + forward); a player in two teams is rejected.
        var roster = $"/api/seasons/{season.Id}/roster";
        for (var t = 0; t < 4; t++)
        {
            await api.ReadAsync<List<RosterEntryDto>>(await client.PostAsJsonAsync($"{roster}/{teams[t].Id}", new RosterAddInput(players[t * 2].Id, PlayerPosition.Goalkeeper), ApiWithDatabase.Json, Ct));
            await api.ReadAsync<List<RosterEntryDto>>(await client.PostAsJsonAsync($"{roster}/{teams[t].Id}", new RosterAddInput(players[(t * 2) + 1].Id, PlayerPosition.Forward), ApiWithDatabase.Json, Ct));
        }

        (await client.PostAsJsonAsync($"{roster}/{teams[1].Id}", new RosterAddInput(players[0].Id, PlayerPosition.Forward), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var preview = await api.ReadAsync<SeasonPreviewDto>(await client.GetAsync($"/api/seasons/{season.Id}/preview", Ct));
        preview.CanFreeze.ShouldBeFalse();
        preview.Divisions.Single().Issues.Count(i => i.EndsWith("escolha o capitão.", StringComparison.Ordinal)).ShouldBe(4);

        var entries = await api.ReadAsync<List<RosterEntryDto>>(await client.GetAsync(roster, Ct));
        foreach (var keeper in entries.Where(e => e.Position == PlayerPosition.Goalkeeper))
        {
            await api.ReadAsync<List<RosterEntryDto>>(await client.PutAsJsonAsync($"{roster}/entries/{keeper.Id}", new RosterUpdateInput(PlayerPosition.Goalkeeper, RosterRole.Captain), ApiWithDatabase.Json, Ct));
        }

        (await api.ReadAsync<SeasonPreviewDto>(await client.GetAsync($"/api/seasons/{season.Id}/preview", Ct))).CanFreeze.ShouldBeTrue();
        await api.ReadAsync<SeasonDto>(await client.PostAsync($"/api/seasons/{season.Id}/freeze", null, Ct));

        var draw = await api.ReadAsync<DrawSummaryDto>(await client.PostAsJsonAsync($"/api/seasons/{season.Id}/draws", new PrepareDrawInput(division.Id, false), ApiWithDatabase.Json, Ct));
        var presentation = await api.ReadAsync<DrawPresentationDto>(await client.GetAsync($"/api/draws/{draw.Id}/presentation", Ct));
        presentation.Entrants.Single(e => e.Id == teams[0].Id).Team.ShouldBe("Clubs Jogador 1"); // the captain is shown with the team
        await api.ReadAsync<DrawSummaryDto>(await client.PostAsync($"/api/draws/{draw.Id}/confirm", null, Ct));
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/fixtures", null, Ct));
        matches.Count.ShouldBe(6);
        matches.SelectMany(m => new[] { m.Home, m.Away }).First(s => s.ParticipantId == teams[0].Id).Name.ShouldBe("Clubs Time 1");

        // Grid: 2 matches at a time from 14:00 tomorrow, 20 min each + 10 min between slots.
        var tomorrow = LeagueTime.ToLocal(DateTimeOffset.UtcNow).Date.AddDays(1);
        var gridUrl = $"/api/seasons/{season.Id}/schedule/grid";
        var grid = await api.ReadAsync<GridPlanDto>(await client.PostAsJsonAsync(gridUrl, new GridInput(tomorrow.AddHours(14), 10, 2, tomorrow.AddHours(16), false), ApiWithDatabase.Json, Ct));
        grid.Fits.ShouldBeTrue();
        grid.Applied.ShouldBeFalse();
        grid.Slots.Count.ShouldBe(3);
        (await client.PostAsJsonAsync(gridUrl, new GridInput(tomorrow.AddHours(14), 10, 1, tomorrow.AddHours(15), true), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // does not fit, nothing applied
        (await client.PostAsJsonAsync(gridUrl, new GridInput(tomorrow.AddHours(14), 11, 2, null, false), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // above the 10 min maximum
        (await api.ReadAsync<GridPlanDto>(await client.PostAsJsonAsync(gridUrl, new GridInput(tomorrow.AddHours(14), 10, 2, tomorrow.AddHours(16), true), ApiWithDatabase.Json, Ct)))
            .Applied.ShouldBeTrue();
        matches = await api.ReadAsync<List<MatchDto>>(await client.GetAsync($"/api/seasons/{season.Id}/matches", Ct));
        matches.ShouldAllBe(m => m.ScheduledAt != null && !m.WalkoverPending);

        // A signing before the event start (the short tournament deadline) can play every match; limits are checked
        // at each deadline in the domain tests.
        var late = await api.ReadAsync<List<RosterEntryDto>>(await client.PostAsJsonAsync($"{roster}/{teams[0].Id}", new RosterAddInput(players[8].Id, PlayerPosition.Midfielder), ApiWithDatabase.Json, Ct));
        late.Count(e => e.TeamId == teams[0].Id && e.LeftAt == null).ShouldBe(3);
        var eligibility = await api.ReadAsync<List<MatchEligibilityDto>>(await client.GetAsync($"{roster}/eligibility", Ct));
        eligibility.Where(e => e.TeamId == teams[0].Id).ShouldAllBe(e => e.Eligible.Contains(players[8].Id) && e.NotEligible.Count == 0);
        (await client.PostAsJsonAsync($"{roster}/{teams[0].Id}", new RosterAddInput(players[2].Id, PlayerPosition.Defender), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // full squad (max 3) and already in another team

        // Pending walkover: a match moved to 30 min ago is past the 10 min tolerance; the organizer confirms it.
        var first = matches[0];
        var past = LeagueTime.ToLocal(DateTimeOffset.UtcNow.AddMinutes(-30));
        var moved = await api.ReadAsync<MatchDto>(await client.PutAsJsonAsync($"/api/matches/{first.Id}/schedule", new ScheduleInput(past), ApiWithDatabase.Json, Ct));
        moved.WalkoverPending.ShouldBeTrue();
        var wo = await api.ReadAsync<MatchDto>(await client.PostAsJsonAsync($"/api/matches/{first.Id}/pending-walkover", new PendingWalkoverInput(first.Home.ParticipantId), ApiWithDatabase.Json, Ct));
        wo.State.ShouldBe(MatchState.Walkover);
        wo.WalkoverPending.ShouldBeFalse();
        (await client.PostAsJsonAsync($"/api/matches/{matches[1].Id}/pending-walkover", new PendingWalkoverInput(matches[1].Home.ParticipantId), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // tomorrow: not pending

        foreach (var match in matches.Skip(1))
        {
            (await client.PostAsJsonAsync($"/api/matches/{match.Id}/confirm", new ScoreInput(1, 0, null, null, null), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        }

        var standings = await api.ReadAsync<List<StandingTableDto>>(await client.GetAsync($"/api/seasons/{season.Id}/standings", Ct));
        standings.Single().Rows.Sum(r => r.Played).ShouldBe(12);
        standings.Single().Rows.Select(r => r.ParticipantId).ShouldBe(teams.Select(t => t.Id), ignoreOrder: true);

        var history = await api.ReadAsync<List<TeamHistoryDto>>(await client.GetAsync($"/api/participants/{players[0].Id}/teams", Ct));
        history.Single().Team.ShouldBe("Clubs Time 1");
        history.Single().Role.ShouldBe(RosterRole.Captain);

        // Publication: teams.json with squads, calendars per championship, team and player; nothing private.
        using var teamsJson = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "teams.json"), Ct));
        var published = teamsJson.RootElement.GetProperty("teams").EnumerateArray().ToList();
        published.Count.ShouldBe(4);
        var one = published.Single(t => t.GetProperty("id").GetGuid() == teams[0].Id);
        one.GetProperty("shortName").GetString().ShouldBe("CT1");
        one.GetProperty("crestPath").GetString().ShouldStartWith("images/crests/");
        var squad = one.GetProperty("seasons")[0].GetProperty("roster").EnumerateArray().ToList();
        squad.Count.ShouldBe(3);
        squad[0].GetProperty("role").GetString().ShouldBe("Captain");

        var seasonIcs = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "calendar", $"season-{season.Id}.ics"), Ct);
        seasonIcs.Split("BEGIN:VEVENT").Length.ShouldBe(7);
        seasonIcs.ShouldContain("SUMMARY:Clubs Time");
        File.Exists(Path.Combine(api.PublishRoot, "calendar", $"team-{teams[1].Id}.ics")).ShouldBeTrue();
        var playerIcs = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "calendar", $"participant-{players[0].Id}.ics"), Ct);
        playerIcs.Split("BEGIN:VEVENT").Length.ShouldBe(4); // the 3 matches of Clubs Time 1

        var manifest = await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "manifest.json"), Ct);
        manifest.ShouldContain($"calendar:team:{teams[1].Id}");
        manifest.ShouldContain("\"teams\"");

        using var seasonsJson = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(api.PublishRoot, "seasons.json"), Ct));
        var publicSeason = seasonsJson.RootElement.GetProperty("seasons").EnumerateArray().Single(s => s.GetProperty("name").GetString() == "Copa Clubs");
        publicSeason.GetProperty("schedule").GetProperty("eventType").GetString().ShouldBe("ShortTournament");
        publicSeason.GetProperty("clubsRules").GetProperty("minRoster").GetInt32().ShouldBe(2);

        var regulation = await client.GetStringAsync($"/api/seasons/{season.Id}/regulation", Ct);
        regulation.ShouldContain("Tiro curto");
        regulation.ShouldContain("goleiro");
    }

    [Fact]
    public async Task Registering_a_team_copies_its_permanent_squad()
    {
        var client = api.Client();
        var platforms = await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct));
        var ps5 = platforms.Single(p => p.Code == "PS5").Id;
        var versions = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));
        var fc27 = versions.Single(v => v.ShortName == "FC 27").Id;
        var suffix = Guid.NewGuid().ToString("N")[..6];

        var teams = new List<TeamDto>();
        for (var i = 1; i <= 2; i++)
        {
            teams.Add(await api.ReadAsync<TeamDto>(await client.PostAsJsonAsync("/api/teams",
                new TeamInput($"Fixo {suffix} {i}", $"F{i}{suffix[..2]}".ToUpperInvariant(), null, null, ps5, false), ApiWithDatabase.Json, Ct)));
        }

        var players = new List<ParticipantDto>();
        for (var i = 1; i <= 3; i++)
        {
            players.Add(await api.ReadAsync<ParticipantDto>(await client.PostAsJsonAsync("/api/participants",
                new ParticipantInput($"Fixo {suffix} Jogador {i}", null, ParticipantStatus.Active, null, false, [ps5], []), ApiWithDatabase.Json, Ct)));
        }

        await api.ReadAsync<List<TeamMemberDto>>(await client.PutAsJsonAsync($"/api/participants/{players[0].Id}/pro-clubs", new ProClubsInput([teams[0].Id], PlayerPosition.Goalkeeper), ApiWithDatabase.Json, Ct));
        await api.ReadAsync<List<TeamMemberDto>>(await client.PutAsJsonAsync($"/api/participants/{players[1].Id}/pro-clubs", new ProClubsInput([teams[0].Id], PlayerPosition.Forward), ApiWithDatabase.Json, Ct));
        await api.ReadAsync<List<TeamMemberDto>>(await client.PutAsJsonAsync($"/api/participants/{players[2].Id}/pro-clubs", new ProClubsInput([teams[1].Id], PlayerPosition.Forward), ApiWithDatabase.Json, Ct));

        // DP-58: a player may belong to several teams; the list sent is the whole set (missing teams are left).
        var members = await api.ReadAsync<List<TeamMemberDto>>(await client.PutAsJsonAsync($"/api/participants/{players[2].Id}/pro-clubs", new ProClubsInput([teams[0].Id, teams[1].Id], PlayerPosition.Defender), ApiWithDatabase.Json, Ct));
        members.Where(m => m.ParticipantId == players[2].Id).Select(m => m.TeamId).ShouldBe([teams[0].Id, teams[1].Id], ignoreOrder: true);
        members = await api.ReadAsync<List<TeamMemberDto>>(await client.PutAsJsonAsync($"/api/participants/{players[2].Id}/pro-clubs", new ProClubsInput([teams[0].Id], PlayerPosition.Defender), ApiWithDatabase.Json, Ct));
        members.Where(m => m.ParticipantId == players[2].Id).Select(m => m.TeamId).ShouldBe([teams[0].Id]);
        members = await api.ReadAsync<List<TeamMemberDto>>(await client.PutAsJsonAsync($"/api/participants/{players[2].Id}/pro-clubs", new ProClubsInput([teams[1].Id], PlayerPosition.Forward), ApiWithDatabase.Json, Ct));

        var keeper = members.Single(m => m.ParticipantId == players[0].Id);
        await api.ReadAsync<List<TeamMemberDto>>(await client.PutAsJsonAsync($"/api/teams/{teams[0].Id}/members/{keeper.Id}", new RosterUpdateInput(PlayerPosition.Goalkeeper, RosterRole.Captain), ApiWithDatabase.Json, Ct));

        var season = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput($"Copa Fixo {suffix}", "1", fc27, null, null, null, false, null, null, Modality: Modality.Clubs, ClubsRules: Rules),
            ApiWithDatabase.Json, Ct));
        var division = season.Divisions.Single();
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{division.Id}/registrations",
            teams.Select(t => new RegistrationDto(t.Id, ps5, null)).ToList(), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();

        var roster = await api.ReadAsync<List<RosterEntryDto>>(await client.GetAsync($"/api/seasons/{season.Id}/roster", Ct));
        roster.Count(e => e.TeamId == teams[0].Id).ShouldBe(2);
        roster.Single(e => e.ParticipantId == players[0].Id).Role.ShouldBe(RosterRole.Captain);
        roster.Single(e => e.ParticipantId == players[2].Id).TeamId.ShouldBe(teams[1].Id);
    }
}
