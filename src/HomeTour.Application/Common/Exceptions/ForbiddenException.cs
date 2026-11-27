namespace HomeTour.Application.Common.Exceptions;

public class ForbiddenException(string message = "Bạn không có quyền truy cập tài sản này")
    : AppException(message, 403, ErrorCodes.Forbidden);
