using System.Net;
using System.Text.Json;
using Griffy.Application.Common;
using Shouldly;

namespace Griffy.Api.Tests;

/// <summary>ADR-010: new features ship switched off; the admin (health) and the routes follow the same flags.</summary>
public sealed class FeatureFlagTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Flags_are_off_by_default_and_their_routes_do_not_exist()
    {
        var client = factory.CreateAuthorizedClient();
        using var health = JsonDocument.Parse(await (await client.GetAsync("/api/health", Ct)).Content.ReadAsStringAsync(Ct));
        health.RootElement.GetProperty("features").GetProperty("events").GetBoolean().ShouldBeFalse();

        (await client.GetAsync("/api/events", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public void Unknown_names_are_ignored_and_names_are_case_insensitive()
    {
        var flags = new FeatureFlags(new Dictionary<string, bool> { ["Events"] = true, ["adminOnTheWeb"] = true });
        flags.IsEnabled(FeatureFlags.Events).ShouldBeTrue();
        flags.Snapshot().Keys.ShouldBe(FeatureFlags.Known);
        FeatureFlags.None.IsEnabled(FeatureFlags.Events).ShouldBeFalse();
    }
}
