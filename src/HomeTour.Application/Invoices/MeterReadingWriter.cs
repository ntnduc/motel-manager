using HomeTour.Application.Abstractions;
using HomeTour.Domain.Entities;
using HomeTour.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Application.Invoices;

/// <summary>
/// Writes the new meter reading of PER_UNIT_SIMPLE invoice lines back to ContractService.HelperValue
/// (spec 5.4). Call when an invoice leaves DRAFT, inside the caller's transaction; it only stages changes.
/// </summary>
public class MeterReadingWriter(IAppDbContext db)
{
    public async Task WriteAsync(IEnumerable<InvoiceItem> items, CancellationToken ct = default)
    {
        var meters = items
            .Where(i => i.CalculationMethod == ServiceCalculationMethod.PER_UNIT_SIMPLE
                        && i.ContractServiceId.HasValue && i.HelperValue.HasValue)
            .ToList();
        if (meters.Count == 0) return;

        var ids = meters.Select(i => i.ContractServiceId!.Value).Distinct().ToList();
        var services = await db.ContractServices.Where(s => ids.Contains(s.Id)).ToListAsync(ct);
        foreach (var item in meters)
        {
            var service = services.FirstOrDefault(s => s.Id == item.ContractServiceId);
            if (service is not null) service.HelperValue = item.HelperValue;
        }
    }
}
