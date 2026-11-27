namespace HomeTour.Application.Abstractions;

/// <summary>The user making the current request; UserId is null for jobs/seed.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }
    bool IsAuthenticated { get; }
}
