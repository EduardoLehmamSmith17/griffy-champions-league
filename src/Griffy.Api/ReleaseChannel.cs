using Griffy.Infrastructure.Storage;

namespace Griffy.Api;

/// <summary>
/// Release channel of the code being run (D19). The <c>mvp2</c> branch sets <c>Release:Channel</c> to
/// <c>preview</c> in appsettings.json; <c>main</c> uses <c>stable</c>. Preview code must never touch production:
/// it refuses the Production environment (production secrets, Neon main branch, production R2 bucket) and any R2
/// bucket that is not a staging bucket. The release (prompt M10) switches the channel back to stable.
/// </summary>
public static class ReleaseChannel
{
    public const string SectionName = "Release:Channel";
    public const string Stable = "stable";
    public const string Preview = "preview";

    /// <summary>Environment of the MVP 2 staging profile (Neon branch mvp2, R2 staging bucket).</summary>
    public const string StagingEnvironment = "Staging";

    /// <summary>Text every staging R2 bucket name must contain (e.g. griffy-staging).</summary>
    public const string StagingBucketMarker = "staging";

    /// <summary>User-secrets store of the Staging environment, separate from the production one.</summary>
    public const string StagingSecretsId = "griffy-champions-league-api-staging";

    public static bool IsPreview(string? channel) => string.Equals(channel, Preview, StringComparison.OrdinalIgnoreCase);

    /// <returns>Null when the configuration is allowed, otherwise the reason (shown at startup).</returns>
    public static string? Violation(string? channel, string environment, PublishingOptions publishing)
    {
        if (!IsPreview(channel))
        {
            return null;
        }

        if (string.Equals(environment, "Production", StringComparison.OrdinalIgnoreCase))
        {
            return "Esta versão é de prévia (branch mvp2) e não roda no perfil Production. Use o perfil Staging (docs/deploy.md, seção 11).";
        }

        var isR2 = string.Equals(publishing.Provider, "R2", StringComparison.OrdinalIgnoreCase);
        if (isR2 && (publishing.R2.Bucket is not { } bucket || !bucket.Contains(StagingBucketMarker, StringComparison.OrdinalIgnoreCase)))
        {
            return $"Esta versão é de prévia (branch mvp2) e só publica num bucket de staging (nome com \"{StagingBucketMarker}\").";
        }

        return null;
    }

    /// <summary>Stops the API before anything connects to the database or to the storage.</summary>
    public static void EnsureAllowed(IConfiguration configuration, IHostEnvironment environment)
    {
        var publishing = configuration.GetSection(PublishingOptions.SectionName).Get<PublishingOptions>() ?? new PublishingOptions();
        if (Violation(configuration[SectionName], environment.EnvironmentName, publishing) is { } reason)
        {
            throw new InvalidOperationException(reason);
        }
    }
}
