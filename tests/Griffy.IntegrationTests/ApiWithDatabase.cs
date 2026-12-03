using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Griffy.Application.Inbox;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace Griffy.IntegrationTests;

/// <summary>Real API (WebApplicationFactory) over a real Postgres (Testcontainers), publishing to a temp folder.</summary>
public sealed class ApiWithDatabase : IAsyncLifetime
{
    public const string Token = "integration-token-0123456789abcdef0123456789";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(MigrationTests.PostgresImage).Build();
    private WebApplicationFactory<Program>? _factory;

    /// <summary>Public site address of the tests (invite links are built on it).</summary>
    public const string SiteUrl = "https://griffy.test";

    /// <summary>Invite signing material of the tests, derived at run time (no key text in the repository).</summary>
    public static readonly byte[] InviteSecret = SHA256.HashData(Encoding.UTF8.GetBytes("griffy-integration-invites"));

    /// <summary>Stand-in for the inbox Worker (ADR-007): the tests fill its queue.</summary>
    public FakeInboxClient Inbox { get; } = new();

    public string PublishRoot { get; } = Path.Combine(Path.GetTempPath(), "griffy-it", Guid.NewGuid().ToString("N"));

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync(TestContext.Current.CancellationToken);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Api:LocalToken", Token);
            builder.UseSetting("ConnectionStrings:Griffy", _postgres.GetConnectionString());
            builder.UseSetting("Database:MigrateOnStartup", "true");
            builder.UseSetting("Publishing:Provider", "Local");
            builder.UseSetting("Publishing:LocalPath", PublishRoot);
            builder.UseSetting("Publishing:Background", "false"); // assertions read the published files right after a change
            builder.UseSetting("Logging:FileDirectory", Path.Combine(PublishRoot, "logs"));
            builder.UseSetting("Publishing:SiteUrl", SiteUrl);
            builder.UseSetting("Invites:CurrentKid", "it1");
            builder.UseSetting("Invites:Keys:it1", Convert.ToBase64String(InviteSecret));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IInboxClient>();
                services.AddSingleton<IInboxClient>(Inbox);
            });
        });
    }

    /// <summary>The real Postgres container (backup and restore tests run pg_dump/pg_restore inside it).</summary>
    public PostgreSqlContainer Postgres => _postgres;

    /// <summary>Services of the API (to read stored values that are never exposed, such as the rules snapshot).</summary>
    public IServiceProvider Services => _factory!.Services;

    public HttpClient Client()
    {
        var client = _factory!.CreateClient();
        client.DefaultRequestHeaders.Add("X-Griffy-Token", Token);
        return client;
    }

    public async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }

        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _postgres.DisposeAsync();
    }
}
