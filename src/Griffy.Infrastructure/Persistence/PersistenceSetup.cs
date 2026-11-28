using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Griffy.Infrastructure.Persistence;

public static class PersistenceSetup
{
    public const string ConnectionStringName = "Griffy";

    public static void ConfigureNpgsql(NpgsqlDbContextOptionsBuilder options) =>
        options.MigrationsHistoryTable("__ef_migrations_history", GriffyDbContext.Schema);
}
