/* eslint-disable react-refresh/only-export-components */
import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { api } from '@/lib/api'
import { useAuth } from '@/lib/auth'
import type { ComboItem } from '@/types/common'

interface PropertyContextValue {
  /** undefined = "Tất cả tài sản" */
  propertyId: string | undefined
  setPropertyId: (id: string | undefined) => void
  properties: ComboItem[]
  isLoading: boolean
}

const PropertyContext = createContext<PropertyContextValue | null>(null)

const storageKey = (userId: string | undefined) => `hometour.propertyId.${userId ?? 'anonymous'}`

function readStored(key: string): string | undefined {
  try {
    return localStorage.getItem(key) || undefined
  } catch {
    return undefined
  }
}

function writeStored(key: string, value: string | undefined) {
  try {
    if (value) localStorage.setItem(key, value)
    else localStorage.removeItem(key)
  } catch {
    // Storage may be unavailable (private mode); selection just won't persist.
  }
}

export function PropertyProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth()
  const key = storageKey(user?.id)
  const [propertyId, setPropertyIdState] = useState<string | undefined>(() => readStored(key))

  const { data, isLoading } = useQuery({
    queryKey: ['property', 'combo'],
    queryFn: () => api.get<ComboItem[]>('/property/combo'),
    enabled: !!user,
  })
  const properties = useMemo(() => data ?? [], [data])

  // Drop a stored selection that no longer exists (e.g. property deleted).
  useEffect(() => {
    if (data && propertyId && !data.some((p) => p.value === propertyId)) {
      setPropertyIdState(undefined)
      writeStored(key, undefined)
    }
  }, [data, propertyId, key])

  const setPropertyId = useCallback(
    (id: string | undefined) => {
      setPropertyIdState(id)
      writeStored(key, id)
    },
    [key],
  )

  const value = useMemo(
    () => ({ propertyId, setPropertyId, properties, isLoading }),
    [propertyId, setPropertyId, properties, isLoading],
  )
  return <PropertyContext.Provider value={value}>{children}</PropertyContext.Provider>
}

export function useProperty() {
  const ctx = useContext(PropertyContext)
  if (!ctx) throw new Error('useProperty must be used inside PropertyProvider')
  return ctx
}
