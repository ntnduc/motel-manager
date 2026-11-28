import type { QueryClient } from '@tanstack/react-query'

/** Refreshes everything a contract mutation can affect. */
export function invalidateContract(qc: QueryClient, contractId?: string) {
  qc.invalidateQueries({ queryKey: ['contracts'] })
  if (contractId) qc.invalidateQueries({ queryKey: ['contract', contractId] })
  qc.invalidateQueries({ queryKey: ['invoice'] })
  qc.invalidateQueries({ queryKey: ['rooms'] })
  qc.invalidateQueries({ queryKey: ['homepage'] })
}
