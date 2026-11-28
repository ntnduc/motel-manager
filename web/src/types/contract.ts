import type {
  ChangeActor,
  ChangeType,
  ContractStatus,
  DateOnly,
  DateTimeString,
  Guid,
  InvoiceStatus,
} from './common'
import type { ContractClientDto, ContractClientInput } from './contractClient'
import type { ContractServiceDto, ContractServiceInput } from './contractService'

export interface CreateContractRequest {
  propertyId: Guid
  roomId: Guid
  startDate: DateOnly
  endDate?: DateOnly | null
  rentAmountAgreed: number
  depositAmountPaid?: number | null
  partnerClientCount?: number | null
  paymentDueDay: number
  contractScanURL?: string | null
  notes?: string | null
  isPrepaidRoom?: boolean | null
  carryDebtToNextInvoice: boolean
  contractClient: ContractClientInput[]
  contractServices: ContractServiceInput[]
}

export interface RenewContractRequest {
  newEndDate?: DateOnly | null
  rentAmountAgreed?: number | null
}

export interface ActivateContractRequest {
  reason?: string | null
}

export interface ConfirmContractPaymentRequest {
  paidAmount?: number | null
  isCarryOver: boolean
  paymentMethod?: string | null
  notes?: string | null
}

export interface CancelPreInvoiceRequest {
  reason: string
}

export interface DeactivateContractRequest {
  reason: string
  status?: ContractStatus | null
  terminationDate?: DateOnly | null
}

export interface UpdateContractRequest {
  id: Guid
  notes?: string | null
  contractScanURL?: string | null
  rentAmountAgreed?: number | null
  depositAmountPaid?: number | null
  paymentDueDay?: number | null
  startDate?: DateOnly | null
  endDate?: DateOnly | null
}

export interface ContractInvoiceDto {
  id: Guid
  code: string
  status: InvoiceStatus
  billingPeriodStart: DateOnly
  billingPeriodEnd: DateOnly
  dueDate: DateOnly
  totalAmount: number
  paidAmount: number
  remainingAmount: number
}

export interface ContractDetailDto {
  id: Guid
  propertyId: Guid
  code: string
  roomId: Guid
  roomName: string
  partnerClientCount: number
  startDate: DateOnly
  endDate: DateOnly | null
  rentAmountAgreed: number
  depositAmountPaid: number
  paymentDueDay: number
  contractScanURL: string | null
  isPrepaidRoom: boolean
  status: ContractStatus
  notes: string | null
  carryDebtToNextInvoice: boolean
  clients: ContractClientDto[]
  services: ContractServiceDto[]
  invoices: ContractInvoiceDto[]
  preInvoiceId: Guid | null
}

export interface ContractListItemDto {
  id: Guid
  propertyId: Guid
  code: string
  roomId: Guid
  roomName: string
  status: ContractStatus
  startDate: DateOnly
  endDate: DateOnly | null
  rentAmountAgreed: number
  depositAmountPaid: number
  primaryTenantName: string | null
  createdAt: DateTimeString
}

export interface ContractChangeDetailDto {
  id: Guid
  field: string
  oldValue: string | null
  newValue: string | null
}

export interface ContractChangeLogDto {
  id: Guid
  changeType: ChangeType
  changeReason: string
  metadata: string | null
  actor: ChangeActor
  createdAt: DateTimeString
  details: ContractChangeDetailDto[]
}
