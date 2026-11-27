namespace HomeTour.Application.Common.Exceptions;

/// <summary>Conflict (HTTP 409). The brief defines no conflict code, so BUSINESS_ERROR (1002) is used.</summary>
public class ConflictException(string message, object? errors = null)
    : AppException(message, 409, ErrorCodes.BusinessError)
{
    public override object? Errors { get; } = errors;
}
