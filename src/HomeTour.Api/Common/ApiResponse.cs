using HomeTour.Application.Common;

namespace HomeTour.Api.Common;

/// <summary>Standard response envelope: { code, success, message, data, errors }.</summary>
public class ApiResponse
{
    public int Code { get; init; }
    public bool Success { get; init; }
    public string Message { get; init; } = "";
    public object? Data { get; init; }
    public object? Errors { get; init; }

    public static ApiResponse Ok(object? data, string message = "Success") =>
        new() { Code = ErrorCodes.Success, Success = true, Message = message, Data = data };

    public static ApiResponse Fail(int code, string message, object? errors = null) =>
        new() { Code = code, Success = false, Message = message, Errors = errors };
}
