using System.Text.Json;
using HomeTour.Api.Common;
using HomeTour.Application.Common;
using HomeTour.Application.Common.Exceptions;

namespace HomeTour.Api.Middleware;

/// <summary>Maps AppException and unhandled exceptions to the response envelope.</summary>
public class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger, IHostEnvironment env)
{
    public const string GenericServerMessage = "Đã có lỗi xảy ra, vui lòng thử lại sau.";

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            ApiResponse body;
            int status;
            if (ex is AppException app)
            {
                status = app.StatusCode;
                body = ApiResponse.Fail(app.Code, app.Message, app.Errors);
            }
            else
            {
                logger.LogError(ex, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
                status = StatusCodes.Status500InternalServerError;
                // Details only in Development; never a stack trace.
                object? errors = env.IsDevelopment() ? new { exception = ex.GetType().Name, detail = ex.Message } : null;
                body = ApiResponse.Fail(ErrorCodes.ServerError, GenericServerMessage, errors);
            }

            await WriteAsync(context, status, body);
        }
    }

    public static Task WriteAsync(HttpContext context, int status, ApiResponse body)
    {
        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        return context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions));
    }
}
