using Griffy.Application.Publishing;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>
/// Saves used to wait for every public file and preview to be uploaded again (34 s against R2). A publication now
/// uploads only what changed; the manifest is always written last.
/// </summary>
public sealed class PublishingSpeedTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_publication_with_nothing_changed_rewrites_only_the_manifest()
    {
        var client = api.Client();
        (await client.PostAsync("/api/publication/manifest", null, Ct)).EnsureSuccessStatusCode();
        var participants = Path.Combine(api.PublishRoot, PublicParticipants.Key);
        var preview = Path.Combine(api.PublishRoot, "og", "inicio.png");
        var manifest = Path.Combine(api.PublishRoot, PublicManifest.Key);
        var before = (File.GetLastWriteTimeUtc(participants), File.GetLastWriteTimeUtc(preview), File.GetLastWriteTimeUtc(manifest));

        await Task.Delay(50, Ct);
        (await client.PostAsync("/api/publication/manifest", null, Ct)).EnsureSuccessStatusCode();

        File.GetLastWriteTimeUtc(participants).ShouldBe(before.Item1);
        File.GetLastWriteTimeUtc(preview).ShouldBe(before.Item2);
        File.GetLastWriteTimeUtc(manifest).ShouldBeGreaterThan(before.Item3);
    }
}
