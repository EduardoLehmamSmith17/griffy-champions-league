using Griffy.Application.Teams;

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

        var roster = app.MapGroup("/api/seasons/{seasonId:guid}/roster");
        roster.MapGet("/", (Guid seasonId, TeamService s, CancellationToken ct) => s.RosterAsync(seasonId, ct));
        roster.MapGet("/eligibility", (Guid seasonId, TeamService s, CancellationToken ct) => s.EligibilityAsync(seasonId, ct));
        roster.MapPost("/{teamId:guid}", async (Guid seasonId, Guid teamId, RosterAddInput input, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.AddAsync(seasonId, teamId, input, ct)));
        roster.MapPut("/entries/{entryId:guid}", async (Guid seasonId, Guid entryId, RosterUpdateInput input, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateEntryAsync(seasonId, entryId, input, ct)));
        roster.MapDelete("/entries/{entryId:guid}", async (Guid seasonId, Guid entryId, TeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.RemoveAsync(seasonId, entryId, ct)));
    }
}
