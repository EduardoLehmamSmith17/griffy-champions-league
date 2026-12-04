using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Competitions;
using Griffy.Application.Inbox;
using Griffy.Application.Matches;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Inbox;
using Griffy.Domain.Matches;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>
/// MVP 2, M8 (D18, decisions of 03/12/2026): check-in inside the window applies by itself; results sent by both sides
/// apply when they agree and stay in the queue with the divergence badge otherwise.
/// </summary>
public sealed class PublicFlowsTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Check_in_window_divergence_and_agreeing_results_reach_the_standings()
    {
        var client = api.Client();
        var schedule = new ScheduleSettings(ToleranceMinutes: 10, CheckInMinutes: 60, CompetitorResults: true);
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Fluxo", schedule);
        var matches = await api.ReadAsync<List<MatchDto>>(await client.PostAsync(
            $"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/fixtures", null, Ct));
        var match = matches[0];
        var home = match.Home.ParticipantId;
        var away = match.Away.ParticipantId;
        var local = LeagueTime.ToLocal(DateTimeOffset.UtcNow.AddMinutes(30));
        var kickOffLocal = new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, DateTimeKind.Unspecified);
        var scheduled = await api.ReadAsync<MatchDto>(await client.PutAsJsonAsync($"/api/matches/{match.Id}/schedule", new ScheduleInput(kickOffLocal), ApiWithDatabase.Json, Ct));
        var kickOff = scheduled.ScheduledAt!.Value;

        // M9: the generated regulation explains the check-in window and the result rule of this championship.
        var regulation = await client.GetStringAsync($"/api/seasons/{season.Id}/regulation", Ct);
        regulation.ShouldContain("abre **60 min** antes");
        regulation.ShouldContain("Placares iguais dos dois lados valem na hora");

        // 1x1: competitor links only (captain links are Clubs-only).
        (await client.PostAsJsonAsync("/api/invites", new InviteInput(season.Id, home, InviteKind.Captain), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var homeInvite = await InviteAsync(client, season.Id, home);
        var awayInvite = await InviteAsync(client, season.Id, away);

        // Check-in: inside the window (applied by itself), repeated (kept once) and too early (refused).
        Submit(homeInvite, CheckIn(season.Id, home, match.Id), at: kickOff.AddMinutes(-30));
        Submit(homeInvite, CheckIn(season.Id, home, match.Id), at: kickOff.AddMinutes(-20));
        Submit(awayInvite, CheckIn(season.Id, away, match.Id), at: kickOff.AddMinutes(-61));
        (await Pull(client)).ShouldBe(new PullResultDto(0, 1, 0, 2));
        var withCheckIn = (await api.ReadAsync<List<MatchDto>>(await client.GetAsync($"/api/seasons/{season.Id}/matches", Ct))).Single(m => m.Id == match.Id);
        withCheckIn.CheckedIn.ShouldBe([home]);
        var automatic = await api.ReadAsync<List<InboxItemDto>>(await client.GetAsync("/api/inbox?status=Approved", Ct));
        automatic.Where(i => i.Kind == SubmissionKind.CheckIn).ShouldAllBe(i => i.Automatic);

        // Results: before kick-off is refused; divergent scores stay pending with the badge.
        Submit(homeInvite, Result(season.Id, home, match.Id, 2, 1), CatalogAndParticipantsTests.Png(), kickOff.AddMinutes(-5));
        var homeResult = Submit(homeInvite, Result(season.Id, home, match.Id, 2, 1), CatalogAndParticipantsTests.Png(), kickOff.AddMinutes(25));
        var awayWrong = Submit(awayInvite, Result(season.Id, away, match.Id, 3, 1), CatalogAndParticipantsTests.Png(), kickOff.AddMinutes(26));
        (await Pull(client)).ShouldBe(new PullResultDto(2, 1, 0, 0));
        var pending = await api.ReadAsync<List<InboxItemDto>>(await client.GetAsync("/api/inbox?status=Pending", Ct));
        pending.Where(i => i.Kind == SubmissionKind.MatchResult).Select(i => i.Id).ShouldBe([homeResult, awayWrong], ignoreOrder: true);
        pending.Where(i => i.Kind == SubmissionKind.MatchResult).ShouldAllBe(i => i.Agreement == ResultAgreement.Diverge);
        (await api.ReadAsync<List<MatchDto>>(await client.GetAsync($"/api/seasons/{season.Id}/matches", Ct))).Single(m => m.Id == match.Id)
            .State.ShouldBe(MatchState.Scheduled); // nothing official while they diverge

        // The away side fixes its score: the newer send replaces the old one and both agree, so it applies by itself.
        var awayFixed = Submit(awayInvite, Result(season.Id, away, match.Id, 2, 1), CatalogAndParticipantsTests.Png(), kickOff.AddMinutes(30));
        (await Pull(client)).ShouldBe(new PullResultDto(0, 0, 0, 2));
        var confirmed = (await api.ReadAsync<List<MatchDto>>(await client.GetAsync($"/api/seasons/{season.Id}/matches", Ct))).Single(m => m.Id == match.Id);
        confirmed.State.ShouldBe(MatchState.Confirmed);
        (confirmed.HomeGoals, confirmed.AwayGoals).ShouldBe((2, 1));
        confirmed.Evidence.Count.ShouldBe(2); // both prints kept as private evidence

        var tables = await api.ReadAsync<List<StandingTableDto>>(await client.GetAsync($"/api/seasons/{season.Id}/standings", Ct));
        var winner = tables.SelectMany(t => t.Rows).Single(r => r.ParticipantId == home);
        winner.Played.ShouldBe(1);
        winner.Wins.ShouldBe(1);

        var decided = await api.ReadAsync<List<InboxItemDto>>(await client.GetAsync("/api/inbox", Ct));
        decided.Single(i => i.Id == awayWrong).Status.ShouldBe(InboxStatus.Rejected);
        decided.Where(i => i.Id == homeResult || i.Id == awayFixed).ShouldAllBe(i => i.Status == InboxStatus.Approved && i.Automatic);

        // The senders see the decision through their link (receipts pushed to the Worker).
        api.Inbox.Reported.ShouldContain(r => r.Id == homeResult && r.Status == "approved");
        api.Inbox.Reported.ShouldContain(r => r.Id == awayWrong && r.Status == "rejected");

        // A late result for a finished match is refused on the next pull.
        Submit(awayInvite, Result(season.Id, away, match.Id, 0, 0), CatalogAndParticipantsTests.Png(), kickOff.AddMinutes(40));
        (await Pull(client)).ShouldBe(new PullResultDto(0, 1, 0, 0));
    }

    [Fact]
    public async Task Competitor_link_signs_the_same_kind_the_worker_registers()
    {
        // Regression (found with the local Worker): the token said "player" while the Worker registry said
        // "competitor", so every competitor link was refused with 401.
        var client = api.Client();
        var schedule = new ScheduleSettings(ToleranceMinutes: 10, CheckInMinutes: 60, CompetitorResults: true);
        var season = await Scenarios.SeasonInProgressAsync(api, client, "Assinatura", schedule);
        var competitor = season.Divisions.Single().Registrations[0].ParticipantId;
        var created = await api.ReadAsync<InviteCreatedDto>(await client.PostAsJsonAsync("/api/invites",
            new InviteInput(season.Id, competitor, InviteKind.Competitor), ApiWithDatabase.Json, Ct));
        var prefix = $"{ApiWithDatabase.SiteUrl}/convite#";
        created.Link[prefix.Length..].ShouldBe(InviteSigner.Sign("it1", ApiWithDatabase.InviteSecret, created.Invite.Id, "competitor",
            season.Id, competitor, created.Invite.ExpiresAt.ToUnixTimeSeconds()));
        api.Inbox.Registered.ShouldContain(r => r.Id == created.Invite.Id && r.Kind == "competitor");
    }

    private async Task<PullResultDto> Pull(HttpClient client) =>
        await api.ReadAsync<PullResultDto>(await client.PostAsync("/api/inbox/pull", null, Ct));

    private async Task<Guid> InviteAsync(HttpClient client, Guid season, Guid competitor) =>
        (await api.ReadAsync<InviteCreatedDto>(await client.PostAsJsonAsync("/api/invites",
            new InviteInput(season, competitor, InviteKind.Competitor), ApiWithDatabase.Json, Ct))).Invite.Id;

    private static Dictionary<string, object?> CheckIn(Guid season, Guid team, Guid match) => new()
    {
        ["kind"] = "CheckIn",
        ["seasonId"] = season,
        ["teamId"] = team,
        ["matchId"] = match,
    };

    private static Dictionary<string, object?> Result(Guid season, Guid team, Guid match, int home, int away) => new()
    {
        ["kind"] = "MatchResult",
        ["seasonId"] = season,
        ["teamId"] = team,
        ["matchId"] = match,
        ["homeGoals"] = home,
        ["awayGoals"] = away,
        ["shootoutWinnerId"] = null,
        ["sheet"] = null,
    };

    private Guid Submit(Guid invite, Dictionary<string, object?> payload, byte[]? image = null, DateTimeOffset? at = null)
    {
        var submission = new RemoteSubmission(Guid.CreateVersion7(), invite, (string)payload["kind"]!, JsonSerializer.Serialize(payload),
            image is not null, (at ?? DateTimeOffset.UtcNow).ToUnixTimeMilliseconds());
        api.Inbox.Queue.Add(submission);
        if (image is not null)
        {
            api.Inbox.Images[submission.Id] = image;
        }

        return submission.Id;
    }
}
