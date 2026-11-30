using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Api.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Griffy.Api.Tests;

/// <summary>Error model: friendly message + stable code + reference for the user; details only in the log.</summary>
public sealed class ErrorResponseTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Body(HttpResponseMessage response) =>
        JsonElement.Parse(await response.Content.ReadAsStringAsync(Ct));

    [Fact]
    public async Task Missing_token_gets_friendly_message_code_and_reference()
    {
        var response = await factory.CreateClient().GetAsync("/api/health", Ct);
        var body = await Body(response);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        body.GetProperty("code").GetString().ShouldBe(ErrorCatalog.Unauthorized);
        body.GetProperty("title").GetString().ShouldBe(ErrorCatalog.UnauthorizedTitle);
        body.GetProperty("reference").GetString().ShouldStartWith("GCL-");
    }

    [Fact]
    public async Task Unknown_route_gets_friendly_not_found()
    {
        var response = await factory.CreateAuthorizedClient().GetAsync("/api/nao-existe", Ct);
        var body = await Body(response);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        body.GetProperty("code").GetString().ShouldBe(ErrorCatalog.NotFound);
        body.GetProperty("title").GetString().ShouldBe("Recurso não encontrado.");
    }

    [Fact]
    public async Task Malformed_json_gets_friendly_bad_request()
    {
        using var content = new StringContent("{ isso não é json", System.Text.Encoding.UTF8, "application/json");
        var response = await factory.CreateAuthorizedClient().PostAsync("/api/platforms", content, Ct);
        var body = await Body(response);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        body.GetProperty("code").GetString().ShouldBe(ErrorCatalog.BadRequest);
        body.GetProperty("reference").GetString().ShouldStartWith("GCL-");
    }

    [Fact]
    public async Task Unexpected_errors_never_leak_internal_details()
    {
        var context = new DefaultHttpContext { RequestServices = factory.Services.CreateScope().ServiceProvider };
        context.Request.Path = "/api/qualquer";
        context.Response.Body = new MemoryStream();
        var handler = new ApiExceptionHandler(NullLogger<ApiExceptionHandler>.Instance);

        (await handler.TryHandleAsync(context, new InvalidOperationException("connection string secreta Host=db;Password=x"), Ct)).ShouldBeTrue();

        context.Response.StatusCode.ShouldBe(StatusCodes.Status500InternalServerError);
        context.Response.Body.Position = 0;
        var text = await new StreamReader(context.Response.Body).ReadToEndAsync(Ct);
        text.ShouldNotContain("secreta");
        text.ShouldNotContain("Password");
        text.ShouldNotContain("InvalidOperationException");
        var body = JsonElement.Parse(text);
        body.GetProperty("code").GetString().ShouldBe(ErrorCatalog.Unexpected);
        var reference = body.GetProperty("reference").GetString()!;
        body.GetProperty("detail").GetString()!.ShouldContain(reference);
        body.GetProperty("detail").GetString()!.ShouldContain("entre em contato com o suporte");
    }

    [Fact]
    public void Error_codes_match_the_shared_frontend_catalog()
    {
        var catalog = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "messages.ts"));
        foreach (var code in new[] { ErrorCatalog.Validation, ErrorCatalog.NotFound, ErrorCatalog.Conflict, ErrorCatalog.BadRequest, ErrorCatalog.Unauthorized, ErrorCatalog.Unexpected, ErrorCatalog.TooManyRequests })
        {
            catalog.ShouldContain($"{code}:");
        }
    }
}
