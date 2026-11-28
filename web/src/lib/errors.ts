import type { FieldValues, Path, UseFormReturn } from 'react-hook-form'
import { toast } from 'sonner'
import { ApiError } from './api'

/** Returns the message of any thrown value in Vietnamese-friendly form. */
export function errorMessage(err: unknown): string {
  if (err instanceof ApiError) return err.message
  if (err instanceof TypeError) return 'Không thể kết nối đến máy chủ'
  if (err instanceof Error && err.message) return err.message
  return 'Đã xảy ra lỗi không xác định'
}

function isFieldErrors(errors: unknown): errors is Record<string, string[] | string> {
  return !!errors && typeof errors === 'object' && !Array.isArray(errors)
}

/**
 * Maps server `errors` ({ field: [messages] }) onto react-hook-form fields.
 * Returns true if at least one field error was set.
 */
export function applyServerErrors<T extends FieldValues>(form: UseFormReturn<T>, err: unknown): boolean {
  if (!(err instanceof ApiError) || !isFieldErrors(err.errors)) return false
  const known = new Set<string>(Object.keys(form.getValues() as object))
  let applied = false
  for (const [field, value] of Object.entries(err.errors)) {
    const message = Array.isArray(value) ? value.join(', ') : String(value)
    // Server keys are camelCase and may be nested ("contractClient.0.phoneNumber").
    const root = field.split('.')[0]
    if (!known.has(root) && !known.has(field)) continue
    form.setError(field as Path<T>, { type: 'server', message })
    applied = true
  }
  return applied
}

export function toastError(err: unknown) {
  toast.error(errorMessage(err))
}

/** Field errors go under the fields; anything else becomes a toast. */
export function handleFormError<T extends FieldValues>(form: UseFormReturn<T>, err: unknown) {
  if (!applyServerErrors(form, err)) toastError(err)
}
