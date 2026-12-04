using Griffy.Application.Publishing;
using Griffy.Infrastructure.Storage;

namespace Griffy.Api.Endpoints;

public static class SystemEndpoints
{
    public static void MapSystemEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        // The environment name lets the admin flag the MVP 2 staging profile; "publishing" tells it where uploaded images
        // are (Local folder served at /data, or R2), so a development API never shows production images (never a secret).
        // ADR-010: the admin shows a new feature only when its flag is on (the same values go to the public manifest).
        api.MapGet("/health", (IHostEnvironment environment, IConfiguration configuration, Griffy.Application.Common.FeatureFlags features) => Results.Ok(new
        {
            status = "ok",
            environment = environment.EnvironmentName,
            publishing = string.Equals(configuration[$"{PublishingOptions.SectionName}:Provider"], "R2", StringComparison.OrdinalIgnoreCase) ? "R2" : "Local",
            features = features.Snapshot(),
        }));

        api.MapPost("/publication/manifest", async (ManifestPublisher publisher, CancellationToken cancellationToken) =>
        {
            var manifest = await publisher.PublishAsync(cancellationToken);
            return Results.Ok(new { publishedAt = manifest.GeneratedAt });
        });

        // E7: free-tier limits and the performance budget, with an alert at 70 % of any of them.
        api.MapGet("/usage", (Griffy.Application.Usage.UsageService usage, CancellationToken ct) => usage.ReportAsync(ct));

        // Background publication state (pending, ok, failed), polled by the admin after a save.
        api.MapGet("/publication/status", (PublicationScheduler queue) => queue.Status());
    }
}
