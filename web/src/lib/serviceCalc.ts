import type { InvoiceItemDto } from '@/types/invoice'
import type { ServiceCalculationMethod } from '@/types/common'

// Mirrors HomeTour.Domain.Rules.ServiceAmountCalculator (spec 5.4). Preview only: the server total wins.

export const METER_READING_ERROR = 'Chỉ số mới phải lớn hơn hoặc bằng chỉ số cũ'

export interface ServiceAmountResult {
  amount: number
  error: string | null
}

/** VND has no decimals: round half away from zero. */
export function roundMoney(x: number): number {
  return Math.sign(x) * Math.round(Math.abs(x))
}

export function calculateServiceAmount(
  method: ServiceCalculationMethod,
  price: number,
  helperValue: number | null | undefined,
  oldReading: number | null | undefined,
): ServiceAmountResult {
  const helper = helperValue ?? 0
  switch (method) {
    case 'FIXED_PER_ROOM':
      return { amount: roundMoney(price), error: null }
    case 'FIXED_PER_PERSON':
    case 'FIXED_PER_NUMBER':
      return { amount: roundMoney(price * helper), error: null }
    case 'PER_UNIT_SIMPLE': {
      const old = oldReading ?? 0
      if (helper < old) return { amount: 0, error: METER_READING_ERROR }
      return { amount: roundMoney(price * (helper - old)), error: null }
    }
    case 'FREE':
      return { amount: 0, error: null }
    default:
      // PER_UNIT_TIERED is not defined in spec 5.4: keep the server-provided amount.
      return { amount: 0, error: null }
  }
}

/** Carried-debt line added by the server (OTHER "Nợ hóa đơn: {code}"). */
export function isCarriedDebtItem(item: Pick<InvoiceItemDto, 'type' | 'name'>): boolean {
  return item.type === 'OTHER' && item.name.startsWith('Nợ hóa đơn')
}

/** Label of the helper input per calculation method. */
export function helperLabel(method: ServiceCalculationMethod | null): string | null {
  switch (method) {
    case 'FIXED_PER_PERSON':
      return 'Số người'
    case 'FIXED_PER_NUMBER':
      return 'Số lượng'
    case 'PER_UNIT_SIMPLE':
      return 'Chỉ số mới'
    default:
      return null
  }
}
