namespace HomeTour.Application.Common.Exceptions;

public class UnauthorizedException(string message = "Bạn chưa đăng nhập hoặc phiên đăng nhập đã hết hạn")
    : AppException(message, 401, ErrorCodes.Unauthorized);
