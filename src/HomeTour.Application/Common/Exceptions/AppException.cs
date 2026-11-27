namespace HomeTour.Application.Common.Exceptions;

/// <summary>Base for expected application errors mapped to HTTP responses by middleware.</summary>
public abstract class AppException(string message, int statusCode, int code) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public int Code { get; } = code;

    /// <summary>Optional structured payload returned in the envelope's errors field.</summary>
    public virtual object? Errors => null;
}
