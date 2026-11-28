import type { Guid, PropertyRoomsStatus, ServiceCalculationMethod } from './common'

export interface PropertyServiceItem {
  id?: Guid | null
  isNew: boolean
  serviceId?: Guid | null
  name: string
  price: number
  calculationMethod: ServiceCalculationMethod
}

export interface PropertyRequest {
  id?: Guid | null
  name: string
  address: string
  provinceCode?: string | null
  districtCode?: string | null
  wardCode?: string | null
  latitude?: number | null
  longitude?: number | null
  defaultRoomRent: number
  numberFloor?: number | null
  totalRoom: number
  paymentDate?: number | null
  services: PropertyServiceItem[]
  removeServiceIds: Guid[]
}

export interface PropertyServiceDto {
  id: Guid
  serviceId: Guid
  name: string
  price: number
  calculationMethod: ServiceCalculationMethod
}

export interface PropertyDto {
  id: Guid
  name: string
  address: string
  fullAddress: string
  provinceCode: string | null
  districtCode: string | null
  wardCode: string | null
  latitude: number | null
  longitude: number | null
  defaultRoomRent: number
  numberFloor: number | null
  totalRoom: number
  paymentDate: number
  statusRooms: PropertyRoomsStatus
}

export interface PropertyDetailDto extends PropertyDto {
  services: PropertyServiceDto[]
}
