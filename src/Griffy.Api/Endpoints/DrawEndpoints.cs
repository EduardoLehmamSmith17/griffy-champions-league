using Griffy.Application.Draws;

namespace Griffy.Api.Endpoints;

public static class DrawEndpoints
{
    public static void MapDrawEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/seasons/{seasonId:guid}/draws", (Guid seasonId, DrawService s, CancellationToken ct) => s.ListAsync(seasonId, ct));

        // Preparing an official draw publishes the inputs and the commitment (before the event).
        app.MapPost("/api/seasons/{seasonId:guid}/draws", async (Guid seasonId, PrepareDrawInput input, DrawService s, HttpContext http, CancellationToken ct) =>
        {
            var draw = await s.PrepareAsync(seasonId, input, ct);
            return draw.IsTest ? Results.Json(draw, statusCode: StatusCodes.Status201Created) : await Publication.AfterChangeAsync(http, draw, StatusCodes.Status201Created);
        });

        var draws = app.MapGroup("/api/draws");
        draws.MapGet("/{id:guid}/presentation", (Guid id, DrawService s, CancellationToken ct) => s.PresentationAsync(id, ct));

        // Confirming reveals the seed, publishes and applies the result; cancelling keeps the commitment public.
        draws.MapPost("/{id:guid}/confirm", async (Guid id, DrawService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ConfirmAsync(id, ct)));
        draws.MapPost("/{id:guid}/cancel", async (Guid id, CancelDrawInput input, DrawService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CancelAsync(id, input, ct)));

        // Organizer-only redraw before any result; the replaced draw stays in the public history with its reason.
        // DP-23: next stage of a knockout without groups (new verifiable draw).
        app.MapGet("/api/seasons/{seasonId:guid}/draws/stages-waiting", (Guid seasonId, DrawService s, CancellationToken ct) => s.StagesWaitingAsync(seasonId, ct));
        app.MapPost("/api/seasons/{seasonId:guid}/divisions/{divisionId:guid}/stage-draw",
            async (Guid seasonId, Guid divisionId, DrawService s, HttpContext http, CancellationToken ct) =>
                await Publication.AfterChangeAsync(http, await s.PrepareStageAsync(seasonId, divisionId, ct), StatusCodes.Status201Created));
        app.MapPost("/api/seasons/{seasonId:guid}/divisions/{divisionId:guid}/redraw",
            async (Guid seasonId, Guid divisionId, CancelDrawInput input, DrawService s, HttpContext http, CancellationToken ct) =>
                await Publication.AfterChangeAsync(http, await s.RedrawAsync(seasonId, divisionId, input, ct)));
        // DP-28: late entry or withdrawal until the first result (draws replaced publicly, season back to registration).
        app.MapPost("/api/seasons/{seasonId:guid}/reopen-registration",
            async (Guid seasonId, CancelDrawInput input, DrawService s, HttpContext http, CancellationToken ct) =>
                await Publication.AfterChangeAsync(http, await s.ReopenRegistrationAsync(seasonId, input, ct)));
    }
}
