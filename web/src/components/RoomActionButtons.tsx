import { useNavigate } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { DropdownMenuItem } from '@/components/ui/dropdown-menu'
import { cn } from '@/lib/utils'
import type { RoomAction } from '@/types/room'

/** Maps a room action to its target route (convention shared with the invoice/contract pages). */
function getRoomActionPath(action: RoomAction): string {
  const { roomId, contractId, invoiceId } = action.payload
  switch (action.type) {
    case 'INVOICE_PAYMENT':
      return `/invoices/${invoiceId}?action=pay`
    case 'CREATE_INVOICE':
      return `/invoices/new?contractId=${contractId}`
    case 'CONFIRM_CONTRACT':
      return `/contracts/${contractId}?action=activate`
    case 'CONFIRM_PAYMENT':
      return `/contracts/${contractId}?action=confirm-payment`
    case 'RENEW_CONTRACT':
      return `/contracts/${contractId}?action=renew`
    case 'CREATE_CONTRACT':
      return `/contracts/new?roomId=${roomId}`
    case 'VIEW_CONTRACT':
      return `/contracts/${contractId}`
    case 'TERMINATE_CONTRACT':
      return `/contracts/${contractId}?action=terminate`
    default:
      return '/'
  }
}

interface RoomActionButtonsProps {
  actions?: RoomAction[] | null
  /** Convenience for a single action (e.g. the feed's topAction). */
  action?: RoomAction | null
  variant?: 'buttons' | 'menu'
  className?: string
}

export default function RoomActionButtons({ actions, action, variant = 'buttons', className }: RoomActionButtonsProps) {
  const navigate = useNavigate()
  const list = (actions ?? (action ? [action] : [])).slice().sort((a, b) => a.priority - b.priority)
  if (list.length === 0) return null

  const isOverdue = (a: RoomAction) => a.severity?.toLowerCase() === 'overdue'

  if (variant === 'menu') {
    return (
      <>
        {list.map((a) => (
          <DropdownMenuItem
            key={`${a.type}-${a.payload.invoiceId ?? a.payload.contractId ?? ''}`}
            onSelect={() => navigate(getRoomActionPath(a))}
            className={cn(
              isOverdue(a) && 'text-destructive focus:text-destructive',
              !isOverdue(a) && a.isUrgent && 'font-semibold text-amber-700 focus:text-amber-700',
            )}
          >
            {a.label}
          </DropdownMenuItem>
        ))}
      </>
    )
  }

  return (
    <div className={cn('flex flex-wrap gap-2', className)}>
      {list.map((a) => (
        <Button
          key={`${a.type}-${a.payload.invoiceId ?? a.payload.contractId ?? ''}`}
          size="sm"
          variant={isOverdue(a) ? 'destructive' : a.isUrgent ? 'default' : 'outline'}
          className={cn(!isOverdue(a) && a.isUrgent && 'bg-amber-600 text-white hover:bg-amber-700')}
          onClick={() => navigate(getRoomActionPath(a))}
        >
          {a.label}
        </Button>
      ))}
    </div>
  )
}
