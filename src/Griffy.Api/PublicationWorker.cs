using Griffy.Application.Publishing;

namespace Griffy.Api;

/// <summary>
/// Publishes in the background after changes (see <see cref="PublicationScheduler"/>). A short pause merges the burst of
/// requests a single save can cause; a failed run is retried once, then waits for the next change or the manual
/// "Publicar agora".
/// </summary>
internal sealed partial class PublicationWorker(
    PublicationScheduler queue,
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<PublicationWorker> logger) : BackgroundService
{
    private static readonly TimeSpan MergeWindow = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var _ in queue.Requests.ReadAllAsync(stoppingToken))
        {
            await Task.Delay(MergeWindow, stoppingToken);
            if (!await TryPublishAsync(stoppingToken))
            {
                await Task.Delay(RetryDelay, stoppingToken);
                await TryPublishAsync(stoppingToken);
            }
        }
    }

    private async Task<bool> TryPublishAsync(CancellationToken stoppingToken)
    {
        queue.Started();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ManifestPublisher>().PublishAsync(stoppingToken);
            queue.Succeeded(clock.GetUtcNow());
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            LogFailure(logger, ex.GetType().Name);
            queue.Failed(clock.GetUtcNow());
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Background publication failed ({ExceptionType}).")]
    private static partial void LogFailure(ILogger logger, string exceptionType);
}
