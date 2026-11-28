import type { Location } from 'react-router-dom'

/** Path the user originally asked for (set by RequireAuth), defaulting to the dashboard. */
export function getRedirectTarget(state: unknown): string {
  const from = (state as { from?: Location } | null)?.from
  if (from?.pathname && !['/login', '/register'].includes(from.pathname)) {
    return `${from.pathname}${from.search ?? ''}${from.hash ?? ''}`
  }
  return '/'
}
