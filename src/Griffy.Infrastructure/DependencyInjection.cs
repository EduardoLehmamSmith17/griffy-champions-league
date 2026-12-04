using Amazon.Runtime;
using Amazon.S3;
using Griffy.Application.Announcements;
using Griffy.Application.Arts;
using Griffy.Application.Assets;
using Griffy.Application.Catalog;
using Griffy.Application.Common;
using Griffy.Application.Competitions;
using Griffy.Application.Draws;
using Griffy.Application.Honours;
using Griffy.Application.Matches;
using Griffy.Application.Participants;
using Griffy.Application.Publishing;
using Griffy.Application.Regulations;
using Griffy.Application.Statistics;
using Griffy.Infrastructure.Images;
using Griffy.Infrastructure.Persistence;
using Griffy.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Griffy.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddGriffyInfrastructure(this IServiceCollection services, IConfiguration configuration, string contentRoot)
    {
        var connectionString = configuration.GetConnectionString(PersistenceSetup.ConnectionStringName);
        services.AddSingleton<AuditInterceptor>();
        services.AddDbContext<GriffyDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetRequiredService<AuditInterceptor>());
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseNpgsql(connectionString, PersistenceSetup.ConfigureNpgsql);
            }
        });
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<GriffyDbContext>());

        var publishing = configuration.GetSection(PublishingOptions.SectionName).Get<PublishingOptions>() ?? new PublishingOptions();
        services.AddSingleton<IObjectStorage>(_ => CreateStorage(publishing, contentRoot));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
        services.AddSingleton<IArtRenderer, SkiaArtRenderer>();
        services.AddSingleton(new ShareOptions(ShareLink(publishing.SiteUrl)));
        if (Griffy.Application.Publishing.PublicWrite.From(publishing.InboxUrl, publishing.TurnstileSiteKey) is { } publicWrite)
        {
            services.AddSingleton(publicWrite);
        }

        // ADR-010: feature flags from configuration (section Features); unknown names are ignored.
        var flags = configuration.GetSection(FeatureFlags.SectionName).Get<Dictionary<string, bool>>();
        services.AddSingleton(new FeatureFlags(flags));

        services.AddSingleton<PublishedState>();

        // E7: free-tier monitor (limits from configuration, defaults are the free plans in use).
        services.AddSingleton(configuration.GetSection(Griffy.Application.Usage.UsageLimits.SectionName).Get<Griffy.Application.Usage.UsageLimits>()
            ?? new Griffy.Application.Usage.UsageLimits());
        services.AddScoped<Griffy.Application.Usage.IDatabaseSize, Persistence.PostgresDatabaseSize>();
        services.AddScoped<Griffy.Application.Usage.UsageService>();
        services.AddScoped<Griffy.Application.Privacy.PrivacyService>();
        services.AddScoped<Griffy.Application.Privacy.RetentionService>();
        services.AddSingleton<PublicationScheduler>();
        services.AddScoped<ManifestPublisher>();
        services.AddScoped<AssetService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<ClubImportService>();
        services.AddScoped<ParticipantService>();
        services.AddScoped<UltimateTeamService>();
        services.AddScoped<Griffy.Application.Teams.TeamService>();
        services.AddScoped<Griffy.Application.Teams.IndividualStatsService>();

        // ADR-007 public write: keys and pull token only from user-secrets/environment.
        var invites = configuration.GetSection(Griffy.Application.Inbox.InviteOptions.SectionName).Get<Griffy.Application.Inbox.InviteOptions>()
            ?? new Griffy.Application.Inbox.InviteOptions();
        var inbox = configuration.GetSection(Griffy.Application.Inbox.InboxOptions.SectionName).Get<Griffy.Application.Inbox.InboxOptions>()
            ?? new Griffy.Application.Inbox.InboxOptions();
        services.AddSingleton(new Griffy.Application.Inbox.InviteSigner(invites));
        services.AddSingleton<Griffy.Application.Inbox.IInboxClient>(_ => new Griffy.Infrastructure.Inbox.HttpInboxClient(inbox));
        services.AddScoped<Griffy.Application.Inbox.InboxService>();
        services.AddScoped<SeasonService>();
        services.AddScoped<EventService>();
        services.AddScoped<DistributionService>();
        services.AddScoped<FinalService>();
        services.AddScoped<ParticipationGuard>();
        services.AddScoped<DuplicateService>();
        services.AddScoped<DrawService>();
        services.AddScoped<KnockoutService>();
        services.AddScoped<MatchService>();
        services.AddScoped<AnnouncementService>();
        services.AddScoped<StatsService>();
        services.AddScoped<ClosingService>();
        services.AddScoped<HonoursService>();
        services.AddScoped<ArtService>();
        services.AddScoped<RegulationService>();
        return services;
    }

    /// <summary>Only an absolute https address (or http on localhost) goes into captions.</summary>
    private static string? ShareLink(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            ? uri.GetLeftPart(UriPartial.Path).TrimEnd('/')
            : null;

    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GriffyDbContext>();
        await db.Database.MigrateAsync();
    }

    private static IObjectStorage CreateStorage(PublishingOptions options, string contentRoot)
    {
        if (string.Equals(options.Provider, "R2", StringComparison.OrdinalIgnoreCase))
        {
            var r2 = options.R2;
            if (string.IsNullOrWhiteSpace(r2.AccountId) || string.IsNullOrWhiteSpace(r2.Bucket)
                || string.IsNullOrWhiteSpace(r2.AccessKeyId) || string.IsNullOrWhiteSpace(r2.SecretAccessKey))
            {
                throw new InvalidOperationException("Publishing:R2 is incomplete. Configure it with user-secrets (see docs/setup-local.md).");
            }

            var config = new AmazonS3Config
            {
                ServiceURL = $"https://{r2.AccountId}.r2.cloudflarestorage.com",
                ForcePathStyle = true,
                AuthenticationRegion = "auto",
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            };
            var client = new AmazonS3Client(new BasicAWSCredentials(r2.AccessKeyId, r2.SecretAccessKey), config);
            return new S3ObjectStorage(client, r2.Bucket);
        }

        return new LocalFolderObjectStorage(Path.Combine(contentRoot, options.LocalPath));
    }
}
