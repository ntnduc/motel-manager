namespace HomeTour.Application.Common.Exceptions;

/// <summary>Business rule violation (HTTP 400, code 1002).</summary>
public class BusinessException(string message) : AppException(message, 400, ErrorCodes.BusinessError);
