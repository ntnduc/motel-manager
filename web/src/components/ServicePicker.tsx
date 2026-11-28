/* eslint-disable react-refresh/only-export-components */
import { useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Plus, Trash2 } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { api } from '@/lib/api'
import { formatNumber, parseMoney } from '@/lib/format'
import { serviceCalculationMethodInfo } from '@/lib/labels'
import type { Paged, ServiceCalculationMethod } from '@/types/common'
import type { PropertyServiceDto, PropertyServiceItem } from '@/types/property'
import type { ServiceDto } from '@/types/service'

export interface ServiceRow {
  key: string
  /** PropertyService id when the mapping already exists (edit mode). */
  id?: string
  /** Catalog service id; undefined for brand-new custom services. */
  serviceId?: string
  name: string
  price: number
  calculationMethod: ServiceCalculationMethod
  selected: boolean
  custom: boolean
}

interface ServicePickerProps {
  /** null until initialised from the catalog. */
  value: ServiceRow[] | null
  onChange: (rows: ServiceRow[]) => void
  /** Existing property services (edit mode); selected and priced from these. */
  existing?: PropertyServiceDto[]
}

let customCounter = 0

/** Converts picker rows to request items and the ids of existing mappings that were deselected. */
export function buildServicePayload(rows: ServiceRow[]): {
  services: PropertyServiceItem[]
  removeServiceIds: string[]
} {
  const services: PropertyServiceItem[] = []
  const removeServiceIds: string[] = []
  for (const r of rows) {
    if (!r.selected) {
      if (r.id) removeServiceIds.push(r.id)
      continue
    }
    services.push({
      id: r.id ?? null,
      isNew: !r.id,
      serviceId: r.serviceId ?? null,
      name: r.name.trim(),
      price: r.price,
      calculationMethod: r.calculationMethod,
    })
  }
  return { services, removeServiceIds }
}

export default function ServicePicker({ value, onChange, existing }: ServicePickerProps) {
  const catalog = useQuery({
    queryKey: ['services', 'catalog'],
    queryFn: () => api.get<Paged<ServiceDto>>('/services', { limit: 100 }),
  })
  const [newName, setNewName] = useState('')

  useEffect(() => {
    if (value !== null || !catalog.data) return
    const mapped = new Map((existing ?? []).map((e) => [e.serviceId, e]))
    const rows: ServiceRow[] = catalog.data.items.map((s) => {
      const e = mapped.get(s.id)
      mapped.delete(s.id)
      return {
        key: s.id,
        id: e?.id,
        serviceId: s.id,
        name: e?.name ?? s.name,
        price: e?.price ?? s.price,
        calculationMethod: e?.calculationMethod ?? s.calculationMethod,
        selected: existing ? !!e : s.isDefaultSelected,
        custom: false,
      }
    })
    // Existing services that are not in the catalog page.
    for (const e of mapped.values()) {
      rows.push({
        key: e.serviceId,
        id: e.id,
        serviceId: e.serviceId,
        name: e.name,
        price: e.price,
        calculationMethod: e.calculationMethod,
        selected: true,
        custom: false,
      })
    }
    onChange(rows)
  }, [value, catalog.data, existing, onChange])

  if (catalog.isLoading || value === null) {
    return <p className="text-sm text-muted-foreground">Đang tải danh mục dịch vụ...</p>
  }
  if (catalog.isError) return <p className="text-sm text-destructive">Không tải được danh mục dịch vụ</p>

  const patch = (key: string, p: Partial<ServiceRow>) =>
    onChange(value.map((r) => (r.key === key ? { ...r, ...p } : r)))

  const addCustom = () => {
    const name = newName.trim()
    if (!name) return
    customCounter += 1
    onChange([
      ...value,
      {
        key: `custom-${customCounter}`,
        name,
        price: 0,
        calculationMethod: 'FIXED_PER_ROOM',
        selected: true,
        custom: true,
      },
    ])
    setNewName('')
  }

  return (
    <div className="space-y-3">
      {value.map((r) => (
        <div key={r.key} className="flex flex-col gap-2 rounded-md border p-3 sm:flex-row sm:items-center">
          <label className="flex min-w-0 flex-1 items-center gap-2">
            <Checkbox checked={r.selected} onCheckedChange={(c) => patch(r.key, { selected: c === true })} />
            {r.custom ? (
              <Input
                value={r.name}
                aria-label="Tên dịch vụ"
                onChange={(e) => patch(r.key, { name: e.target.value })}
              />
            ) : (
              <span className="truncate font-medium">{r.name}</span>
            )}
          </label>
          {r.custom ? (
            <Select
              value={r.calculationMethod}
              onValueChange={(v) => patch(r.key, { calculationMethod: v as ServiceCalculationMethod })}
            >
              <SelectTrigger className="sm:w-[220px]">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {Object.entries(serviceCalculationMethodInfo).map(([k, v]) => (
                  <SelectItem key={k} value={k}>
                    {v.label}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          ) : (
            <span className="text-sm text-muted-foreground sm:w-[220px]">
              {serviceCalculationMethodInfo[r.calculationMethod]?.label ?? r.calculationMethod}
            </span>
          )}
          <div className="flex items-center gap-2">
            <Input
              className="w-32 text-right"
              inputMode="numeric"
              aria-label="Đơn giá"
              disabled={!r.selected}
              value={formatNumber(r.price)}
              onChange={(e) => patch(r.key, { price: parseMoney(e.target.value) })}
            />
            <span className="text-sm text-muted-foreground">đ</span>
            {r.custom && (
              <Button
                type="button"
                variant="ghost"
                size="icon"
                aria-label="Xóa dịch vụ"
                onClick={() => onChange(value.filter((x) => x.key !== r.key))}
              >
                <Trash2 className="h-4 w-4" />
              </Button>
            )}
          </div>
        </div>
      ))}
      <div className="flex gap-2">
        <Input
          placeholder="Tên dịch vụ mới"
          value={newName}
          onChange={(e) => setNewName(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter') {
              e.preventDefault()
              addCustom()
            }
          }}
        />
        <Button type="button" variant="outline" onClick={addCustom}>
          <Plus className="mr-1 h-4 w-4" /> Thêm dịch vụ
        </Button>
      </div>
    </div>
  )
}
