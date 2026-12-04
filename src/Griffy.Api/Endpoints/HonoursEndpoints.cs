using System.Text;
using Griffy.Application.Common;
using Griffy.Application.Honours;
using Griffy.Application.Publishing;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Api.Endpoints;

public static class HonoursEndpoints
{
    public static void MapHonoursEndpoints(this IEndpointRouteBuilder app)
    {
        // Season closing (DP-22 decision): proposal, confirmation and audited reopening.
        app.MapGet("/api/seasons/{id:guid}/closing", (Guid id, ClosingService s, CancellationToken ct) => s.ProposalAsync(id, ct));
        app.MapPost("/api/seasons/{id:guid}/close", async (Guid id, CloseSeasonInput input, ClosingService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CloseAsync(id, input, ct)));
        app.MapPost("/api/seasons/{id:guid}/reopen", async (Guid id, ReopenSeasonInput input, ClosingService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ReopenAsync(id, input, ct)));

        // Hall of Fame and rivalries: same builders as the public files (demo included, flagged in the admin), plus names.
        app.MapGet("/api/hall-of-fame", async (IAppDbContext db, TimeProvider clock, CancellationToken ct) =>
            new { Data = await PublicHonoursBuilder.BuildHallOfFameAsync(db, clock.GetUtcNow(), ct, includeDemo: true), Names = await NamesAsync(db, ct), People = await PeopleIndex.BuildAsync(db, includeDemo: true, ct) });
        app.MapGet("/api/rivalries", async (IAppDbContext db, TimeProvider clock, CancellationToken ct) =>
            new { Data = await PublicHonoursBuilder.BuildRivalriesAsync(db, clock.GetUtcNow(), ct, includeDemo: true), Names = await NamesAsync(db, ct), People = await PeopleIndex.BuildAsync(db, includeDemo: true, ct) });

        app.MapGet("/api/settings", (HonoursService s, CancellationToken ct) => s.SettingsAsync(ct));
        app.MapGet("/api/settings/flagged-terms", (HonoursService s, CancellationToken ct) => s.FlaggedTermsAsync(ct));
        app.MapPut("/api/settings/flagged-terms", (FlaggedTermsDto input, HonoursService s, CancellationToken ct) => s.UpdateFlaggedTermsAsync(input, ct));
        app.MapPut("/api/settings", async (SettingsDto input, HonoursService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateSettingsAsync(input, ct)));

        var import = app.MapGroup("/api/historical-import");
        import.MapGet("/template", () => Results.File(
            Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(HonoursService.HistoricalTemplate)).ToArray(),
            "text/csv; charset=utf-8",
            "titulos-historicos-modelo.csv"));
        import.MapPost("/preview", (HistoricalImportRequest request, HonoursService s, CancellationToken ct) => s.PreviewHistoricalAsync(request, ct));
        import.MapPost("/commit", async (HistoricalImportRequest request, HonoursService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CommitHistoricalAsync(request, ct)));
    }

    private static async Task<Dictionary<Guid, string>> NamesAsync(IAppDbContext db, CancellationToken ct) =>
        await Competitors.AllNamesAsync(db, includeDemo: true, ct);
}
