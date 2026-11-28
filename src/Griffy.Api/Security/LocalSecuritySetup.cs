using System.Net;
using System.Text;
using Microsoft.AspNetCore.HostFiltering;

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
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, options.Port));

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
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseCors(CorsPolicy);
        app.UseMiddleware<LocalTokenMiddleware>(Encoding.UTF8.GetBytes(options.LocalToken!));
    }
}
