import type { DateOnly, Guid } from './common'

export interface ContractClientDto {
  id: Guid
  clientId: Guid
  name: string
  phoneNumber: string
  isLandlordClient: boolean
  moveInDate: DateOnly | null
  moveOutDate: DateOnly | null
  isActiveInContract: boolean
}

export interface ContractClientInput {
  fullName: string
  phoneNumber: string
  email?: string | null
  idCardNumber?: string | null
  isLandlordClient: boolean
  moveInDate?: DateOnly | null
}

export interface AddContractClientRequest {
  contractId: Guid
  fullName: string
  phoneNumber: string
  email?: string | null
  idCardNumber?: string | null
  moveInDate?: DateOnly | null
}

export interface UpdateContractClientRequest {
  id: Guid
  fullName: string
  email?: string | null
  idCardNumber?: string | null
  moveInDate?: DateOnly | null
}

export interface MoveOutContractClientRequest {
  moveOutDate: DateOnly
}

export interface MoveInContractClientRequest {
  moveInDate: DateOnly
}
