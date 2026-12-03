using Griffy.Application.Common;
using Griffy.Application.Competitions;

namespace Griffy.Api.Endpoints;

public static class EventEndpoints
{
    public sealed record ArchiveInput(bool Archive);

    /// <summary>D20 events (ADR-008). Behind the "events" flag (ADR-010): switched off, the routes do not exist (404).</summary>
    public static void MapEventEndpoints(this IEndpointRouteBuilder app)
    {
        var events = app.MapGroup("/api/events").AddEndpointFilter(async (context, next) =>
            context.HttpContext.RequestServices.GetRequiredService<FeatureFlags>().IsEnabled(FeatureFlags.Events)
                ? await next(context)
                : Results.NotFound());

        events.MapGet("/", (EventService s, CancellationToken ct) => s.ListAsync(ct));
        events.MapGet("/{id:guid}", (Guid id, EventService s, CancellationToken ct) => s.GetAsync(id, ct));
        events.MapPost("/", async (EventInput input, EventService s, CancellationToken ct) =>
            Results.Json(await s.CreateAsync(input, ct), statusCode: StatusCodes.Status201Created));
        events.MapPut("/{id:guid}", async (Guid id, EventInput input, EventService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateAsync(id, input, ct)));
        events.MapPost("/{id:guid}/competitions", async (Guid id, AttachInput input, EventService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.AttachAsync(id, input, ct)));
        events.MapDelete("/{id:guid}/competitions/{seasonId:guid}", async (Guid id, Guid seasonId, EventService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.DetachAsync(id, seasonId, ct)));
        events.MapPost("/{id:guid}/parallels", async (Guid id, ParallelInput input, EventService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.AddParallelAsync(id, input, ct)));
        events.MapPost("/{id:guid}/archive", async (Guid id, ArchiveInput input, EventService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ArchiveAsync(id, input.Archive, ct)));
    }
}
