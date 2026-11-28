import type { DateOnly, Guid, RoomStatus } from './common'
import type { RoomAction } from './room'

export interface HomepagePropertyRef {
  id: Guid
  name: string
}

export interface HomepagePeriod {
  month: number
  year: number
}

export interface HomepageRoomStats {
  total: number
  occupied: number
  available: number
  maintenance: number
  pendingDeposit: number
  unavailable: number
  occupancyRate: number
}

export interface HomepageRevenue {
  expected: number
  collected: number
  outstanding: number
  collectionRate: number
}

export interface HomepageSummaryDto {
  properties: HomepagePropertyRef[]
  period: HomepagePeriod
  rooms: HomepageRoomStats
  tenantsCount: number
  revenue: HomepageRevenue
  overdueInvoiceCount: number
  expiringContractCount: number
}

export interface RoomFeedItemDto {
  roomId: Guid
  roomName: string
  propertyId: Guid
  propertyName: string
  status: RoomStatus
  rentAmount: number
  tenantName: string | null
  topAction: RoomAction | null
  pendingTaskCount: number
  hasOverdueAlert: boolean
}

export type HomepageAlertType = 'INVOICE_OVERDUE' | 'INVOICE_DUE_SOON' | 'CONTRACT_EXPIRING' | 'CONTRACT_PENDING'
export type HomepageAlertSeverity = 'critical' | 'warning' | 'info'

export interface HomepageAlertTarget {
  invoiceId: Guid | null
  contractId: Guid | null
}

export interface HomepageAlertDto {
  id: string
  type: HomepageAlertType | (string & {})
  severity: HomepageAlertSeverity | (string & {})
  title: string
  message: string
  roomId: Guid
  roomName: string
  propertyName: string
  amount: number | null
  date: DateOnly | null
  target: HomepageAlertTarget
}

export interface HomepageAlertsDto {
  items: HomepageAlertDto[]
  total: number
  counts: Record<string, number>
}
