using Griffy.Application.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Api.Endpoints;

public static class MatchEndpoints
{
    public static void MapMatchEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/seasons/{seasonId:guid}/matches", (Guid seasonId, MatchService s, CancellationToken ct) => s.ListAsync(seasonId, ct));
        app.MapGet("/api/seasons/{seasonId:guid}/bracket", async (Guid seasonId, Griffy.Application.Common.IAppDbContext db, CancellationToken ct) =>
        {
            var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct)
                ?? throw new Griffy.Application.Common.NotFoundException("Campeonato não encontrado.");
            var matches = await db.Matches.AsNoTracking().Where(m => m.SeasonId == seasonId && m.Stage == Griffy.Domain.Matches.MatchStage.Knockout).ToListAsync(ct);
            return season.Divisions.OrderBy(d => d.Order)
                .Select(d => new { DivisionId = d.Id, Division = d.Name, Ties = Griffy.Application.Publishing.PublicSeasonsBuilder.Bracket(d, matches.Where(m => m.DivisionId == d.Id).ToList()) })
                .ToList();
        });
        app.MapGet("/api/seasons/{seasonId:guid}/standings", (Guid seasonId, MatchService s, CancellationToken ct) => s.StandingsAsync(seasonId, ct));
        app.MapPost("/api/seasons/{seasonId:guid}/divisions/{divisionId:guid}/fixtures",
            async (Guid seasonId, Guid divisionId, MatchService s, HttpContext http, CancellationToken ct) =>
                await Publication.AfterChangeAsync(http, await s.GenerateFixturesAsync(seasonId, divisionId, ct), StatusCodes.Status201Created));
        app.MapPost("/api/seasons/{seasonId:guid}/divisions/{divisionId:guid}/knockout",
            async (Guid seasonId, Guid divisionId, MatchService s, HttpContext http, CancellationToken ct) =>
                await Publication.AfterChangeAsync(http, await s.GenerateKnockoutAsync(seasonId, divisionId, ct), StatusCodes.Status201Created));

        // Every result change is a new immutable event, published automatically (corrections keep a public reason).
        var matches = app.MapGroup("/api/matches");
        matches.MapPost("/{id:guid}/confirm", async (Guid id, ScoreInput input, MatchService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ConfirmAsync(id, input, ct)));
        matches.MapPost("/{id:guid}/correct", async (Guid id, ScoreInput input, MatchService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CorrectAsync(id, input, ct)));
        matches.MapPost("/{id:guid}/walkover", async (Guid id, WalkoverInput input, MatchService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.WalkoverAsync(id, input, ct)));
        // Punishments (decided on 30/11/2026), always with a public reason.
        matches.MapPost("/{id:guid}/collusion", async (Guid id, CollusionInput input, MatchService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CollusionAsync(id, input, ct)));
        matches.MapPost("/{id:guid}/anti-game", async (Guid id, AntiGameInput input, MatchService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.AntiGameAsync(id, input, ct)));
        app.MapPost("/api/seasons/{seasonId:guid}/exclude", async (Guid seasonId, ExcludeInput input, MatchService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ExcludeAsync(seasonId, input, ct)));
        // D16 schedule: kick-off time, one-click pending walkover and the short tournament grid.
        matches.MapPut("/{id:guid}/schedule", async (Guid id, ScheduleInput input, MatchService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ScheduleAsync(id, input, ct)));
        matches.MapPost("/{id:guid}/pending-walkover", async (Guid id, PendingWalkoverInput input, MatchService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ConfirmPendingWalkoverAsync(id, input, ct)));
        app.MapPost("/api/seasons/{seasonId:guid}/schedule/grid", async (Guid seasonId, GridInput input, MatchService s, HttpContext http, CancellationToken ct) =>
        {
            var plan = await s.GridAsync(seasonId, input, ct);
            return plan.Applied ? await Publication.AfterChangeAsync(http, plan) : Results.Ok(plan);
        });
        matches.MapPost("/{id:guid}/void", async (Guid id, VoidInput input, MatchService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.VoidAsync(id, input, ct)));

        // Private evidence (DP-09): never published.
        matches.MapPost("/{id:guid}/evidence/photo", async (Guid id, IFormFile? file, MatchService s, CancellationToken ct) =>
        {
            await using var stream = CatalogEndpoints.RequireFile(file).OpenReadStream();
            return await s.AddPhotoAsync(id, stream, ct);
        }).DisableAntiforgery().WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CatalogEndpoints.UploadLimit));
        matches.MapPost("/{id:guid}/evidence/squad/{participantId:guid}", async (Guid id, Guid participantId, IFormFile? file, MatchService s, CancellationToken ct) =>
        {
            await using var stream = CatalogEndpoints.RequireFile(file).OpenReadStream();
            return await s.AddSquadPhotoAsync(id, participantId, stream, ct);
        }).DisableAntiforgery().WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CatalogEndpoints.UploadLimit));
        matches.MapPost("/{id:guid}/evidence/sheet", async (Guid id, IFormFile? file, MatchService s, CancellationToken ct) =>
        {
            await using var stream = CatalogEndpoints.RequireFile(file).OpenReadStream();
            return await s.AddSheetPhotoAsync(id, stream, ct);
        }).DisableAntiforgery().WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(CatalogEndpoints.UploadLimit));
        matches.MapPost("/{id:guid}/evidence/link", (Guid id, EvidenceLinkInput input, MatchService s, CancellationToken ct) => s.AddLinkAsync(id, input, ct));
        app.MapGet("/api/evidence/{evidenceId:guid}/image", async (Guid evidenceId, MatchService s, CancellationToken ct) =>
            Results.File(await s.EvidenceImageAsync(evidenceId, ct), "image/webp"));
    }
}
