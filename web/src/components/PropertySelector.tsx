import { Building2 } from 'lucide-react'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { useProperty } from '@/context/PropertyContext'

const ALL = '__all__'

export default function PropertySelector() {
  const { propertyId, setPropertyId, properties, isLoading } = useProperty()
  return (
    <Select
      value={propertyId ?? ALL}
      onValueChange={(v) => setPropertyId(v === ALL ? undefined : v)}
      disabled={isLoading}
    >
      <SelectTrigger className="w-[180px] sm:w-[240px]" aria-label="Chọn tài sản">
        <Building2 className="mr-2 h-4 w-4 shrink-0" />
        <SelectValue placeholder="Tất cả tài sản" />
      </SelectTrigger>
      <SelectContent>
        <SelectItem value={ALL}>Tất cả tài sản</SelectItem>
        {properties.map((p) => (
          <SelectItem key={p.value} value={p.value}>
            {p.label}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  )
}
