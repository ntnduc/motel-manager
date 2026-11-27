namespace HomeTour.Application.Common;

/// <summary>Application error codes used in the response envelope.</summary>
public static class ErrorCodes
{
    public const int Success = 0;
    public const int ValidationError = 1001;
    public const int BusinessError = 1002;
    public const int Unauthorized = 1003;
    public const int Forbidden = 1004;
    public const int NotFound = 1005;
    public const int ServerError = 1500;
}
