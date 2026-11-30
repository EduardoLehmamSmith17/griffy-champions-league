using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>
/// PROMPT 09: the backup made by pg_dump (tools/backup.ps1, .github/workflows/backup.yml) restores into a new
/// database with the same data (the same check tools/restore.ps1 runs before replacing anything).
/// </summary>
public sealed class BackupTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<string> SqlAsync(string database, string sql)
    {
        var result = await api.Postgres.ExecAsync(["psql", "-U", "postgres", "-d", database, "-tA", "-c", sql], Ct);
        result.ExitCode.ShouldBe(0, result.Stderr);
        return result.Stdout.Trim();
    }

    [Fact]
    public async Task Backup_restores_into_a_fresh_database_with_the_same_data()
    {
        var client = api.Client();
        await Scenarios.SeasonInProgressAsync(api, client, "Bkp");
        const string Count = "SELECT (SELECT count(*) FROM griffy.seasons) || '/' || (SELECT count(*) FROM griffy.participants) || '/' || (SELECT count(*) FROM griffy.season_draws);";
        var before = await SqlAsync("postgres", Count);

        var dump = await api.Postgres.ExecAsync(["pg_dump", "-U", "postgres", "-d", "postgres", "-Fc", "-f", "/tmp/griffy.dump"], Ct);
        dump.ExitCode.ShouldBe(0, dump.Stderr);
        await SqlAsync("postgres", "CREATE DATABASE restore_check;");
        var restore = await api.Postgres.ExecAsync(["pg_restore", "-U", "postgres", "-d", "restore_check", "--no-owner", "/tmp/griffy.dump"], Ct);
        restore.ExitCode.ShouldBe(0, restore.Stderr);

        (await SqlAsync("restore_check", Count)).ShouldBe(before);
        (await SqlAsync("restore_check", "SELECT count(*) FROM griffy.__ef_migrations_history;")).ShouldBe(await SqlAsync("postgres", "SELECT count(*) FROM griffy.__ef_migrations_history;"));
    }
}
