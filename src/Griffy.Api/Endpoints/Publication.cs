using Griffy.Application.Publishing;

namespace Griffy.Api.Endpoints;

/// <summary>
/// Automatic publication after changes to public data (D2). A publication failure never undoes the saved change:
/// the response header tells the admin to retry from Configurações.
/// </summary>
internal static partial class Publication
{
    public const string HeaderName = "X-Griffy-Publication";

    public static async Task<IResult> AfterChangeAsync<T>(HttpContext context, T body, int statusCode = StatusCodes.Status200OK)
    {
        var publisher = context.RequestServices.GetRequiredService<ManifestPublisher>();
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Griffy.Publication");
        try
        {
            await publisher.PublishAsync(context.RequestAborted);
            context.Response.Headers[HeaderName] = "ok";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailure(logger, ex.GetType().Name);
            context.Response.Headers[HeaderName] = "failed";
        }

        return statusCode == StatusCodes.Status201Created ? Results.Json(body, statusCode: 201) : Results.Ok(body);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Automatic publication failed ({ExceptionType}).")]
    private static partial void LogFailure(ILogger logger, string exceptionType);
}
