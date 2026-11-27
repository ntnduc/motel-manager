namespace HomeTour.Application.Common.Exceptions;

/// <summary>Base for expected application errors mapped to HTTP responses by middleware (P1-07).</summary>
public abstract class AppException(string message, int statusCode, int code) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    // TODO(P1-07): placeholder app error codes; align with ErrorCodes.
    public int Code { get; } = code;
}
