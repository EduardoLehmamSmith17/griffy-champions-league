using System.Net;
using System.Text.Json;
using Griffy.Application.Publishing;
using Griffy.Infrastructure.Storage;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace Griffy.Api.Tests;

public sealed class PublicationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("https://griffy-inbox.example.workers.dev", "https://griffy-inbox.example.workers.dev")]
    [InlineData("http://127.0.0.1:8787", "http://127.0.0.1:8787")]
    [InlineData("http://localhost:8787/", "http://localhost:8787")]
    [InlineData("http://inbox.example.com", null)]
    [InlineData("http://127.0.0.1.evil.example", null)]
    [InlineData("javascript:alert(1)", null)]
    public void Public_write_needs_https_or_a_loopback_worker(string url, string? expected)
    {
        (PublicWrite.From(url, "1x00000000000000000000AA")?.InboxUrl).ShouldBe(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("../secrets.json")]
    [InlineData("data/../../escape.json")]
    [InlineData("/absolute.json")]
    [InlineData("a//b.json")]
    [InlineData("a\\b.json")]
    [InlineData("..\\escape.json")]
    [InlineData("Upper.json")]
    [InlineData("folder/")]
    [InlineData("c:/windows/x.json")]
    public async Task Local_storage_rejects_unsafe_keys(string key)
    {
        var storage = new LocalFolderObjectStorage(factory.PublishRoot);
        await Should.ThrowAsync<ArgumentException>(() =>
            storage.PutAsync(key, "{}"u8.ToArray(), PublicJson.ContentType, "no-cache", Ct));
    }

    [Fact]
    public async Task Publish_endpoint_writes_manifest_to_storage()
    {
        var response = await factory.CreateAuthorizedClient().PostAsync("/api/publication/manifest", content: null, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var file = Path.Combine(factory.PublishRoot, PublicManifest.Key);
        File.Exists(file).ShouldBeTrue();
        using var doc = JsonDocument.Parse(await File.ReadAllBytesAsync(file, Ct));
        doc.RootElement.GetProperty("schemaVersion").GetInt32().ShouldBe(PublicManifest.CurrentSchemaVersion);
    }

    [Fact]
    public async Task Background_publication_status_is_exposed_to_the_admin()
    {
        var response = await factory.CreateAuthorizedClient().GetAsync("/api/publication/status", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        doc.RootElement.GetProperty("state").GetString().ShouldBeOneOf("ok", "pending", "failed");
    }

    [Fact]
    public async Task Status_requires_the_local_token()
    {
        (await factory.CreateClient().GetAsync("/api/publication/status", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Manifest_matches_shared_contract_fixture()
    {
        var storage = new LocalFolderObjectStorage(Path.Combine(factory.PublishRoot, "contract"));
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
        await new ManifestPublisher(storage, clock).PublishAsync(Ct);

        using var published = JsonDocument.Parse((await storage.GetAsync(PublicManifest.Key, Ct))!);
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "fixtures", "manifest.example.json");
        using var fixture = JsonDocument.Parse(await File.ReadAllBytesAsync(fixturePath, Ct));

        Shape(published.RootElement).ShouldBe(Shape(fixture.RootElement));
        published.RootElement.GetProperty("generatedAt").GetDateTimeOffset()
            .ShouldBe(fixture.RootElement.GetProperty("generatedAt").GetDateTimeOffset());
    }

    /// <summary>Property paths and JSON kinds, so C# and the TypeScript schema cannot drift apart silently.</summary>
    private static List<string> Shape(JsonElement element, string prefix = "")
    {
        var result = new List<string> { $"{prefix}:{element.ValueKind}" };
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                result.AddRange(Shape(property.Value, $"{prefix}/{property.Name}"));
            }
        }

        return result;
    }
}
