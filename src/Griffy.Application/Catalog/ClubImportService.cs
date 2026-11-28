using Griffy.Application.Common;
using Griffy.Domain.Catalog;
using Griffy.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Catalog;

public sealed record ClubImportRequest(Guid GameVersionId, string Csv, string Source, DateOnly CollectedAt);

public sealed record ClubImportRowResult(
    int Line,
    string Name,
    string? Country,
    string? League,
    int StarsTenths,
    string Action,
    IReadOnlyList<string> Errors);

public sealed record ClubImportResult(
    bool Applied,
    int Created,
    int Updated,
    IReadOnlyList<string> FileErrors,
    IReadOnlyList<ClubImportRowResult> Rows)
{
    public bool HasErrors => FileErrors.Count > 0 || Rows.Any(r => r.Errors.Count > 0);
}

/// <summary>
/// Two-step import: preview shows every row with its action and errors; commit applies all rows in one
/// transaction only when there is no error at all (all or nothing).
/// </summary>
public sealed class ClubImportService(IAppDbContext db)
{
    public Task<ClubImportResult> PreviewAsync(ClubImportRequest request, CancellationToken ct) => RunAsync(request, apply: false, ct);

    public Task<ClubImportResult> CommitAsync(ClubImportRequest request, CancellationToken ct) => RunAsync(request, apply: true, ct);

    private async Task<ClubImportResult> RunAsync(ClubImportRequest request, bool apply, CancellationToken ct)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(request.Csv) > ClubCsv.MaxBytes)
        {
            throw new DomainValidationException("csv", "Arquivo muito grande (máximo de 1 MB).");
        }

        var v = new Validator();
        var source = v.Text(request.Source, "source", "Fonte", 1, 200);
        v.Require(request.CollectedAt.Year is >= 2000 and <= 2100, "collectedAt", "Data da coleta inválida.");
        v.ThrowIfInvalid();

        if (!await db.GameVersions.AnyAsync(g => g.Id == request.GameVersionId, ct))
        {
            throw new NotFoundException("Versão do jogo não encontrada.");
        }

        var parsed = ClubCsv.Parse(request.Csv);
        var existingClubs = await db.Clubs.ToListAsync(ct);
        var editions = await db.ClubEditions.Where(e => e.GameVersionId == request.GameVersionId).ToListAsync(ct);
        var seenInFile = new HashSet<(string, string)>();
        var results = new List<ClubImportRowResult>();
        var created = 0;
        var updated = 0;

        foreach (var row in parsed.Rows)
        {
            var errors = new List<string>(row.Errors);
            var key = (row.Name.Trim().ToUpperInvariant(), (row.Country ?? string.Empty).Trim().ToUpperInvariant());
            if (!seenInFile.Add(key))
            {
                errors.Add("Clube repetido no arquivo.");
            }

            var club = existingClubs.FirstOrDefault(c =>
                string.Equals(c.Name, row.Name.Trim(), StringComparison.OrdinalIgnoreCase)
                && string.Equals(c.Country ?? string.Empty, row.Country?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase));
            var data = new ClubData(row.Name, row.ShortName, row.Country, row.League, row.Type, row.PrimaryColor, row.SecondaryColor);
            var editionData = new ClubEditionData(row.StarsTenths, row.Attack, row.Midfield, row.Defence, row.Overall, source, request.CollectedAt);

            // Validate through the domain so CSV and manual entry follow exactly the same rules.
            try
            {
                if (club is null)
                {
                    club = Club.Create(data);
                    if (apply)
                    {
                        db.Clubs.Add(club);
                    }
                }
                else if (apply)
                {
                    club.Update(data, isActive: true);
                }
                else
                {
                    Club.Create(data);
                }

                var edition = editions.FirstOrDefault(e => e.ClubId == club.Id);
                if (edition is null)
                {
                    var newEdition = ClubEdition.Create(club.Id, request.GameVersionId, editionData);
                    if (apply)
                    {
                        db.ClubEditions.Add(newEdition);
                    }
                }
                else if (apply)
                {
                    edition.Update(editionData);
                }
                else
                {
                    ClubEdition.Create(club.Id, request.GameVersionId, editionData);
                }

                var action = edition is null && !existingClubs.Contains(club) ? "create" : "update";
                if (errors.Count == 0)
                {
                    if (action == "create")
                    {
                        created++;
                    }
                    else
                    {
                        updated++;
                    }
                }

                results.Add(new ClubImportRowResult(row.Line, row.Name, row.Country, row.League, row.StarsTenths, action, errors));
            }
            catch (DomainValidationException ex)
            {
                errors.AddRange(ex.Errors.SelectMany(e => e.Value));
                results.Add(new ClubImportRowResult(row.Line, row.Name, row.Country, row.League, row.StarsTenths, "error", errors));
            }
        }

        var result = new ClubImportResult(false, created, updated, parsed.FileErrors, results);
        if (!apply || result.HasErrors)
        {
            return result;
        }

        if (results.Count == 0)
        {
            throw new DomainValidationException("csv", "Nenhuma linha para importar.");
        }

        await db.SaveChangesAsync(ct);
        return result with { Applied = true };
    }
}
