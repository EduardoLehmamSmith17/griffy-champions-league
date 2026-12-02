using Griffy.Application.Publishing;

namespace Griffy.Api.Endpoints;

public static class SystemEndpoints
{
    public static void MapSystemEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/health", () => Results.Ok(new { status = "ok" }));

        api.MapPost("/publication/manifest", async (ManifestPublisher publisher, CancellationToken cancellationToken) =>
        {
            var manifest = await publisher.PublishAsync(cancellationToken);
            return Results.Ok(new { publishedAt = manifest.GeneratedAt });
        });

        // Background publication state (pending, ok, failed), polled by the admin after a save.
        api.MapGet("/publication/status", (PublicationScheduler queue) => queue.Status());
    }
}
