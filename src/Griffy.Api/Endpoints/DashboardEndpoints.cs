using Griffy.Application.Announcements;
using Griffy.Application.Common;
using Griffy.Application.Statistics;

namespace Griffy.Api.Endpoints;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", (StatsService s, CancellationToken ct) => s.DashboardAsync(ct));
        app.MapGet("/api/stats", (StatsService s, CancellationToken ct) => s.StatsAsync(ct));

        // E6 (DP-52): used by the zigzag distribution, so it follows the "events" flag (ADR-010).
        app.MapGet("/api/ratings/{modality}", async (Griffy.Domain.Competition.Modality modality, StatsService s, FeatureFlags flags, CancellationToken ct) =>
            !flags.IsEnabled(FeatureFlags.Events) ? Results.NotFound()
            : Enum.IsDefined(modality) ? Results.Ok(await s.RatingsAsync(modality, ct))
            : Results.Ok(Array.Empty<RatingDto>()));

        var announcements = app.MapGroup("/api/announcements");
        announcements.MapGet("/", (AnnouncementService s, CancellationToken ct) => s.ListAsync(ct));
        announcements.MapPost("/", async (AnnouncementInput input, AnnouncementService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CreateAsync(input, ct), StatusCodes.Status201Created));
        announcements.MapPut("/{id:guid}", async (Guid id, AnnouncementInput input, AnnouncementService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateAsync(id, input, ct)));
        announcements.MapPost("/{id:guid}/archive", async (Guid id, AnnouncementService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ArchiveAsync(id, true, ct)));
        announcements.MapPost("/{id:guid}/restore", async (Guid id, AnnouncementService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ArchiveAsync(id, false, ct)));
    }
}
