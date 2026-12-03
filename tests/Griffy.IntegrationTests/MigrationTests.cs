using Griffy.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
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

    [Fact]
    public async Task Events_migration_turns_every_existing_championship_into_a_standalone_event()
    {
        // MVP 3 E1 (ADR-008): additive migration over data of the previous schema; nothing else changes.
        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<GriffyDbContext>()
            .UseNpgsql(_postgres.GetConnectionString(), PersistenceSetup.ConfigureNpgsql)
            .Options;
        await using var db = new GriffyDbContext(options);
        var migrator = db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>();
        await migrator.MigrateAsync("20261203155136_TeamMembers", cancellationToken: ct);

        var seasonId = Guid.CreateVersion7();
        var created = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        var archived = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
        // FC 27 is seeded by an earlier migration.
        await db.Database.ExecuteSqlAsync($$"""
            INSERT INTO griffy.seasons ("Id", "Name", "Edition", "GameVersionId", "Status", "TimeZone", "IsDemo", "Category", "Rules", "CreatedAt", "ArchivedAt")
            SELECT {{seasonId}}, 'Liga Antiga', 'Temporada 1', "Id", 0, 'America/Sao_Paulo', false, 0, '{}'::jsonb, {{created}}, {{archived}}
            FROM griffy.game_versions LIMIT 1;
            """, ct);

        await db.Database.MigrateAsync(ct);

        var season = await db.Seasons.AsNoTracking().SingleAsync(s => s.Id == seasonId, ct);
        season.EventId.ShouldBe(seasonId);
        season.Role.ShouldBe(Griffy.Domain.Competition.CompetitionRole.Main);
        var standalone = await db.Events.AsNoTracking().SingleAsync(e => e.Id == seasonId, ct);
        standalone.Name.ShouldBe("Liga Antiga");
        standalone.CreatedAt.ShouldBe(created);
        standalone.ArchivedAt.ShouldBe(archived);
    }
}
