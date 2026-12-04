using Griffy.Application.Common;
using Griffy.Application.Competitions;
using Griffy.Domain.Competition;

namespace Griffy.Api.Endpoints;

public static class EventEndpoints
{
    public sealed record ArchiveInput(bool Archive);

    public sealed record ReasonInput(string Reason);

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

        // E3: verifiable distribution between parallels; commitment and result go to the public transparency page.
        events.MapGet("/{id:guid}/distributions", (Guid id, DistributionService s, CancellationToken ct) => s.ListAsync(id, ct));
        events.MapPost("/{id:guid}/distributions", async (Guid id, DistributionInput input, DistributionService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.PrepareAsync(id, input, ct)));
        events.MapPost("/{id:guid}/distributions/{distributionId:guid}/confirm", async (Guid id, Guid distributionId, DistributionService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ConfirmAsync(id, distributionId, ct)));
        events.MapPost("/{id:guid}/distributions/{distributionId:guid}/cancel", async (Guid id, Guid distributionId, ReasonInput input, DistributionService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CancelAsync(id, distributionId, input.Reason, ct)));

        // E4: roles (parallel, series, final), the final and its slots, the club draw of the finalists and the next edition.
        events.MapPost("/{id:guid}/final", async (Guid id, ParallelInput input, EventService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.AddFinalAsync(id, input, ct)));
        events.MapPut("/{id:guid}/competitions/{seasonId:guid}/role", async (Guid id, Guid seasonId, RoleInput input, EventService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.SetRoleAsync(id, seasonId, input, ct)));
        events.MapPut("/{id:guid}/promotion", async (Guid id, PromotionInput input, EventService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.SetPromotionAsync(id, input, ct)));
        events.MapPost("/{id:guid}/next-edition", async (Guid id, NextEditionInput input, EventService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.NextEditionAsync(id, input, ct)));
        events.MapGet("/{id:guid}/final", (Guid id, FinalService s, CancellationToken ct) => s.GetAsync(id, ct));
        events.MapPut("/{id:guid}/final/rules", async (Guid id, QualificationRules input, FinalService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.SetRulesAsync(id, input, ct)));
        events.MapPost("/{id:guid}/final/sync", async (Guid id, FinalService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.SyncAsync(id, ct)));
        events.MapPost("/{id:guid}/final/decline", async (Guid id, DeclineInput input, FinalService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.DeclineAsync(id, input, ct)));
        events.MapPost("/{id:guid}/final/playoff", async (Guid id, PlayoffInput input, FinalService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.PlayoffAsync(id, input, ct)));
        events.MapPost("/{id:guid}/final/decisions/{decisionId:guid}/revoke", async (Guid id, Guid decisionId, FinalService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.RevokeAsync(id, decisionId, ct)));
        events.MapPost("/{id:guid}/final/club-draw", async (Guid id, FinalService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.PrepareClubDrawAsync(id, ct)));
        events.MapPost("/{id:guid}/final/club-draw/{drawId:guid}/confirm", async (Guid id, Guid drawId, FinalService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ConfirmClubDrawAsync(id, drawId, ct)));
        events.MapPost("/{id:guid}/final/club-draw/{drawId:guid}/cancel", async (Guid id, Guid drawId, ReasonInput input, FinalService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CancelClubDrawAsync(id, drawId, input.Reason, ct)));
    }
}
