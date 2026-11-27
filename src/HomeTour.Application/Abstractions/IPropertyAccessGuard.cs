namespace HomeTour.Application.Abstractions;

public interface IPropertyAccessGuard
{
    /// <summary>Throws NotFound if the property is missing, Forbidden if it is not owned by the current user.</summary>
    Task EnsurePropertyAccessAsync(Guid propertyId, CancellationToken ct = default);
}
