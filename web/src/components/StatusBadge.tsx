import { Badge } from '@/components/ui/badge'
import { getLabelInfo, type StatusKind } from '@/lib/labels'
import { cn } from '@/lib/utils'

interface StatusBadgeProps {
  kind: StatusKind
  value: string
  className?: string
}

export default function StatusBadge({ kind, value, className }: StatusBadgeProps) {
  const info = getLabelInfo(kind, value)
  return (
    <Badge variant="outline" className={cn('whitespace-nowrap', info.badge, className)}>
      {info.label}
    </Badge>
  )
}
