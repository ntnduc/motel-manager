import type { DateOnly, DateTimeString, Guid, PaymentType } from './common'

export interface PaymentDto {
  id: Guid
  invoiceId: Guid
  propertyId: Guid
  paymentDate: DateOnly
  amount: number
  type: PaymentType
  paymentMethod: string
  notes: string | null
  createdAt: DateTimeString
}

/** PATCH /api/invoice/payment body (spec 7.4). */
export interface RecordPaymentRequest {
  id: Guid
  paidAmount: number
  isCarryOver?: boolean
  paymentMethod?: string | null
  notes?: string | null
}
