using Griffy.Application.Usage;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Infrastructure.Persistence;

/// <summary>E7: size of the current PostgreSQL database (what Neon counts against the free storage).</summary>
public sealed class PostgresDatabaseSize(GriffyDbContext db) : IDatabaseSize
{
    public async Task<long> BytesAsync(CancellationToken ct) =>
        await db.Database.SqlQueryRaw<long>("SELECT pg_database_size(current_database()) AS \"Value\"").SingleAsync(ct);
}
