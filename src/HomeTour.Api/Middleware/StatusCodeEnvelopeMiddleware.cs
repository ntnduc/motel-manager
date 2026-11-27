using HomeTour.Api.Common;
using HomeTour.Application.Common;
using HomeTour.Application.Common.Exceptions;

namespace HomeTour.Api.Middleware;

/// <summary>Rewrites empty 401/403 responses (e.g. from the auth pipeline) into the envelope.</summary>
public class StatusCodeEnvelopeMiddleware(RequestDelegate next)
{
    public async Task Invoke(HttpContext context)
    {
        await next(context);

        if (context.Response.HasStarted || context.Response.ContentLength is > 0 || context.Response.ContentType is not null)
            return;

        var body = context.Response.StatusCode switch
        {
            StatusCodes.Status401Unauthorized => ApiResponse.Fail(ErrorCodes.Unauthorized, new UnauthorizedException().Message),
            StatusCodes.Status403Forbidden => ApiResponse.Fail(ErrorCodes.Forbidden, new ForbiddenException().Message),
            _ => null,
        };
        if (body is not null)
            await ExceptionMiddleware.WriteAsync(context, context.Response.StatusCode, body);
    }
}
