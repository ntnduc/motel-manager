import { parseDateOnly } from '@/lib/format'
import type { InvoiceStatus } from '@/types/common'

const PAYABLE: InvoiceStatus[] = ['PENDING', 'PARTIALLY_PAID', 'OVERDUE']

export const canPay = (status: InvoiceStatus) => PAYABLE.includes(status)
export const canCancel = (status: InvoiceStatus) => status === 'DRAFT' || status === 'PENDING'

/** Days past due for OVERDUE or payable invoices; 0 when not late. */
export function daysLate(status: InvoiceStatus, dueDate: string): number {
  if (!PAYABLE.includes(status)) return 0
  const due = parseDateOnly(dueDate)
  if (!due) return 0
  const now = new Date()
  const today = new Date(now.getFullYear(), now.getMonth(), now.getDate())
  const diff = Math.round((today.getTime() - due.getTime()) / 86400000)
  return diff > 0 ? diff : status === 'OVERDUE' ? 1 : 0
}
