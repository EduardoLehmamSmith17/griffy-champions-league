using Griffy.Application.Privacy;

namespace Griffy.Api;

/// <summary>E8 (LGPD retention): deletes expired private evidence when the API starts and once a day while it runs.</summary>
internal sealed partial class RetentionWorker(IServiceScopeFactory scopes, ILogger<RetentionWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<RetentionService>().PurgeAsync(stoppingToken);
                if (result.Evidence + result.SubmissionImages > 0)
                {
                    LogPurged(result.Evidence, result.SubmissionImages);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(ex);
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Retention: removed {Evidence} evidence items and {Images} submission images.")]
    private partial void LogPurged(int evidence, int images);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Retention purge failed; it runs again tomorrow.")]
    private partial void LogFailed(Exception ex);
}
