using Griffy.Application.Common;
using Griffy.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Api.Errors;

/// <summary>Maps known exceptions to ProblemDetails. Anything else becomes a generic 500 without internal details.</summary>
public sealed partial class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var result = exception switch
        {
            DomainValidationException validation => Results.ValidationProblem(
                validation.Errors.ToDictionary(e => e.Key, e => e.Value), title: "Dados inválidos."),
            NotFoundException notFound => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: notFound.Message),
            ConflictException conflict => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: conflict.Message),
            DbUpdateException => Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Conflito ao salvar: o registro já existe ou está em uso."),
            BadHttpRequestException bad => Results.Problem(statusCode: bad.StatusCode, title: "Requisição inválida."),
            _ => null,
        };

        if (result is null)
        {
            LogUnhandled(logger, exception.GetType().Name);
            return false;
        }

        await result.ExecuteAsync(httpContext);
        return true;
    }

    // Only the exception type is logged: messages may contain personal data.
    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception of type {ExceptionType}.")]
    private static partial void LogUnhandled(ILogger logger, string exceptionType);
}
