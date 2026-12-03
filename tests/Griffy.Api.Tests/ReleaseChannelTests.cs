using Griffy.Infrastructure.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace Griffy.Api.Tests;

/// <summary>D19: preview code (branch mvp2) never reaches the production database or the production bucket.</summary>
public sealed class ReleaseChannelTests
{
    private static PublishingOptions R2(string? bucket) => new() { Provider = "R2", R2 = new R2Options { Bucket = bucket } };

    [Theory]
    [InlineData("Production")]
    [InlineData("production")]
    public void Preview_refuses_the_production_environment(string environment) =>
        ReleaseChannel.Violation(ReleaseChannel.Preview, environment, new PublishingOptions()).ShouldNotBeNull();

    [Theory]
    [InlineData("griffy-public")]
    [InlineData("")]
    [InlineData(null)]
    public void Preview_refuses_a_bucket_that_is_not_staging(string? bucket) =>
        ReleaseChannel.Violation(ReleaseChannel.Preview, ReleaseChannel.StagingEnvironment, R2(bucket)).ShouldNotBeNull();

    [Theory]
    [InlineData("Staging")]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void Preview_allows_staging_and_local_environments(string environment)
    {
        ReleaseChannel.Violation(ReleaseChannel.Preview, environment, R2("griffy-staging")).ShouldBeNull();
        ReleaseChannel.Violation(ReleaseChannel.Preview, environment, new PublishingOptions()).ShouldBeNull();
    }

    [Theory]
    [InlineData(ReleaseChannel.Stable)]
    [InlineData(null)]
    public void Stable_keeps_production_working(string? channel) =>
        ReleaseChannel.Violation(channel, "Production", R2("griffy-public")).ShouldBeNull();

    [Fact]
    public void Repository_defaults_to_the_preview_channel_on_the_mvp2_branch()
    {
        // Flipped back to "stable" by the release (prompt M10). Until then this test keeps the guard switched on.
        var settings = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
        settings.ShouldContain("\"Channel\": \"preview\"");
    }

    [Fact]
    public void Api_does_not_start_when_preview_points_to_the_production_bucket()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Testing")
            .UseSetting("Api:LocalToken", ApiFactory.Token)
            .UseSetting(ReleaseChannel.SectionName, ReleaseChannel.Preview)
            .UseSetting("Publishing:Provider", "R2")
            .UseSetting("Publishing:R2:Bucket", "griffy-public"));

        Should.Throw<InvalidOperationException>(() => factory.CreateClient()).Message.ShouldContain("staging");
    }
}
