using HomeTour.Domain.Enums;

namespace HomeTour.Application.Payments;

public record PaymentDto(
    Guid Id,
    Guid InvoiceId,
    Guid PropertyId,
    DateOnly PaymentDate,
    decimal Amount,
    PaymentType Type,
    string PaymentMethod,
    string? Notes,
    DateTime CreatedAt);
