using Griffy.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Testcontainers.PostgreSql;

namespace Griffy.IntegrationTests;

public sealed class MigrationTests : IAsyncLifetime
{
    /// <summary>Same image as docker-compose.yml; Neon project must use the same major version.</summary>
    public const string PostgresImage = "postgres:19.0-alpine3.24";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage).Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task All_migrations_apply_on_a_clean_database()
    {
        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<GriffyDbContext>()
            .UseNpgsql(_postgres.GetConnectionString(), PersistenceSetup.ConfigureNpgsql)
            .Options;
        await using var db = new GriffyDbContext(options);

        await db.Database.MigrateAsync(ct);

        (await db.Database.GetPendingMigrationsAsync(ct)).ShouldBeEmpty();
        (await db.Database.GetAppliedMigrationsAsync(ct)).ShouldNotBeEmpty();
    }
}
