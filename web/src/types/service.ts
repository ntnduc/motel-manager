import type { Guid, ServiceCalculationMethod } from './common'

export interface ServiceDto {
  id: Guid
  name: string
  calculationMethod: ServiceCalculationMethod
  icon: string
  defaultUnitName: string
  isDefaultSelected: boolean
  price: number
  ownerId: Guid | null
}
