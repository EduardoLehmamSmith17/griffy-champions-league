using Griffy.Application.Common;
using Griffy.Application.Publishing;
using Griffy.Application.Usage;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>E7: free-tier limits and the performance budget of the public files.</summary>
public sealed class UsageTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FixedSize(long bytes) : IDatabaseSize
    {
        public Task<long> BytesAsync(CancellationToken ct) => Task.FromResult(bytes);
    }

    [Fact]
    public async Task Admin_sees_database_storage_uploads_and_the_largest_public_file()
    {
        var client = api.Client();
        await Scenarios.SeasonInProgressAsync(api, client, "Use");
        (await client.PostAsync("/api/publication/manifest", null, Ct)).EnsureSuccessStatusCode();

        var report = await api.ReadAsync<UsageReport>(await client.GetAsync("/api/usage", Ct));

        report.Items.Select(i => i.Key).ShouldBe(["database", "storage", "uploads", "largestFile"]);
        report.Items.Single(i => i.Key == "database").Used.ShouldBeGreaterThan(0); // real pg_database_size
        report.Items.Single(i => i.Key == "uploads").Used.ShouldBeGreaterThan(0);
        var largest = report.Items.Single(i => i.Key == "largestFile");
        largest.Detail.ShouldNotBeNull();
        largest.Used.ShouldBeGreaterThan(0);
        report.AnyAlert.ShouldBeFalse();

        // Performance budget: every published JSON stays far below the limit of one file.
        foreach (var file in Directory.GetFiles(api.PublishRoot, "*.json"))
        {
            new FileInfo(file).Length.ShouldBeLessThan(new UsageLimits().PublicFileBytes, Path.GetFileName(file));
        }
    }

    [Fact]
    public async Task Alert_fires_at_seventy_percent_of_a_limit()
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var limits = new UsageLimits { DatabaseBytes = 1000 };

        var below = await new UsageService(db, new FixedSize(699), new PublishedState(), limits, TimeProvider.System).ReportAsync(Ct);
        below.Items.Single(i => i.Key == "database").Alert.ShouldBeFalse();

        var at = await new UsageService(db, new FixedSize(700), new PublishedState(), limits, TimeProvider.System).ReportAsync(Ct);
        var item = at.Items.Single(i => i.Key == "database");
        (item.Percent, item.Alert, at.AnyAlert).ShouldBe((70, true, true));
        item.Plan.ShouldNotBeNullOrWhiteSpace();
    }
}
