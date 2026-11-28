import type { DateOnly, Guid } from './common'

export interface RevenueMonthDto {
  month: number
  year: number
  expected: number
  collected: number
  outstanding: number
}

export interface OccupancyReportDto {
  propertyId: Guid
  propertyName: string
  total: number
  occupied: number
  available: number
  maintenance: number
  pendingDeposit: number
  unavailable: number
  occupancyRate: number
}

export interface DebtAgingDto {
  days0To30: number
  days31To60: number
  over60: number
}

export interface DebtInvoiceDto {
  id: Guid
  code: string
  dueDate: DateOnly
  remainingAmount: number
  daysOverdue: number
}

export interface DebtReportItemDto {
  roomId: Guid
  roomName: string
  propertyId: Guid
  propertyName: string
  contractId: Guid
  contractCode: string
  tenantName: string | null
  totalOutstanding: number
  aging: DebtAgingDto
  invoices: DebtInvoiceDto[]
}
