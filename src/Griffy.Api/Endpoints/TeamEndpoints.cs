using Griffy.Application.Teams;
using Griffy.Domain.Teams;

namespace Griffy.Api.Endpoints;

/// <summary>D14 Clubs teams and their squads per championship (organizer only, like every admin endpoint).</summary>
public static class TeamEndpoints
{
    public static void MapTeamEndpoints(this IEndpointRouteBuilder app)
    {
        var teams = app.MapGroup("/api/teams");
        teams.MapGet("/", (TeamService s, CancellationToken ct) => s.ListAsync(ct));
        teams.MapPost("/", async (TeamInput input, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CreateAsync(input, ct), StatusCodes.Status201Created));
        teams.MapPut("/{id:guid}", async (Guid id, TeamInput input, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateAsync(id, input, ct)));
        teams.MapPost("/{id:guid}/crest", async (Guid id, IFormFile? file, TeamService s, HttpContext http, CancellationToken ct) =>
        {
            await using var stream = CatalogEndpoints.RequireFile(file).OpenReadStream();
            return await Publication.AfterChangeAsync(http, await s.UploadCrestAsync(id, stream, ct));
        }).DisableAntiforgery().WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CatalogEndpoints.UploadLimit));
        teams.MapDelete("/{id:guid}/crest", async (Guid id, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.RemoveCrestAsync(id, ct)));
        teams.MapPost("/{id:guid}/archive", async (Guid id, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ArchiveAsync(id, true, ct)));
        teams.MapPost("/{id:guid}/restore", async (Guid id, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ArchiveAsync(id, false, ct)));

        app.MapGet("/api/participants/{id:guid}/teams", (Guid id, TeamService s, CancellationToken ct) => s.HistoryAsync(id, ct));

        // Permanent Pro Clubs squads (03/12/2026): the player is linked to the team in the register.
        app.MapGet("/api/team-members", (TeamService s, CancellationToken ct) => s.MembersAsync(ct));
        app.MapPut("/api/participants/{id:guid}/pro-clubs", async (Guid id, ProClubsInput input, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.AssignAsync(id, input, ct)));
        teams.MapPut("/{id:guid}/members/{memberId:guid}", async (Guid id, Guid memberId, RosterUpdateInput input, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateMemberAsync(id, memberId, input, ct)));

        var roster = app.MapGroup("/api/seasons/{seasonId:guid}/roster");
        roster.MapGet("/", (Guid seasonId, TeamService s, CancellationToken ct) => s.RosterAsync(seasonId, ct));
        roster.MapGet("/eligibility", (Guid seasonId, TeamService s, CancellationToken ct) => s.EligibilityAsync(seasonId, ct));
        roster.MapPost("/{teamId:guid}", async (Guid seasonId, Guid teamId, RosterAddInput input, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.AddAsync(seasonId, teamId, input, ct)));
        roster.MapPut("/entries/{entryId:guid}", async (Guid seasonId, Guid entryId, RosterUpdateInput input, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateEntryAsync(seasonId, entryId, input, ct)));
        roster.MapDelete("/entries/{entryId:guid}", async (Guid seasonId, Guid entryId, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.RemoveAsync(seasonId, entryId, ct)));

        // D17 match sheets and individual statistics (only in championships that turned them on).
        app.MapGet("/api/seasons/{seasonId:guid}/sheets", (Guid seasonId, IndividualStatsService s, CancellationToken ct) => s.SheetsAsync(seasonId, ct));
        app.MapPut("/api/matches/{matchId:guid}/sheet", async (Guid matchId, SheetInput input, IndividualStatsService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.SaveSheetAsync(matchId, input, ct)));
        app.MapDelete("/api/matches/{matchId:guid}/sheet", async (Guid matchId, IndividualStatsService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.DeleteSheetAsync(matchId, ct)));
        var individual = app.MapGroup("/api/seasons/{seasonId:guid}/individual-stats");
        individual.MapGet("/", (Guid seasonId, IndividualStatsService s, CancellationToken ct) => s.StatsAsync(seasonId, ct));
        individual.MapPut("/all-stars", async (Guid seasonId, AllStarInput input, IndividualStatsService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.SaveSelectionAsync(seasonId, input, ct)));
        individual.MapDelete("/all-stars", async (Guid seasonId, IndividualStatsService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ResetSelectionAsync(seasonId, ct)));
    }
}
