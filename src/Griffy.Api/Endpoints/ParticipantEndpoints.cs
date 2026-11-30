using Griffy.Application.Participants;

namespace Griffy.Api.Endpoints;

public static class ParticipantEndpoints
{
    public static void MapParticipantEndpoints(this IEndpointRouteBuilder app)
    {
        var participants = app.MapGroup("/api/participants");

        participants.MapGet("/", (ParticipantService s, CancellationToken ct) => s.ListAsync(ct));
        participants.MapGet("/{id:guid}", (Guid id, ParticipantService s, CancellationToken ct) => s.GetAsync(id, ct));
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
    }
}
