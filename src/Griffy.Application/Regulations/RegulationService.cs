using Griffy.Application.Common;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Regulations;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Regulations;

public sealed record RegulationVersionDto(int Number, DateTimeOffset CreatedAt, DateTimeOffset? FrozenAt, string? PublicReason);

/// <summary>Editor view: the source text (with the engine placeholder), the rendered text and the version history.</summary>
public sealed record RegulationDto(
    Guid SeasonId,
    string Source,
    string Rendered,
    bool IsDefault,
    bool IsFrozen,
    bool CanEdit,
    IReadOnlyList<RegulationVersionDto> Versions);

public sealed record RegulationInput(string Markdown, string? PublicReason);

/// <summary>
/// Versioned regulation per championship (PROMPT 09): free edits while the season is open, frozen with the rules at
/// the end of registration, later changes as new public versions with a reason, never after the season finishes.
/// </summary>
public sealed class RegulationService(IAppDbContext db, TimeProvider clock)
{
    public async Task<RegulationDto> GetAsync(Guid seasonId, CancellationToken ct)
    {
        var season = await LoadSeasonAsync(seasonId, ct);
        var versions = await db.RegulationVersions.AsNoTracking().Where(v => v.SeasonId == seasonId).OrderBy(v => v.Number).ToListAsync(ct);
        var version = await db.GameVersions.AsNoTracking().Where(v => v.Id == season.GameVersionId).Select(v => v.Name).FirstAsync(ct);
        var current = versions.LastOrDefault();
        var source = current?.Markdown ?? RegulationText.DefaultTemplate(season);
        return new RegulationDto(
            seasonId,
            source,
            RegulationText.Render(source, season, version),
            current is null,
            current?.IsFrozen ?? false,
            CanEdit(season),
            versions.Select(v => new RegulationVersionDto(v.Number, v.CreatedAt, v.FrozenAt, v.PublicReason)).ToList());
    }

    public async Task<RegulationDto> SaveAsync(Guid seasonId, RegulationInput input, CancellationToken ct)
    {
        var season = await LoadSeasonAsync(seasonId, ct);
        if (!CanEdit(season))
        {
            throw new DomainValidationException("status", "Campeonato encerrado ou arquivado: o regulamento não muda mais.");
        }

        var latest = await db.RegulationVersions.Where(v => v.SeasonId == seasonId).OrderByDescending(v => v.Number).FirstOrDefaultAsync(ct);
        var now = clock.GetUtcNow();
        if (latest is null)
        {
            db.RegulationVersions.Add(RegulationVersion.Create(seasonId, 1, input.Markdown, null, season.IsFrozen, now));
        }
        else if (!latest.IsFrozen)
        {
            latest.Edit(input.Markdown);
        }
        else
        {
            // Rules already frozen: a new public version with the reason (audited, PRD §6).
            db.RegulationVersions.Add(RegulationVersion.Create(seasonId, latest.Number + 1, input.Markdown, input.PublicReason, frozen: true, now));
        }

        await db.SaveChangesAsync(ct);
        return await GetAsync(seasonId, ct);
    }

    /// <summary>Called when registrations close: the regulation is frozen with the engine rules (default text if never edited).</summary>
    public static async Task FreezeAsync(IAppDbContext db, Season season, DateTimeOffset now, CancellationToken ct)
    {
        var latest = await db.RegulationVersions.Where(v => v.SeasonId == season.Id).OrderByDescending(v => v.Number).FirstOrDefaultAsync(ct);
        if (latest is null)
        {
            db.RegulationVersions.Add(RegulationVersion.Create(season.Id, 1, RegulationText.DefaultTemplate(season), null, frozen: true, now));
        }
        else
        {
            latest.Freeze(now);
        }
    }

    private static bool CanEdit(Season season) =>
        season.ArchivedAt is null && season.Status is not (SeasonStatus.Finished or SeasonStatus.Archived);

    private async Task<Season> LoadSeasonAsync(Guid seasonId, CancellationToken ct) =>
        await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seasonId, ct) ?? throw new NotFoundException("Campeonato não encontrado.");
}
