using System.Text;
using Griffy.Application.Assets;
using Griffy.Application.Catalog;
using Griffy.Domain.Common;

namespace Griffy.Api.Endpoints;

public static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        var platforms = api.MapGroup("/platforms");
        platforms.MapGet("/", (CatalogService s, CancellationToken ct) => s.ListPlatformsAsync(ct));
        platforms.MapPost("/", async (PlatformInput input, CatalogService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CreatePlatformAsync(input, ct), StatusCodes.Status201Created));
        platforms.MapPut("/{id:guid}", async (Guid id, PlatformInput input, CatalogService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdatePlatformAsync(id, input, ct)));

        var versions = api.MapGroup("/game-versions");
        versions.MapGet("/", (CatalogService s, CancellationToken ct) => s.ListGameVersionsAsync(ct));
        // Every catalog change republishes: names, crests and stars show up on the site right away.
        versions.MapPost("/", async (GameVersionInput input, CatalogService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CreateGameVersionAsync(input, ct), StatusCodes.Status201Created));
        versions.MapPut("/{id:guid}", async (Guid id, GameVersionInput input, CatalogService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateGameVersionAsync(id, input, ct)));

        var clubs = api.MapGroup("/clubs");
        clubs.MapGet("/", (string? search, CatalogService s, CancellationToken ct) => s.ListClubsAsync(search, ct));
        clubs.MapGet("/{id:guid}", (Guid id, CatalogService s, CancellationToken ct) => s.GetClubAsync(id, ct));
        clubs.MapPost("/", async (ClubInput input, CatalogService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CreateClubAsync(input, ct), StatusCodes.Status201Created));
        clubs.MapPut("/{id:guid}", async (Guid id, ClubInput input, CatalogService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateClubAsync(id, input, ct)));
        clubs.MapPost("/{id:guid}/crest", async (Guid id, IFormFile? file, CatalogService s, HttpContext http, CancellationToken ct) =>
        {
            await using var stream = RequireFile(file).OpenReadStream();
            return await Publication.AfterChangeAsync(http, await s.UploadCrestAsync(id, stream, ct));
        }).DisableAntiforgery().WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(UploadLimit));
        clubs.MapDelete("/{id:guid}/crest", async (Guid id, CatalogService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.RemoveCrestAsync(id, ct)));
        clubs.MapPut("/{id:guid}/editions/{versionId:guid}", async (Guid id, Guid versionId, ClubEditionInput input, CatalogService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpsertEditionAsync(id, versionId, input, ct)));

        var import = api.MapGroup("/club-import");
        import.MapGet("/template", () => Results.File(
            Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(ClubCsv.Template)).ToArray(),
            "text/csv; charset=utf-8",
            "clubes-modelo.csv"));
        import.MapPost("/preview", (ClubImportRequest request, ClubImportService s, CancellationToken ct) => s.PreviewAsync(request, ct));
        import.MapPost("/commit", async (ClubImportRequest request, ClubImportService s, HttpContext http, CancellationToken ct) =>
        {
            var result = await s.CommitAsync(request, ct);
            return result.Applied ? await Publication.AfterChangeAsync(http, result) : Results.UnprocessableEntity(result);
        });
    }

    internal const long UploadLimit = ImageLimits.MaxUploadBytes + (64 * 1024);

    internal static IFormFile RequireFile(IFormFile? file) =>
        file is { Length: > 0 } ? file : throw new DomainValidationException("file", "Selecione um arquivo de imagem.");
}
