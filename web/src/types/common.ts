// Mirrors HomeTour.Api ApiResponse envelope and HomeTour.Application.Common types.

export const ErrorCodes = {
  Success: 0,
  ValidationError: 1001,
  BusinessError: 1002,
  Unauthorized: 1003,
  Forbidden: 1004,
  NotFound: 1005,
  ServerError: 1500,
} as const

export interface ApiEnvelope<T = unknown> {
  code: number
  success: boolean
  message: string
  data: T
  errors: unknown
}

export interface Paged<T> {
  items: T[]
  total: number
  limit: number
  offset: number
}

export interface ComboItem<TExtra = unknown> {
  label: string
  value: string
  extra?: TExtra
}

export interface PagingParams {
  limit?: number
  offset?: number
  globalKey?: string
  filters?: Record<string, string | number | boolean | null | undefined>
  sort?: Record<string, 'ASC' | 'DESC'>
}

/** DateOnly serialized as yyyy-MM-dd. */
export type DateOnly = string
/** DateTime serialized as ISO 8601. */
export type DateTimeString = string
export type Guid = string

export type RoomStatus = 'AVAILABLE' | 'OCCUPIED' | 'MAINTENANCE' | 'PENDING_DEPOSIT' | 'UNAVAILABLE'
export type ContractStatus =
  | 'DRAFT'
  | 'WAITING_PAYMENT_INVOICE'
  | 'PENDING_START'
  | 'ACTIVE'
  | 'ENDED'
  | 'TERMINATED_EARLY'
  | 'EXPIRED'
export type InvoiceStatus = 'DRAFT' | 'PENDING' | 'PARTIALLY_PAID' | 'PAID' | 'OVERDUE' | 'CANCELLED'
export type InvoiceItemType = 'ROOM_RENT' | 'DEPOSIT_CONTRACT' | 'SERVICE_FEE' | 'OTHER'
export type ServiceCalculationMethod =
  | 'FIXED_PER_ROOM'
  | 'FIXED_PER_PERSON'
  | 'FIXED_PER_NUMBER'
  | 'PER_UNIT_SIMPLE'
  | 'FREE'
  | 'PER_UNIT_TIERED'
export type PropertyRoomsStatus = 'EMPTY' | 'FULL' | 'PARTIAL'
export type PaymentType = 'IN' | 'OUT'
export type PaymentMethod = 'CASH' | 'BANK_TRANSFER' | 'E_WALLET' | 'OTHER' | (string & {})
export type ChangeType = 'CREATE' | 'UPDATE' | 'STATUS_CHANGE' | 'TERMINATE' | 'EXTEND' | 'INVOICE_CANCEL'
export type ChangeActor = 'USER' | 'SYSTEM'
export type RoomActionType =
  | 'INVOICE_PAYMENT'
  | 'CREATE_INVOICE'
  | 'CONFIRM_CONTRACT'
  | 'CONFIRM_PAYMENT'
  | 'RENEW_CONTRACT'
  | 'CREATE_CONTRACT'
  | 'VIEW_CONTRACT'
  | 'TERMINATE_CONTRACT'
