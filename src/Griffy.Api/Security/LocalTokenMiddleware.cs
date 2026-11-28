using System.Security.Cryptography;
using System.Text;

namespace Griffy.Api.Security;

/// <summary>
/// Rejects any request without the local token, so that no website open in the browser can drive the local API.
/// CORS preflight requests are answered by the CORS middleware before this one runs.
/// </summary>
public sealed class LocalTokenMiddleware(RequestDelegate next, byte[] expectedToken)
{
    public const string HeaderName = "X-Griffy-Token";

    public Task InvokeAsync(HttpContext context)
    {
        var provided = context.Request.Headers[HeaderName].ToString();
        if (provided.Length > 0 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), expectedToken))
        {
            return next(context);
        }

        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Token local ausente ou inválido.")
            .ExecuteAsync(context);
    }
}
