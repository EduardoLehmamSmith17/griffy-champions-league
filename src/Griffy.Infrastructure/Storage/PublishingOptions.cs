namespace Griffy.Infrastructure.Storage;

public sealed class PublishingOptions
{
    public const string SectionName = "Publishing";

    /// <summary>"Local" (folder, development) or "R2" (Cloudflare R2, production).</summary>
    public string Provider { get; set; } = "Local";

    public string LocalPath { get; set; } = "../../.data/public";

    public R2Options R2 { get; set; } = new();

    /// <summary>Public site address shown in share captions (e.g. https://griffy.pages.dev). Not a secret.</summary>
    public string? SiteUrl { get; set; }

    /// <summary>MVP 2: public address of the inbox Worker (https). Not a secret.</summary>
    public string? InboxUrl { get; set; }

    /// <summary>MVP 2: Turnstile site key (public by design; the secret key lives only in the Worker).</summary>
    public string? TurnstileSiteKey { get; set; }
}

public sealed class R2Options
{
    public string? AccountId { get; set; }

    public string? Bucket { get; set; }

    public string? AccessKeyId { get; set; }

    public string? SecretAccessKey { get; set; }
}
