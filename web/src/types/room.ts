import type { Guid, InvoiceStatus, RoomActionType, RoomStatus, ServiceCalculationMethod } from './common'

export interface RoomRequest {
  id?: Guid | null
  propertyId?: Guid | null
  name: string
  area?: number | null
  rentAmount: number
  maxOccupancy?: number | null
  floor?: number | null
  defaultDepositAmount: number
  defaultPaymentDueDay?: number | null
  description?: string | null
  isPrepaidRoom: boolean
  imageCollectionId?: Guid | null
  status?: RoomStatus | null
}

export interface RoomActionPayload {
  roomId: Guid
  contractId: Guid | null
  invoiceId: Guid | null
  invoiceStatus: InvoiceStatus | null
}

export interface RoomAction {
  type: RoomActionType
  label: string
  priority: number
  isUrgent: boolean
  severity: string | null
  payload: RoomActionPayload
}

export interface RoomDto {
  id: Guid
  propertyId: Guid
  propertyName: string
  name: string
  area: number | null
  rentAmount: number
  maxOccupancy: number | null
  status: RoomStatus
  floor: number | null
  defaultDepositAmount: number
  defaultPaymentDueDay: number
  description: string | null
  isPrepaidRoom: boolean
  imageCollectionId: Guid | null
  actions: RoomAction[]
  pendingTaskCount: number
  hasOverdueAlert: boolean
  overdueAlertMessage: string | null
  imageUrls: string[]
}

export interface RoomServiceDto {
  id: Guid
  serviceId: Guid | null
  name: string
  price: number
  calculationMethod: ServiceCalculationMethod
  isEnabled: boolean
  helperValue: number | null
}

export interface RoomPropertyRef {
  id: Guid
  name: string
}

export interface RoomServicesDto {
  room: RoomDto
  property: RoomPropertyRef
  services: RoomServiceDto[]
}

export interface RoomComboExtra {
  propertyId: Guid
  propertyName: string
  rentAmount: number
  status: RoomStatus
}
