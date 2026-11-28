using System.Net;
using System.Text.Json;
using Griffy.Api.Errors;
using Microsoft.AspNetCore.Hosting;
using Shouldly;

namespace Griffy.Api.Tests;

/// <summary>
/// D10: the API limits the request rate, so a runaway script or hostile page cannot flood it. Body size, connection
/// and header limits are Kestrel settings (LocalSecuritySetup) that the in-memory test server does not apply.
/// </summary>
public sealed class AbuseProtectionTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Too_many_requests_get_a_friendly_429_with_retry_after()
    {
        await using var factory = new ApiFactory().WithWebHostBuilder(b => b.UseSetting("Api:RequestsPerMinute", "3"));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Griffy-Token", ApiFactory.Token);

        HttpResponseMessage? last = null;
        for (var i = 0; i < 5; i++)
        {
            last = await client.GetAsync("/api/health", Ct);
        }

        last!.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        last.Headers.RetryAfter.ShouldNotBeNull();
        var body = JsonElement.Parse(await last.Content.ReadAsStringAsync(Ct));
        body.GetProperty("code").GetString().ShouldBe(ErrorCatalog.TooManyRequests);
        body.GetProperty("title").GetString().ShouldBe(ErrorCatalog.TooManyRequestsTitle);
    }
}
