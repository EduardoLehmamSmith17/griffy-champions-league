using System.Diagnostics;
using Griffy.Application.Common;
using Griffy.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Api.Errors;

/// <summary>
/// Error response model (all endpoints):
/// - The log keeps every detail (exception, stack, path, reference) for audit and diagnosis.
/// - The client receives ProblemDetails with a friendly pt-BR <c>title</c>, a guiding <c>detail</c>, a stable
///   <c>code</c> (mapped to messages in packages/contracts) and a <c>reference</c> the user can report to support.
/// Internal details (exception messages, stack traces, SQL) are never sent to the client.
/// </summary>
public sealed partial class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var reference = ErrorReference.For(httpContext);
        var path = httpContext.Request.Path.Value ?? string.Empty;
        IResult result;

        switch (exception)
        {
            case DomainValidationException validation:
                var fields = string.Join(",", validation.Errors.Keys);
                LogValidation(logger, reference, path, fields);

                result = TypedResults.ValidationProblem(
                    validation.Errors.ToDictionary(e => e.Key, e => e.Value),
                    title: ErrorCatalog.ValidationTitle,
                    detail: ErrorCatalog.ValidationDetail,
                    extensions: Extensions(ErrorCatalog.Validation, reference));
                break;
            case NotFoundException notFound:
                LogHandled(logger, reference, path, nameof(NotFoundException), notFound.Message);
                result = Problem(StatusCodes.Status404NotFound, notFound.Message, ErrorCatalog.NotFoundDetail, ErrorCatalog.NotFound, reference);
                break;
            case ConflictException conflict:
                LogHandled(logger, reference, path, nameof(ConflictException), conflict.Message);
                result = Problem(StatusCodes.Status409Conflict, conflict.Message, ErrorCatalog.ConflictDetail, ErrorCatalog.Conflict, reference);
                break;
            case UnavailableException unavailable:
                LogHandled(logger, reference, path, nameof(UnavailableException), unavailable.Message);
                result = Problem(StatusCodes.Status503ServiceUnavailable, unavailable.Message, ErrorCatalog.UnavailableDetail, ErrorCatalog.Unavailable, reference);
                break;
            case DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: "23505" } unique } when unique.ConstraintName is
                Griffy.Domain.Competition.ParticipationClaim.OneActivePerModalityIndex or "PK_participation_claims":
                // R9: two registrations at the same time; the database let only one through (D21).
                LogHandled(logger, reference, path, "ParticipationRace", unique.ConstraintName ?? string.Empty);
                result = Problem(StatusCodes.Status409Conflict,
                    "R1: esta pessoa acabou de entrar em outra competição da mesma modalidade. Atualize a tela e confira.",
                    ErrorCatalog.ConflictDetail, ErrorCatalog.Conflict, reference);
                break;
            case DbUpdateException dbUpdate:
                LogUnexpected(logger, dbUpdate, reference, path);
                result = Problem(StatusCodes.Status409Conflict, ErrorCatalog.ConflictTitle, ErrorCatalog.ConflictDetail, ErrorCatalog.Conflict, reference);
                break;
            case BadHttpRequestException bad:
                LogHandled(logger, reference, path, nameof(BadHttpRequestException), bad.Message);
                result = Problem(bad.StatusCode, ErrorCatalog.BadRequestTitle, ErrorCatalog.BadRequestDetail, ErrorCatalog.BadRequest, reference);
                break;
            default:
                LogUnexpected(logger, exception, reference, path);
                result = Problem(StatusCodes.Status500InternalServerError, ErrorCatalog.UnexpectedTitle,
                    ErrorCatalog.UnexpectedDetail(reference), ErrorCatalog.Unexpected, reference);
                break;
        }

        await result.ExecuteAsync(httpContext);
        return true;
    }

    private static ProblemHttpResult Problem(int status, string title, string detail, string code, string reference) =>
        TypedResults.Problem(statusCode: status, title: title, detail: detail, extensions: Extensions(code, reference));

    private static Dictionary<string, object?> Extensions(string code, string reference) =>
        new() { ["code"] = code, ["reference"] = reference };

    [LoggerMessage(Level = LogLevel.Information, Message = "Validation failed [{Reference}] {Path}: fields {Fields}")]
    private static partial void LogValidation(ILogger logger, string reference, string path, string fields);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Handled {ExceptionType} [{Reference}] {Path}: {Detail}")]
    private static partial void LogHandled(ILogger logger, string reference, string path, string exceptionType, string detail);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error [{Reference}] {Path}")]
    private static partial void LogUnexpected(ILogger logger, Exception exception, string reference, string path);
}

/// <summary>Short reference shown to the user and written to the log (derived from the trace id).</summary>
public static class ErrorReference
{
    public static string For(HttpContext context)
    {
        var trace = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
        var compact = new string(trace.Where(char.IsLetterOrDigit).ToArray());
        return ("GCL-" + (compact.Length >= 8 ? compact[..8] : compact)).ToUpperInvariant();
    }
}

/// <summary>
/// Friendly pt-BR texts and stable codes. The codes are mirrored in packages/contracts (messages.ts),
/// so the admin can show the same guidance even when the response body is missing.
/// </summary>
public static class ErrorCatalog
{
    public const string Validation = "validation_failed";
    public const string NotFound = "not_found";
    public const string Conflict = "conflict";
    public const string BadRequest = "bad_request";
    public const string Unauthorized = "unauthorized";
    public const string Unexpected = "unexpected_error";
    public const string TooManyRequests = "too_many_requests";
    public const string Unavailable = "unavailable";

    public const string TooManyRequestsTitle = "Muitas solicitações em pouco tempo.";
    public const string TooManyRequestsDetail = "Aguarde um minuto e tente de novo.";

    public const string ValidationTitle = "Alguns dados precisam de ajuste.";
    public const string ValidationDetail = "Revise os campos destacados e tente novamente.";
    public const string NotFoundDetail = "O item pode ter sido removido. Atualize a página e tente de novo.";
    public const string ConflictTitle = "Não foi possível salvar: os dados entram em conflito com um registro existente.";
    public const string ConflictDetail = "Confira se o item já existe ou se está em uso e tente novamente.";
    public const string UnavailableDetail = "Confira se o serviço está ligado e tente de novo.";
    public const string BadRequestTitle = "Não conseguimos entender a solicitação.";
    public const string BadRequestDetail = "Atualize a página e tente novamente.";
    public const string UnauthorizedTitle = "Acesso não autorizado.";
    public const string UnauthorizedDetail = "Confira o token local em Configurações.";
    public const string UnexpectedTitle = "Algo deu errado do nosso lado.";

    public static string UnexpectedDetail(string reference) =>
        $"Tente novamente em instantes. Se o problema continuar, entre em contato com o suporte informando o código {reference}.";
}
