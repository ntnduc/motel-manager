using HomeTour.Domain.Enums;

namespace HomeTour.Domain.Constants;

public static class StatusGroups
{
    public static readonly IReadOnlyList<RoomStatus> RENTABLE_ROOM_STATUSES =
        [RoomStatus.AVAILABLE, RoomStatus.OCCUPIED, RoomStatus.PENDING_DEPOSIT];

    public static readonly IReadOnlyList<ContractStatus> SLOT_BLOCKING_CONTRACT_STATUSES =
        [ContractStatus.DRAFT, ContractStatus.PENDING_START, ContractStatus.WAITING_PAYMENT_INVOICE, ContractStatus.ACTIVE];

    public static readonly IReadOnlyList<ContractStatus> DEACTIVATABLE_CONTRACT_STATUSES =
        [ContractStatus.ACTIVE, ContractStatus.PENDING_START, ContractStatus.WAITING_PAYMENT_INVOICE, ContractStatus.EXPIRED];

    public static readonly IReadOnlyList<InvoiceStatus> DEBT_INVOICE_STATUSES =
        [InvoiceStatus.PENDING, InvoiceStatus.PARTIALLY_PAID, InvoiceStatus.OVERDUE];

    // DRAFT is additionally payable only inside the contract confirm-payment flow.
    public static readonly IReadOnlyList<InvoiceStatus> PAYABLE_INVOICE_STATUSES =
        [InvoiceStatus.PENDING, InvoiceStatus.PARTIALLY_PAID, InvoiceStatus.OVERDUE];

    public static readonly IReadOnlyList<InvoiceStatus> CANCELLABLE_INVOICE_STATUSES =
        [InvoiceStatus.DRAFT, InvoiceStatus.PENDING];
}
