using Griffy.Application.Common;
using Griffy.Application.Regulations;
using Griffy.Domain.Competition;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Public regulations (regulations.json, PROMPT 09): the current text of every published championship with the
/// engine parameters filled in, plus the public history of versions (number, date, reason). Markdown, sanitized by
/// the site before display (DOMPurify, closed list of tags). Contract: packages/contracts (regulations schema).
/// </summary>
public sealed record PublicRegulations(int SchemaVersion, DateTimeOffset GeneratedAt, IReadOnlyList<PublicRegulation> Regulations)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "regulations.json";
}

public sealed record PublicRegulation(Guid SeasonId, int Version, bool IsDefault, DateTimeOffset? FrozenAt, string Markdown, IReadOnlyList<PublicRegulationVersion> History);

public sealed record PublicRegulationVersion(int Number, DateTimeOffset CreatedAt, DateTimeOffset? FrozenAt, string? PublicReason);

public static class PublicRegulationsBuilder
{
    public static async Task<PublicRegulations> BuildAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var seasons = await db.Seasons.AsNoTracking()
            .Where(s => !s.IsDemo && s.ArchivedAt == null && s.Status != SeasonStatus.Draft)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
        var ids = seasons.Select(s => s.Id).ToList();
        var versions = await db.RegulationVersions.AsNoTracking().Where(v => ids.Contains(v.SeasonId)).OrderBy(v => v.Number).ToListAsync(ct);
        var gameVersions = await db.GameVersions.AsNoTracking().ToDictionaryAsync(v => v.Id, v => v.Name, ct);

        var list = seasons.Select(s =>
        {
            var history = versions.Where(v => v.SeasonId == s.Id).ToList();
            var current = history.LastOrDefault();
            var source = current?.Markdown ?? RegulationText.DefaultTemplate(s);
            return new PublicRegulation(
                s.Id,
                current?.Number ?? 0,
                current is null,
                current?.FrozenAt,
                RegulationText.Render(source, s, gameVersions.GetValueOrDefault(s.GameVersionId, "?")),
                history.Select(v => new PublicRegulationVersion(v.Number, v.CreatedAt, v.FrozenAt, v.PublicReason)).ToList());
        }).ToList();

        return new PublicRegulations(PublicRegulations.CurrentSchemaVersion, now, list);
    }
}
