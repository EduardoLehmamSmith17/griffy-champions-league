using Griffy.Application.Common;
using Griffy.Application.Publishing;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Usage;

/// <summary>Size of the database in bytes (PostgreSQL: pg_database_size). Implemented in Infrastructure.</summary>
public interface IDatabaseSize
{
    Task<long> BytesAsync(CancellationToken ct);
}

/// <summary>
/// E7: free-tier limits watched by the admin. Defaults are the free plans in use (Neon 1 GB, R2 10 GB and 1 million
/// writes a month) and can be changed in configuration (section Limits) if the plan changes.
/// </summary>
public sealed class UsageLimits
{
    public const string SectionName = "Limits";

    public long DatabaseBytes { get; init; } = 1024L * 1024 * 1024;

    public long StorageBytes { get; init; } = 10L * 1024 * 1024 * 1024;

    public long MonthlyUploads { get; init; } = 1_000_000;

    /// <summary>Performance budget of one public JSON file (the site downloads it whole).</summary>
    public long PublicFileBytes { get; init; } = 1024 * 1024;

    /// <summary>Alert threshold, in percent of any limit.</summary>
    public int AlertPercent { get; init; } = 70;
}

/// <param name="Plan">What to do when the limit gets close (shown next to the alert).</param>
public sealed record UsageItem(string Key, string Label, long Used, long Limit, string Unit, int Percent, bool Alert, string Plan, string? Detail = null);

public sealed record UsageReport(IReadOnlyList<UsageItem> Items, bool AnyAlert, DateTimeOffset CheckedAt);

public sealed class UsageService(IAppDbContext db, IDatabaseSize database, PublishedState published, UsageLimits limits, TimeProvider clock)
{
    public async Task<UsageReport> ReportAsync(CancellationToken ct)
    {
        var databaseBytes = await database.BytesAsync(ct);
        var assetBytes = await db.Assets.AsNoTracking().SumAsync(a => (long?)a.ByteSize, ct) ?? 0;
        var publicBytes = published.PublishedBytes();
        var (largestKey, largestBytes) = published.LargestFile();
        var now = clock.GetUtcNow();

        List<UsageItem> items =
        [
            Item("database", "Banco de dados (Neon)", databaseBytes, limits.DatabaseBytes, "bytes",
                "Arquivar eventos antigos e limpar a fila de envios já decididos; se não bastar, avaliar o plano pago do Neon."),
            Item("storage", "Arquivos (R2)", assetBytes + publicBytes, limits.StorageBytes, "bytes",
                "Imagens já são regravadas em WebP; apagar provas privadas vencidas e avaliar o plano pago do R2.",
                $"Imagens e provas: {assetBytes} bytes; dados públicos: {publicBytes} bytes."),
            Item("uploads", "Gravações no R2 neste mês", published.UploadsIn(now), limits.MonthlyUploads, "operações",
                "Só arquivos alterados são enviados; espaçar publicações em massa ou avaliar o plano pago.",
                "Contadas por esta API desde que ela foi iniciada."),
            Item("largestFile", "Maior arquivo público", largestBytes, limits.PublicFileBytes, "bytes",
                "Particionar o arquivo por temporada (jogos e estatísticas) antes de passar do orçamento.",
                largestKey),
        ];
        return new UsageReport(items, items.Any(i => i.Alert), now);
    }

    private UsageItem Item(string key, string label, long used, long limit, string unit, string plan, string? detail = null)
    {
        var percent = limit <= 0 ? 0 : (int)Math.Min(100, used * 100 / limit);
        return new UsageItem(key, label, used, limit, unit, percent, percent >= limits.AlertPercent, plan, detail);
    }
}
