using System.Text.Json;
using Griffy.Application.Common;
using Griffy.Domain.Draw;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Publishing;

/// <summary>
/// Public transparency read model (transparency.json): every official draw with what was published before it
/// (inputs, inputs hash, commitment) and, after confirmation, the seed and the result, so anyone can verify it
/// in the browser. Cancelled draws stay listed with their public reason. Test draws are never published.
/// Contract: packages/contracts (transparency schema) and fixtures/transparency.example.json.
/// </summary>
public sealed record PublicTransparency(int SchemaVersion, DateTimeOffset GeneratedAt, IReadOnlyList<PublicDraw> Draws)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "transparency.json";
}

public sealed record PublicDraw(
    Guid Id,
    Guid SeasonId,
    string Season,
    string Division,
    string Status,
    string Algorithm,
    DateTimeOffset CreatedAt,
    string InputsCanonical,
    string InputsHash,
    string Commitment,
    DateTimeOffset? ConfirmedAt,
    string? Seed,
    JsonElement? Result,
    DateTimeOffset? CancelledAt,
    string? CancelReason);

public static class PublicTransparencyBuilder
{
    public static async Task<PublicTransparency> BuildAsync(IAppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var draws = await db.SeasonDraws.AsNoTracking().Where(d => !d.IsTest).OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
        var seasonIds = draws.Select(d => d.SeasonId).Distinct().ToList();
        var seasons = await db.Seasons.AsNoTracking().Where(s => seasonIds.Contains(s.Id) && !s.IsDemo).ToListAsync(ct);

        var list = new List<PublicDraw>();
        foreach (var draw in draws)
        {
            var season = seasons.FirstOrDefault(s => s.Id == draw.SeasonId);
            if (season is null)
            {
                continue;
            }

            // Superseded draws were confirmed before: seed and result stay public so they remain verifiable.
            var confirmed = draw.Status is DrawStatus.Confirmed or DrawStatus.Superseded;
            list.Add(new PublicDraw(
                draw.Id,
                season.Id,
                $"{season.Name} · {season.Edition}",
                season.Divisions.FirstOrDefault(d => d.Id == draw.DivisionId)?.Name ?? "?",
                draw.Status.ToString(),
                draw.Algorithm,
                draw.CreatedAt,
                draw.InputsCanonical,
                draw.InputsHash,
                draw.Commitment,
                draw.ConfirmedAt,
                confirmed ? draw.Seed : null,
                confirmed ? JsonElement.Parse(draw.ResultJsonText) : null,
                draw.CancelledAt,
                draw.CancelReason));
        }

        return new PublicTransparency(PublicTransparency.CurrentSchemaVersion, now, list);
    }
}
