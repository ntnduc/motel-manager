namespace HomeTour.Application.Reports;

public interface IReportService
{
    /// <summary>Last 12 months ending with the current one, oldest first.</summary>
    Task<IReadOnlyList<RevenueMonthDto>> GetRevenueAsync(Guid? propertyId, CancellationToken ct = default);
    Task<IReadOnlyList<OccupancyReportDto>> GetOccupancyAsync(Guid? propertyId, CancellationToken ct = default);
    Task<IReadOnlyList<DebtReportItemDto>> GetDebtsAsync(Guid? propertyId, CancellationToken ct = default);
}
