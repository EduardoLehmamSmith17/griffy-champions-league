using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace Griffy.Api.Tests;

public sealed class ApiSecurityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Request_without_token_is_rejected()
    {
        var response = await factory.CreateClient().GetAsync("/api/health", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Request_with_wrong_token_is_rejected()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Griffy-Token", ApiFactory.Token[..^1] + "x");
        var response = await client.GetAsync("/api/health", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Request_with_valid_token_succeeds()
    {
        var response = await factory.CreateAuthorizedClient().GetAsync("/api/health", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("evil.example")]
    [InlineData("localhost.evil.example")]
    [InlineData("192.168.0.10")]
    public async Task Request_with_foreign_host_is_rejected_even_with_token(string host)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Host = host;
        var response = await factory.CreateAuthorizedClient().SendAsync(request, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("localhost:5080")]
    [InlineData("127.0.0.1:5080")]
    public async Task Request_with_loopback_host_is_accepted(string host)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Host = host;
        var response = await factory.CreateAuthorizedClient().SendAsync(request, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Preflight_from_foreign_origin_gets_no_cors_permission()
    {
        var response = await SendPreflightAsync("https://evil.example");
        response.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }

    [Fact]
    public async Task Preflight_from_admin_origin_is_allowed()
    {
        var response = await SendPreflightAsync(ApiFactory.AdminOrigin);
        response.Headers.GetValues("Access-Control-Allow-Origin").ShouldBe([ApiFactory.AdminOrigin]);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var response = await factory.CreateAuthorizedClient().GetAsync("/api/health", Ct);
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("X-Frame-Options").ShouldBe(["DENY"]);
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("frame-ancestors 'none'");
    }

    [Fact]
    public async Task Error_responses_do_not_expose_internal_details()
    {
        var response = await factory.CreateAuthorizedClient().GetAsync("/api/does-not-exist", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var body = await response.Content.ReadAsStringAsync(Ct);
        body.ShouldNotContain("Exception");
        body.ShouldNotContain("   at ");
    }

    [Fact]
    public void Startup_fails_without_local_token()
    {
        using var unconfigured = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Testing").UseSetting("Api:LocalToken", ""));
        Should.Throw<InvalidOperationException>(() => unconfigured.CreateClient());
    }

    private async Task<HttpResponseMessage> SendPreflightAsync(string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/health");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "x-griffy-token");
        return await factory.CreateClient().SendAsync(request, Ct);
    }
}
