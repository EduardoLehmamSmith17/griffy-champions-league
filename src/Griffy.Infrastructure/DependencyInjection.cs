using Amazon.Runtime;
using Amazon.S3;
using Griffy.Application.Publishing;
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
        services.AddDbContext<GriffyDbContext>(options =>
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseNpgsql(connectionString, PersistenceSetup.ConfigureNpgsql);
            }
        });

        var publishing = configuration.GetSection(PublishingOptions.SectionName).Get<PublishingOptions>() ?? new PublishingOptions();
        services.AddSingleton<IObjectStorage>(_ => CreateStorage(publishing, contentRoot));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ManifestPublisher>();
        return services;
    }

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
