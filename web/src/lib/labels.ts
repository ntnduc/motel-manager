import type {
  ChangeType,
  ContractStatus,
  InvoiceItemType,
  InvoiceStatus,
  PaymentType,
  PropertyRoomsStatus,
  RoomStatus,
  ServiceCalculationMethod,
} from '@/types/common'

export interface LabelInfo {
  label: string
  /** Tailwind classes for a badge (background, text, border). */
  badge: string
}

const gray = 'border-transparent bg-gray-100 text-gray-700'
const green = 'border-transparent bg-green-100 text-green-800'
const blue = 'border-transparent bg-blue-100 text-blue-800'
const amber = 'border-transparent bg-amber-100 text-amber-800'
const red = 'border-transparent bg-red-100 text-red-800'
const orange = 'border-transparent bg-orange-100 text-orange-800'
const purple = 'border-transparent bg-purple-100 text-purple-800'

export const roomStatusInfo: Record<RoomStatus, LabelInfo> = {
  AVAILABLE: { label: 'Trống', badge: green },
  OCCUPIED: { label: 'Đã thuê', badge: blue },
  MAINTENANCE: { label: 'Bảo trì', badge: orange },
  PENDING_DEPOSIT: { label: 'Chờ cọc/thanh toán', badge: amber },
  UNAVAILABLE: { label: 'Không khả dụng', badge: gray },
}

export const contractStatusInfo: Record<ContractStatus, LabelInfo> = {
  DRAFT: { label: 'Nháp', badge: gray },
  WAITING_PAYMENT_INVOICE: { label: 'Chờ thanh toán hóa đơn đầu', badge: amber },
  PENDING_START: { label: 'Chờ bắt đầu', badge: purple },
  ACTIVE: { label: 'Đang hiệu lực', badge: green },
  ENDED: { label: 'Đã kết thúc', badge: gray },
  TERMINATED_EARLY: { label: 'Chấm dứt sớm', badge: red },
  EXPIRED: { label: 'Hết hạn (còn nợ)', badge: orange },
}

export const invoiceStatusInfo: Record<InvoiceStatus, LabelInfo> = {
  DRAFT: { label: 'Nháp', badge: gray },
  PENDING: { label: 'Chờ thanh toán', badge: amber },
  PARTIALLY_PAID: { label: 'Thanh toán một phần', badge: blue },
  PAID: { label: 'Đã thanh toán', badge: green },
  OVERDUE: { label: 'Quá hạn', badge: red },
  CANCELLED: { label: 'Đã hủy', badge: gray },
}

export const propertyRoomsStatusInfo: Record<PropertyRoomsStatus, LabelInfo> = {
  EMPTY: { label: 'Chưa có phòng', badge: gray },
  FULL: { label: 'Đã đầy', badge: blue },
  PARTIAL: { label: 'Còn phòng trống', badge: green },
}

export const invoiceItemTypeInfo: Record<InvoiceItemType, LabelInfo> = {
  ROOM_RENT: { label: 'Tiền phòng', badge: blue },
  DEPOSIT_CONTRACT: { label: 'Tiền cọc', badge: purple },
  SERVICE_FEE: { label: 'Phí dịch vụ', badge: amber },
  OTHER: { label: 'Khác', badge: gray },
}

export const serviceCalculationMethodInfo: Record<ServiceCalculationMethod, LabelInfo> = {
  FIXED_PER_ROOM: { label: 'Cố định theo phòng', badge: blue },
  FIXED_PER_PERSON: { label: 'Cố định theo người', badge: blue },
  FIXED_PER_NUMBER: { label: 'Cố định theo số lượng', badge: blue },
  PER_UNIT_SIMPLE: { label: 'Theo chỉ số (đơn giá)', badge: amber },
  FREE: { label: 'Miễn phí', badge: green },
  PER_UNIT_TIERED: { label: 'Theo bậc thang', badge: gray },
}

export const paymentTypeInfo: Record<PaymentType, LabelInfo> = {
  IN: { label: 'Thu', badge: green },
  OUT: { label: 'Chi', badge: red },
}

export const paymentMethodInfo: Record<string, LabelInfo> = {
  CASH: { label: 'Tiền mặt', badge: green },
  BANK_TRANSFER: { label: 'Chuyển khoản', badge: blue },
  E_WALLET: { label: 'Ví điện tử', badge: purple },
  OTHER: { label: 'Khác', badge: gray },
}

export const changeTypeInfo: Record<ChangeType, LabelInfo> = {
  CREATE: { label: 'Tạo hợp đồng', badge: green },
  UPDATE: { label: 'Cập nhật', badge: blue },
  STATUS_CHANGE: { label: 'Đổi trạng thái', badge: amber },
  TERMINATE: { label: 'Chấm dứt', badge: red },
  EXTEND: { label: 'Gia hạn', badge: purple },
  INVOICE_CANCEL: { label: 'Hủy hóa đơn', badge: gray },
}

export const alertSeverityInfo: Record<string, LabelInfo> = {
  critical: { label: 'Nghiêm trọng', badge: red },
  warning: { label: 'Cảnh báo', badge: amber },
  info: { label: 'Thông tin', badge: blue },
}

export const unknownInfo = (value: string): LabelInfo => ({ label: value, badge: gray })

/** Which enum a StatusBadge renders. */
export type StatusKind =
  | 'room'
  | 'contract'
  | 'invoice'
  | 'propertyRooms'
  | 'invoiceItemType'
  | 'calculationMethod'
  | 'paymentType'
  | 'paymentMethod'
  | 'changeType'
  | 'alertSeverity'

const tables: Record<StatusKind, Record<string, LabelInfo>> = {
  room: roomStatusInfo,
  contract: contractStatusInfo,
  invoice: invoiceStatusInfo,
  propertyRooms: propertyRoomsStatusInfo,
  invoiceItemType: invoiceItemTypeInfo,
  calculationMethod: serviceCalculationMethodInfo,
  paymentType: paymentTypeInfo,
  paymentMethod: paymentMethodInfo,
  changeType: changeTypeInfo,
  alertSeverity: alertSeverityInfo,
}

export function getLabelInfo(kind: StatusKind, value: string): LabelInfo {
  return tables[kind][value] ?? unknownInfo(value)
}
