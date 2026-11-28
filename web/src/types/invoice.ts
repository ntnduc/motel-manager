import type {
  ContractStatus,
  DateOnly,
  DateTimeString,
  Guid,
  InvoiceItemType,
  InvoiceStatus,
  PaymentType,
  ServiceCalculationMethod,
} from './common'

export interface InvoiceItemDto {
  id: Guid | null
  name: string
  amount: number
  type: InvoiceItemType
  contractServiceId: Guid | null
  calculationMethod: ServiceCalculationMethod | null
  price: number | null
  helperValue: number | null
  oldHelperValue: number | null
}

export interface CreateInvoiceRequest {
  contractId: Guid
  roomId: Guid
  propertyId: Guid
  billingPeriodStart: DateOnly
  billingPeriodEnd: DateOnly
  dueDate: DateOnly
  invoiceItems: InvoiceItemDto[]
  notes?: string | null
  isPassPreInvoice?: boolean
  saveAsDraft?: boolean
}

export interface UpdateInvoiceItemInput {
  id: Guid
  amount?: number | null
  helperValue?: number | null
}

export interface UpdateInvoiceItemsRequest {
  id: Guid
  invoiceItems: UpdateInvoiceItemInput[]
}

export interface CancelInvoiceRequest {
  id: Guid
  reason?: string | null
}

export interface InvoiceCreatedDto {
  id: Guid
  code: string
  contractId: Guid
  roomId: Guid
  propertyId: Guid
  status: InvoiceStatus
  billingPeriodStart: DateOnly
  billingPeriodEnd: DateOnly
  dueDate: DateOnly
  totalAmount: number
  paidAmount: number
  remainingAmount: number
  preInvoiceId: Guid | null
  notes: string | null
  invoiceItems: InvoiceItemDto[]
}

export interface InvoiceListItemDto {
  id: Guid
  code: string
  contractId: Guid
  contractCode: string
  roomId: Guid
  roomName: string
  propertyId: Guid
  status: InvoiceStatus
  billingPeriodStart: DateOnly
  billingPeriodEnd: DateOnly
  dueDate: DateOnly
  totalAmount: number
  paidAmount: number
  remainingAmount: number
  createdAt: DateTimeString
}

export interface InvoiceContractDto {
  id: Guid
  code: string
  status: ContractStatus
  startDate: DateOnly
  endDate: DateOnly | null
}

export interface InvoiceTenantDto {
  id: Guid
  clientId: Guid
  name: string
  phoneNumber: string
  isLandlordClient: boolean
  isActiveInContract: boolean
}

export interface InvoiceRoomDto {
  id: Guid
  name: string
}

export interface InvoicePropertyDto {
  id: Guid
  name: string
  address: string
}

export interface InvoicePaymentDto {
  id: Guid
  paymentDate: DateOnly
  amount: number
  type: PaymentType
  paymentMethod: string
  notes: string | null
  createdAt: DateTimeString
}

export interface InvoiceDetailDto {
  id: Guid
  code: string
  status: InvoiceStatus
  billingPeriodStart: DateOnly
  billingPeriodEnd: DateOnly
  dueDate: DateOnly
  totalAmount: number
  paidAmount: number
  remainingAmount: number
  carriedOverAmount: number
  preInvoiceId: Guid | null
  notes: string | null
  createdAt: DateTimeString
  contract: InvoiceContractDto
  tenants: InvoiceTenantDto[]
  room: InvoiceRoomDto
  property: InvoicePropertyDto
  invoiceItems: InvoiceItemDto[]
  payments: InvoicePaymentDto[]
}

export interface InvoiceDraftDto {
  contractId: Guid
  roomId: Guid
  propertyId: Guid
  billingPeriodStart: DateOnly
  billingPeriodEnd: DateOnly
  dueDate: DateOnly
  totalAmount: number
  invoiceItems: InvoiceItemDto[]
}
