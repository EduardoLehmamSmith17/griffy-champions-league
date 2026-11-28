namespace Griffy.Api.Security;

public sealed class LocalApiOptions
{
    public const string SectionName = "Api";
    public const int MinimumTokenLength = 32;

    /// <summary>Loopback port. The API never binds to any interface other than 127.0.0.1.</summary>
    public int Port { get; set; } = 5080;

    /// <summary>Local token required on every request. Stored only in user-secrets (tools/setup-local.ps1).</summary>
    public string? LocalToken { get; set; }

    /// <summary>The only origin allowed by CORS: the local admin app.</summary>
    public string AdminOrigin { get; set; } = "http://localhost:5173";
}
