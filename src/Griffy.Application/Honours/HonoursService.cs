using Griffy.Application.Common;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Honours;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Honours;

public sealed record SettingsDto(int RivalryMinimumMatches, int RankingMinimumMatches);

/// <summary>Brand. LogoPath is read-only here (the logo has its own upload endpoint).</summary>
public sealed record BrandDto(string LeagueName, string? Tagline, string? Instagram = null, string? LogoPath = null, string? ContactEmail = null);

/// <summary>E8: words flagged in names (warning only, decided on 03/12/2026).</summary>
public sealed record FlaggedTermsDto(IReadOnlyList<string> Terms);

public sealed record HistoricalImportRequest(string Csv, string Source);

public sealed record HistoricalRow(int Line, string Season, string Division, string GameVersion, CompetitionCategory Category, int Weight, IReadOnlyList<string> Podium, bool HadFinal, IReadOnlyList<string> Errors);

public sealed record HistoricalImportResult(bool Applied, int Titles, IReadOnlyList<string> FileErrors, IReadOnlyList<HistoricalRow> Rows);

/// <summary>Organizer settings (rankings and rivalries) and the import of championships played before the system.</summary>
public sealed class HonoursService(IAppDbContext db, TimeProvider clock, Griffy.Application.Assets.AssetService assets)
{
    public static readonly string[] HistoricalColumns = ["campeonato", "divisao", "versao", "categoria", "peso", "campeao", "vice", "terceiro", "final"];
    public const int MaxHistoricalRows = 500;

    public static string HistoricalTemplate =>
        string.Join(';', HistoricalColumns) + "\n" + "Griffy Champions League · Temporada 2024;Divisão 1;FC 24;principal;5;Fulano;Ciclano;Beltrano;sim\n";

    public async Task<SettingsDto> SettingsAsync(CancellationToken ct)
    {
        var s = await LoadSettingsAsync(ct);
        return new SettingsDto(s.RivalryMinimumMatches, s.RankingMinimumMatches);
    }

    public async Task<SettingsDto> UpdateSettingsAsync(SettingsDto input, CancellationToken ct)
    {
        var s = await LoadSettingsAsync(ct);
        s.Update(input.RivalryMinimumMatches, input.RankingMinimumMatches);
        await db.SaveChangesAsync(ct);
        return new SettingsDto(s.RivalryMinimumMatches, s.RankingMinimumMatches);
    }

    public async Task<BrandDto> BrandAsync(CancellationToken ct) => await ToDtoAsync(await LoadSettingsAsync(ct), ct);

    public async Task<BrandDto> UpdateBrandAsync(BrandDto input, CancellationToken ct)
    {
        var s = await LoadSettingsAsync(ct);
        s.UpdateBrand(input.LeagueName, input.Tagline, input.Instagram);
        s.UpdateContact(input.ContactEmail);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(s, ct);
    }

    /// <summary>League logo: same validation as every upload (PNG/JPEG/WebP by signature, re-encoded, no metadata).</summary>
    public async Task<BrandDto> UploadLogoAsync(Stream content, CancellationToken ct)
    {
        var asset = await assets.UploadAsync(content, Domain.Assets.AssetKind.LeagueLogo, ct);
        var s = await LoadSettingsAsync(ct);
        s.SetLogo(asset.Id);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(s, ct);
    }

    public async Task<BrandDto> RemoveLogoAsync(CancellationToken ct)
    {
        var s = await LoadSettingsAsync(ct);
        s.SetLogo(null);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(s, ct);
    }

    private async Task<BrandDto> ToDtoAsync(LeagueSettings s, CancellationToken ct) =>
        new(s.LeagueName, s.Tagline, s.Instagram, await LogoKeyAsync(db, s.LogoAssetId, ct), s.ContactEmail);

    public async Task<FlaggedTermsDto> FlaggedTermsAsync(CancellationToken ct) => new((await LoadSettingsAsync(ct)).FlaggedTerms);

    public async Task<FlaggedTermsDto> UpdateFlaggedTermsAsync(FlaggedTermsDto input, CancellationToken ct)
    {
        var s = await LoadSettingsAsync(ct);
        s.SetFlaggedTerms(input.Terms ?? []);
        await db.SaveChangesAsync(ct);
        return new FlaggedTermsDto(s.FlaggedTerms);
    }

    /// <summary>Storage key of the league logo (also its public path), or null.</summary>
    public static async Task<string?> LogoKeyAsync(IAppDbContext db, Guid? assetId, CancellationToken ct) =>
        assetId is { } id ? await db.Assets.AsNoTracking().Where(a => a.Id == id).Select(a => a.StorageKey).FirstOrDefaultAsync(ct) : null;

    private async Task<LeagueSettings> LoadSettingsAsync(CancellationToken ct)
    {
        var settings = await db.LeagueSettings.FirstOrDefaultAsync(s => s.Id == LeagueSettings.SingletonId, ct);
        if (settings is null)
        {
            settings = LeagueSettings.Default();
            db.LeagueSettings.Add(settings);
        }

        return settings;
    }

