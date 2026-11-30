using Griffy.Application.Arts;

namespace Griffy.Api.Endpoints;

public static class ArtEndpoints
{
    public static void MapArtEndpoints(this IEndpointRouteBuilder app)
    {
        // Arts (PROMPT 08): only confirmed data; PNG ready to post (1080×1080, 1080×1920) or link preview (1200×630).
        app.MapGet("/api/seasons/{seasonId:guid}/arts", (Guid seasonId, ArtService s, CancellationToken ct) => s.TargetsAsync(seasonId, ct));
        app.MapGet("/api/arts", async ([AsParameters] ArtQuery query, ArtService s, CancellationToken ct) =>
            Results.File(await s.RenderAsync(query.ToRequest(), ct), "image/png", $"griffy-{query.Kind.ToString().ToLowerInvariant()}.png"));

        // Share kit (PROMPT 10): deterministic caption for the same art, edited by the admin before sending.
        app.MapGet("/api/arts/share", ([AsParameters] ArtQuery query, ArtService s, CancellationToken ct) => s.ShareAsync(query.ToRequest(), ct));
    }
}

/// <summary>Query string of an art (all optional except kind and format, validated by the service).</summary>
public sealed record ArtQuery(ArtKind Kind, ArtFormat Format, Guid? SeasonId, Guid? DivisionId, string? Group, Guid? MatchId, Guid? PlayerA, Guid? PlayerB, Guid? DrawId, int? Round)
{
    public ArtRequest ToRequest() => new(Kind, Format, SeasonId, DivisionId, Group, MatchId, PlayerA, PlayerB, DrawId, Round);
}
