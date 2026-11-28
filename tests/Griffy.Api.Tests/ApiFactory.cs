using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Griffy.Api.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string Token = "test-token-0123456789abcdef0123456789abcdef";
    public const string AdminOrigin = "http://localhost:5173";

    public string PublishRoot { get; } = Path.Combine(Path.GetTempPath(), "griffy-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Api:LocalToken", Token);
        builder.UseSetting("Api:AdminOrigin", AdminOrigin);
        builder.UseSetting("Publishing:Provider", "Local");
        builder.UseSetting("Publishing:LocalPath", PublishRoot);
    }

    public HttpClient CreateAuthorizedClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Griffy-Token", Token);
        return client;
    }
}
