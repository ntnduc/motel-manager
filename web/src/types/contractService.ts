import type { Guid, ServiceCalculationMethod } from './common'

export interface ContractServiceDto {
  id: Guid
  name: string
  price: number
  calculationMethod: ServiceCalculationMethod
  isEnabled: boolean
  helperValue: number | null
  notes: string | null
}

export interface ContractServiceInput {
  name: string
  price: number
  calculationMethod: ServiceCalculationMethod
  isEnabled: boolean
  helperValue?: number | null
  notes?: string | null
}

export interface UpdateContractServiceRequest {
  id: Guid
  name: string
  price: number
  calculationMethod: ServiceCalculationMethod
  isEnabled: boolean
  helperValue?: number | null
  notes?: string | null
}

export interface ToggleContractServiceRequest {
  isEnabled: boolean
}

export interface UpdateContractServicePriceRequest {
  price: number
}
