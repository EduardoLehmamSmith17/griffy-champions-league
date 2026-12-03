using Griffy.Application.Publishing;

namespace Griffy.Api.Endpoints;

public static class SystemEndpoints
{
    public static void MapSystemEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        // The environment name lets the admin flag the MVP 2 staging profile (never a secret).
        api.MapGet("/health", (IHostEnvironment environment) => Results.Ok(new { status = "ok", environment = environment.EnvironmentName }));

        api.MapPost("/publication/manifest", async (ManifestPublisher publisher, CancellationToken cancellationToken) =>
        {
            var manifest = await publisher.PublishAsync(cancellationToken);
            return Results.Ok(new { publishedAt = manifest.GeneratedAt });
        });

        // Background publication state (pending, ok, failed), polled by the admin after a save.
        api.MapGet("/publication/status", (PublicationScheduler queue) => queue.Status());
    }
}