    public Task<HistoricalImportResult> PreviewHistoricalAsync(HistoricalImportRequest request, CancellationToken ct) => ImportAsync(request, apply: false, ct);

    public Task<HistoricalImportResult> CommitHistoricalAsync(HistoricalImportRequest request, CancellationToken ct) => ImportAsync(request, apply: true, ct);

    /// <summary>
    /// CSV: campeonato; divisao; versao; categoria (principal|copa); peso (1-5); campeao; vice; terceiro; final (sim|nao).
    /// Players are matched by display name; unknown names are reported, never created. Nothing is saved while any
    /// line has errors.
    /// </summary>
    private async Task<HistoricalImportResult> ImportAsync(HistoricalImportRequest request, bool apply, CancellationToken ct)
    {
        var v = new Validator();
        var source = v.Text(request.Source, "source", "Origem dos dados", 3, 200);
        v.ThrowIfInvalid();

        var lines = Csv.SplitRecords((request.Csv ?? string.Empty).TrimStart('﻿'));
        if (lines.Count == 0)
        {
            return new HistoricalImportResult(false, 0, ["Arquivo vazio."], []);
        }

        var delimiter = lines[0].Contains(';', StringComparison.Ordinal) ? ';' : ',';
        var header = Csv.ParseFields(lines[0], delimiter).Select(h => h.Trim().ToLowerInvariant()).ToList();
        var fileErrors = HistoricalColumns.Where(c => !header.Contains(c)).Select(c => $"Coluna obrigatória ausente: {c}.").ToList();
        if (lines.Count - 1 > MaxHistoricalRows)
        {
            fileErrors.Add($"Máximo de {MaxHistoricalRows} linhas por importação.");
        }

        if (fileErrors.Count > 0)
        {
            return new HistoricalImportResult(false, 0, fileErrors, []);
        }

        var people = await db.Participants.AsNoTracking().Where(p => !p.IsDemo).Select(p => new { p.Id, p.DisplayName }).ToListAsync(ct);
        var byName = people.GroupBy(p => p.DisplayName.Trim(), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var rows = new List<HistoricalRow>();
        var records = new List<TitleRecord>();
        var now = clock.GetUtcNow();

        for (var i = 1; i < lines.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                continue;
            }

            var fields = Csv.ParseFields(lines[i], delimiter);
            string Get(string column)
            {
                var index = header.IndexOf(column);
                return index >= 0 && index < fields.Count ? fields[index].Trim() : string.Empty;
            }

            var errors = new List<string>();
            var category = Get("categoria").ToLowerInvariant() switch
            {
                "principal" or "" => CompetitionCategory.Main,
                "copa" => CompetitionCategory.Cup,
                _ => (CompetitionCategory?)null,
            };
            if (category is null)
            {
                errors.Add("Categoria deve ser principal ou copa (amistoso não dá título).");
            }

            if (!int.TryParse(Get("peso"), out var weight) || weight is < 1 or > 5)
            {
                errors.Add("Peso deve ser de 1 a 5.");
            }

            var hadFinal = Get("final").ToLowerInvariant() is "sim" or "s" or "true" or "1";
            var podium = new[] { Get("campeao"), Get("vice"), Get("terceiro") };
            if (podium[0].Length == 0)
            {
                errors.Add("Informe o campeão.");
            }

            var ids = new Guid?[3];
            for (var p = 0; p < 3; p++)
            {
                if (podium[p].Length == 0)
                {
                    continue;
                }

                if (!byName.TryGetValue(podium[p], out var found))
                {
                    errors.Add($"Jogador não cadastrado: {podium[p]}.");
                }
                else if (found.Count > 1)
                {
                    errors.Add($"Mais de um jogador com o nome {podium[p]}.");
                }
                else
                {
                    ids[p] = found[0].Id;
                }
            }

            if (ids.OfType<Guid>().Distinct().Count() != ids.OfType<Guid>().Count())
            {
                errors.Add("Um jogador não pode ocupar duas posições.");
            }

            if (errors.Count == 0)
            {
                try
                {
                    for (var p = 0; p < 3; p++)
                    {
                        if (ids[p] is { } id)
                        {
                            records.Add(TitleRecord.Create(null, null, Get("campeonato"), Get("divisao"), Get("versao"), category!.Value, weight, p + 1, id, hadFinal,
                                TitleSource.Historical, $"Importado: {source}", now));
                        }
                    }
                }
                catch (DomainValidationException ex)
                {
                    errors.AddRange(ex.Errors.SelectMany(e => e.Value));
                }
            }

            rows.Add(new HistoricalRow(i + 1, Get("campeonato"), Get("divisao"), Get("versao"), category ?? CompetitionCategory.Main, weight, podium, hadFinal, errors));
        }

        var valid = rows.Count > 0 && rows.All(r => r.Errors.Count == 0);
        if (apply && valid)
        {
            db.TitleRecords.AddRange(records);
            await db.SaveChangesAsync(ct);
        }

        return new HistoricalImportResult(apply && valid, valid ? records.Count : 0, [], rows);
    }
}
