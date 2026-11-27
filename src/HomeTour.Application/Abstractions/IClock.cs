namespace HomeTour.Application.Abstractions;

/// <summary>Time source; Now is UTC, Today is the calendar day in Asia/Ho_Chi_Minh.</summary>
public interface IClock
{
    DateTime Now { get; }
    DateOnly Today { get; }
}
