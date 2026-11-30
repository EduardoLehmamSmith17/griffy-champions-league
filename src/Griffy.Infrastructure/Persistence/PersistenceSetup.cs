using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Griffy.Infrastructure.Persistence;

public static class PersistenceSetup
{
    public const string ConnectionStringName = "Griffy";

    /// <summary>
    /// Owned collections (divisions, registrations, groups) load as split queries: no cartesian explosion and no
    /// "MultipleCollectionIncludeWarning" in the logs.
    /// </summary>
    public static void ConfigureNpgsql(NpgsqlDbContextOptionsBuilder options) =>
        options.MigrationsHistoryTable("__ef_migrations_history", GriffyDbContext.Schema)
            .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
}
