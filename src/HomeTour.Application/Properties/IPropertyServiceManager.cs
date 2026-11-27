namespace HomeTour.Application.Properties;

public interface IPropertyServiceManager
{
    /// <summary>
    /// Applies service items and removals to a property. Does not save: the caller owns the
    /// transaction and calls SaveChanges.
    /// </summary>
    Task CreateOrUpdateAsync(IReadOnlyCollection<PropertyServiceItem> items, Guid propertyId,
        IReadOnlyCollection<Guid>? removeIds, CancellationToken ct = default);
}
