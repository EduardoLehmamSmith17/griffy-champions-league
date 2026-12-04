using Griffy.Application.Participants;

namespace Griffy.Api.Endpoints;

public static class ParticipantEndpoints
{
    public static void MapParticipantEndpoints(this IEndpointRouteBuilder app)
    {
        var participants = app.MapGroup("/api/participants");

        participants.MapGet("/", (ParticipantService s, CancellationToken ct) => s.ListAsync(ct));
        participants.MapGet("/{id:guid}", (Guid id, ParticipantService s, CancellationToken ct) => s.GetAsync(id, ct));

        // R6 (D21): possible duplicates and the audited unification (the record with history stays).
        // E8 (LGPD): export everything kept about a participant; removal on request anonymizes (results stay).
        participants.MapGet("/{id:guid}/export", (Guid id, Griffy.Application.Privacy.PrivacyService s, CancellationToken ct) => s.ExportAsync(id, ct));
        participants.MapPost("/{id:guid}/anonymize", async (Guid id, Griffy.Application.Privacy.PrivacyService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.AnonymizeAsync(id, ct)));
        participants.MapGet("/duplicates", (DuplicateService s, CancellationToken ct) => s.ListAsync(ct));
        participants.MapPost("/{id:guid}/merge", async (Guid id, MergeInput input, DuplicateService s, HttpContext http, CancellationToken ct) =>
        {
            await s.MergeAsync(id, input, ct);
            return await Publication.AfterChangeAsync(http, new { merged = true });
        });
        participants.MapPost("/", async (ParticipantInput input, ParticipantService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CreateAsync(input, ct), StatusCodes.Status201Created));
        participants.MapPut("/{id:guid}", async (Guid id, ParticipantInput input, ParticipantService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateAsync(id, input, ct)));
        participants.MapPost("/{id:guid}/photo", async (Guid id, IFormFile? file, ParticipantService s, HttpContext http, CancellationToken ct) =>
        {
            await using var stream = CatalogEndpoints.RequireFile(file).OpenReadStream();
            return await Publication.AfterChangeAsync(http, await s.UploadPhotoAsync(id, stream, ct));
        }).DisableAntiforgery().WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CatalogEndpoints.UploadLimit));
        participants.MapPost("/{id:guid}/archive", async (Guid id, ParticipantService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ArchiveAsync(id, true, ct)));
        participants.MapPost("/{id:guid}/restore", async (Guid id, ParticipantService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ArchiveAsync(id, false, ct)));
        participants.MapDelete("/{id:guid}/photo", async (Guid id, ParticipantService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.RemovePhotoAsync(id, ct)));

        // D13: Ultimate Team of the player, one per game version.
        app.MapGet("/api/ultimate-teams", (UltimateTeamService s, CancellationToken ct) => s.ListAsync(null, ct));
        var teams = participants.MapGroup("/{id:guid}/ultimate-teams/{versionId:guid}");
        teams.MapPut("/", async (Guid id, Guid versionId, UltimateTeamInput input, UltimateTeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.SaveAsync(id, versionId, input, ct)));
        teams.MapDelete("/", async (Guid id, Guid versionId, UltimateTeamService s, HttpContext http, CancellationToken ct) =>
        {
            await s.DeleteAsync(id, versionId, ct);
            return await Publication.AfterChangeAsync(http, new { deleted = true });
        });
        teams.MapPost("/crest", async (Guid id, Guid versionId, IFormFile? file, UltimateTeamService s, HttpContext http, CancellationToken ct) =>
        {
            await using var stream = CatalogEndpoints.RequireFile(file).OpenReadStream();
            return await Publication.AfterChangeAsync(http, await s.UploadCrestAsync(id, versionId, stream, ct));
        }).DisableAntiforgery().WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CatalogEndpoints.UploadLimit));
        teams.MapDelete("/crest", async (Guid id, Guid versionId, UltimateTeamService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.RemoveCrestAsync(id, versionId, ct)));
    }
}
