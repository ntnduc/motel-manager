namespace HomeTour.Application.Common.Exceptions;

public class NotFoundException(string message = "Không tìm thấy dữ liệu!")
    : AppException(message, 404, ErrorCodes.NotFound);
