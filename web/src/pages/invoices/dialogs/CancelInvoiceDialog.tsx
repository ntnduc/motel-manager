import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { api } from '@/lib/api'
import { toastError } from '@/lib/errors'
import type { CancelInvoiceRequest, InvoiceCreatedDto } from '@/types/invoice'

interface Props {
  open: boolean
  onOpenChange: (open: boolean) => void
  invoiceId: string
}

export default function CancelInvoiceDialog({ open, onOpenChange, invoiceId }: Props) {
  const qc = useQueryClient()
  const [reason, setReason] = useState('')
  const [error, setError] = useState<string | null>(null)

  const mutation = useMutation({
    mutationFn: (body: CancelInvoiceRequest) => api.patch<InvoiceCreatedDto>('/invoice/cancel', body),
    onSuccess: () => {
      toast.success('Đã hủy hóa đơn')
      qc.invalidateQueries({ queryKey: ['invoice'] })
      qc.invalidateQueries({ queryKey: ['contract'] })
      qc.invalidateQueries({ queryKey: ['contracts'] })
      qc.invalidateQueries({ queryKey: ['rooms'] })
      qc.invalidateQueries({ queryKey: ['homepage'] })
      onOpenChange(false)
    },
    onError: toastError,
  })

  const submit = () => {
    if (!reason.trim()) return setError('Vui lòng nhập lý do hủy hóa đơn')
    setError(null)
    mutation.mutate({ id: invoiceId, reason: reason.trim() })
  }

  return (
    <Dialog open={open} onOpenChange={(o) => !mutation.isPending && onOpenChange(o)}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Hủy hóa đơn</DialogTitle>
          <DialogDescription>Chỉ hóa đơn chưa có thanh toán mới có thể hủy.</DialogDescription>
        </DialogHeader>
        <div className="space-y-1">
          <Label>Lý do hủy</Label>
          <Textarea value={reason} onChange={(e) => setReason(e.target.value)} />
          {error && <p className="text-sm text-destructive">{error}</p>}
        </div>
        <DialogFooter>
          <Button variant="outline" disabled={mutation.isPending} onClick={() => onOpenChange(false)}>
            Đóng
          </Button>
          <Button variant="destructive" disabled={mutation.isPending} onClick={submit}>
            {mutation.isPending ? 'Đang xử lý...' : 'Hủy hóa đơn'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
