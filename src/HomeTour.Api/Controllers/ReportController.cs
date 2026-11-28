using HomeTour.Application.Reports;
using Microsoft.AspNetCore.Mvc;

namespace HomeTour.Api.Controllers;

[ApiController]
[Route("api/report")]
public class ReportController(IReportService reports) : ControllerBase
{
    [HttpGet("revenue")]
    public Task<IReadOnlyList<RevenueMonthDto>> Revenue([FromQuery] Guid? propertyId, CancellationToken ct) =>
        reports.GetRevenueAsync(propertyId, ct);

    [HttpGet("occupancy")]
    public Task<IReadOnlyList<OccupancyReportDto>> Occupancy([FromQuery] Guid? propertyId, CancellationToken ct) =>
        reports.GetOccupancyAsync(propertyId, ct);

    [HttpGet("debts")]
    public Task<IReadOnlyList<DebtReportItemDto>> Debts([FromQuery] Guid? propertyId, CancellationToken ct) =>
        reports.GetDebtsAsync(propertyId, ct);
}
