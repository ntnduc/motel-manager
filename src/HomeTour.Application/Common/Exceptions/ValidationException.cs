namespace HomeTour.Application.Common.Exceptions;

/// <summary>Validation failure (HTTP 400, code 1001) carrying field errors keyed by camelCase field name.</summary>
public class ValidationException(IDictionary<string, string[]> fieldErrors, string message = "Dữ liệu không hợp lệ")
    : AppException(message, 400, ErrorCodes.ValidationError)
{
    public IDictionary<string, string[]> FieldErrors { get; } = fieldErrors;

    public override object? Errors => FieldErrors;
}
