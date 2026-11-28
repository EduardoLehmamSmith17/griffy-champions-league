using System.Net;
using System.Text;
using System.Threading.RateLimiting;
using Griffy.Api.Errors;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.RateLimiting;

namespace Griffy.Api.Security;

public static class LocalSecuritySetup
{
    public const string CorsPolicy = "LocalAdmin";
    public static readonly string[] AllowedHosts = ["localhost", "127.0.0.1"];

    public static LocalApiOptions AddLocalSecurity(this WebApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(LocalApiOptions.SectionName).Get<LocalApiOptions>() ?? new LocalApiOptions();
        if (string.IsNullOrWhiteSpace(options.LocalToken) || options.LocalToken.Length < LocalApiOptions.MinimumTokenLength)
        {
            throw new InvalidOperationException(
                "Api:LocalToken is missing or too short. Run tools/setup-local.ps1 to generate it in user-secrets.");
        }

        // Loopback only: nothing on the network can reach the API.
        // Server limits: small bodies, bounded connections and slow-client timeouts (defence against abuse).
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.Listen(IPAddress.Loopback, options.Port);
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = options.MaxBodyBytes;
            kestrel.Limits.MaxConcurrentConnections = 100;
            kestrel.Limits.MaxConcurrentUpgradedConnections = 0;
            kestrel.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
            kestrel.Limits.MaxRequestHeadersTotalSize = 32 * 1024;
        });

        // Global rate limit: a runaway script or a hostile page can never flood the API or the database.
        builder.Services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ =>
                RateLimitPartition.GetFixedWindowLimiter("local", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.RequestsPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
            limiter.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await Results.Problem(
                    title: ErrorCatalog.TooManyRequestsTitle,
                    detail: ErrorCatalog.TooManyRequestsDetail,
                    statusCode: StatusCodes.Status429TooManyRequests,
                    extensions: new Dictionary<string, object?>
                    {
                        ["code"] = ErrorCatalog.TooManyRequests,
                        ["reference"] = ErrorReference.For(context.HttpContext),
                    }).ExecuteAsync(context.HttpContext);
            };
        });

        // Host header validation against DNS rebinding. Fixed in code, not overridable by configuration.
        builder.Services.PostConfigure<HostFilteringOptions>(hostFiltering =>
        {
            hostFiltering.AllowedHosts = AllowedHosts;
            hostFiltering.AllowEmptyHosts = false;
            hostFiltering.IncludeFailureMessage = false;
        });

        builder.Services.AddCors(cors => cors.AddPolicy(CorsPolicy, policy => policy
            .WithOrigins(options.AdminOrigin)
            .WithHeaders(LocalTokenMiddleware.HeaderName, "Content-Type")
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .WithExposedHeaders(Endpoints.Publication.HeaderName)));

        return options;
    }

    public static void UseLocalSecurity(this WebApplication app, LocalApiOptions options)
    {
        app.UseHostFiltering();
        app.UseRateLimiter();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseCors(CorsPolicy);
        app.UseMiddleware<LocalTokenMiddleware>(Encoding.UTF8.GetBytes(options.LocalToken!));
    }
}
