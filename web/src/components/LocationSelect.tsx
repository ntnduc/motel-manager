import { useQuery } from '@tanstack/react-query'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { api } from '@/lib/api'
import type { ComboItem } from '@/types/common'
import type { LocationExtra } from '@/types/location'

export interface LocationValue {
  provinceCode?: string | null
  districtCode?: string | null
  wardCode?: string | null
}

interface LocationSelectProps {
  value: LocationValue
  onChange: (value: LocationValue) => void
  disabled?: boolean
}

type LocationCombo = ComboItem<LocationExtra>
const STALE = 60 * 60 * 1000

interface LevelProps {
  label: string
  placeholder: string
  value?: string | null
  items: LocationCombo[] | undefined
  loading: boolean
  disabled?: boolean
  onSelect: (code: string) => void
}

function Level({ label, placeholder, value, items, loading, disabled, onSelect }: LevelProps) {
  return (
    <div className="space-y-2">
      <Label>{label}</Label>
      <Select value={value ?? ''} onValueChange={onSelect} disabled={disabled || loading}>
        <SelectTrigger>
          <SelectValue placeholder={loading ? 'Đang tải...' : placeholder} />
        </SelectTrigger>
        <SelectContent>
          {(items ?? []).map((i) => (
            <SelectItem key={i.value} value={i.value}>
              {i.label}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
    </div>
  )
}

/** Cascading province -> district -> ward combos; changing a level clears the levels below it. */
export default function LocationSelect({ value, onChange, disabled }: LocationSelectProps) {
  const { provinceCode, districtCode, wardCode } = value
  const provinces = useQuery({
    queryKey: ['location', 'provinces'],
    queryFn: () => api.get<LocationCombo[]>('/location/provinces'),
    staleTime: STALE,
  })
  const districts = useQuery({
    queryKey: ['location', 'districts', provinceCode],
    queryFn: () => api.get<LocationCombo[]>(`/location/districts/${provinceCode}`),
    enabled: !!provinceCode,
    staleTime: STALE,
  })
  const wards = useQuery({
    queryKey: ['location', 'wards', districtCode],
    queryFn: () => api.get<LocationCombo[]>(`/location/wards/${districtCode}`),
    enabled: !!districtCode,
    staleTime: STALE,
  })

  return (
    <div className="grid gap-4 sm:grid-cols-3">
      <Level
        label="Tỉnh/Thành phố"
        placeholder="Chọn tỉnh/thành phố"
        value={provinceCode}
        items={provinces.data}
        loading={provinces.isLoading}
        disabled={disabled}
        onSelect={(code) => onChange({ provinceCode: code, districtCode: null, wardCode: null })}
      />
      <Level
        label="Quận/Huyện"
        placeholder="Chọn quận/huyện"
        value={districtCode}
        items={districts.data}
        loading={districts.isLoading && !!provinceCode}
        disabled={disabled || !provinceCode}
        onSelect={(code) => onChange({ provinceCode, districtCode: code, wardCode: null })}
      />
      <Level
        label="Phường/Xã"
        placeholder="Chọn phường/xã"
        value={wardCode}
        items={wards.data}
        loading={wards.isLoading && !!districtCode}
        disabled={disabled || !districtCode}
        onSelect={(code) => onChange({ provinceCode, districtCode, wardCode: code })}
      />
    </div>
  )
}
