const moneyFormatter = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 })
const pad = (n: number) => String(n).padStart(2, '0')

/** 1234567 -> "1.234.567 đ" */
export function formatMoney(value: number | null | undefined): string {
  return `${moneyFormatter.format(value ?? 0)} đ`
}

export function formatNumber(value: number | null | undefined): string {
  return moneyFormatter.format(value ?? 0)
}

/** Parses a DateOnly "yyyy-MM-dd" (or ISO datetime) into a local Date without timezone shift. */
export function parseDateOnly(value: string | null | undefined): Date | null {
  if (!value) return null
  const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(value)
  if (!m) return null
  return new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]))
}

/** Date -> "yyyy-MM-dd" in local time (for DateOnly request fields). */
export function toDateOnly(date: Date): string {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

export function todayDateOnly(): string {
  return toDateOnly(new Date())
}

/** "yyyy-MM-dd" or ISO datetime -> "dd/MM/yyyy" */
export function formatDate(value: string | Date | null | undefined): string {
  if (!value) return ''
  const d = value instanceof Date ? value : value.length > 10 ? new Date(value) : parseDateOnly(value)
  if (!d || Number.isNaN(d.getTime())) return ''
  return `${pad(d.getDate())}/${pad(d.getMonth() + 1)}/${d.getFullYear()}`
}

/** ISO datetime -> "dd/MM/yyyy HH:mm" */
export function formatDateTime(value: string | null | undefined): string {
  if (!value) return ''
  const d = new Date(value)
  if (Number.isNaN(d.getTime())) return ''
  return `${formatDate(d)} ${pad(d.getHours())}:${pad(d.getMinutes())}`
}

/** Parses user-typed money ("1.234.567", "1,5tr" not supported) into a number. */
export function parseMoney(input: string): number {
  const digits = input.replace(/[^\d-]/g, '')
  return digits ? Number(digits) : 0
}
