using Griffy.Application.Common;
using Griffy.Application.Honours;
using Griffy.Application.Regulations;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Api.Endpoints;

/// <summary>PROMPT 09: regulation, brand settings, audit log and backups (local admin only).</summary>
public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/seasons/{seasonId:guid}/regulation", (Guid seasonId, RegulationService s, CancellationToken ct) => s.GetAsync(seasonId, ct));
        app.MapPut("/api/seasons/{seasonId:guid}/regulation", async (Guid seasonId, RegulationInput input, RegulationService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.SaveAsync(seasonId, input, ct)));

        app.MapGet("/api/settings/brand", (HonoursService s, CancellationToken ct) => s.BrandAsync(ct));
        app.MapPut("/api/settings/brand", async (BrandDto input, HonoursService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateBrandAsync(input, ct)));
        app.MapPost("/api/settings/brand/logo", async (IFormFile? file, HonoursService s, HttpContext http, CancellationToken ct) =>
        {
            await using var stream = CatalogEndpoints.RequireFile(file).OpenReadStream();
            return await Publication.AfterChangeAsync(http, await s.UploadLogoAsync(stream, ct));
        }).DisableAntiforgery().WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CatalogEndpoints.UploadLimit));
        app.MapDelete("/api/settings/brand/logo", async (HonoursService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.RemoveLogoAsync(ct)));

        // Audit log: names only (entity, key, fields), newest first.
        app.MapGet("/api/audit", async (string? entity, int? take, IAppDbContext db, CancellationToken ct) =>
            await db.AuditEntries.AsNoTracking()
                .Where(a => entity == null || a.Entity == entity)
                .OrderByDescending(a => a.Id)
                .Take(Math.Clamp(take ?? 200, 1, 1000))
                .ToListAsync(ct));

        // Backups made by tools/backup.ps1 (pg_dump). Listing only: files never leave the machine through the API.
        app.MapGet("/api/backups", (IConfiguration configuration, IWebHostEnvironment env) =>
        {
            var directory = Path.GetFullPath(Path.Combine(env.ContentRootPath, configuration["Backups:Directory"] ?? "../../.data/backups"));
            if (!Directory.Exists(directory))
            {
                return Results.Ok(Array.Empty<object>());
            }

            var files = new DirectoryInfo(directory).GetFiles("griffy-*.dump")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Select(f => new { f.Name, Bytes = f.Length, CreatedAt = new DateTimeOffset(f.LastWriteTimeUtc, TimeSpan.Zero) })
                .ToList();
            return Results.Ok(files);
        });
    }
}
