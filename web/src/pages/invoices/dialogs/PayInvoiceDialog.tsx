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
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Switch } from '@/components/ui/switch'
import { Textarea } from '@/components/ui/textarea'
import { api } from '@/lib/api'
import { toastError } from '@/lib/errors'
import { formatMoney } from '@/lib/format'
import { paymentMethodInfo } from '@/lib/labels'
import type { InvoiceCreatedDto } from '@/types/invoice'
import type { RecordPaymentRequest } from '@/types/payment'

interface Props {
  open: boolean
  onOpenChange: (open: boolean) => void
  invoiceId: string
  remaining: number
}

export default function PayInvoiceDialog({ open, onOpenChange, invoiceId, remaining }: Props) {
  // Parent mounts this only while open (or keys it), so initial state is the defaults.
  const qc = useQueryClient()
  const [amount, setAmount] = useState(String(remaining))
  const [method, setMethod] = useState('CASH')
  const [carryOver, setCarryOver] = useState(false)
  const [notes, setNotes] = useState('')
  const [error, setError] = useState<string | null>(null)

  const mutation = useMutation({
    mutationFn: (body: RecordPaymentRequest) => api.patch<InvoiceCreatedDto>('/invoice/payment', body),
    onSuccess: () => {
      toast.success('Đã ghi nhận thanh toán')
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
    const paid = Number(amount) || 0
    if (paid < 0 || (paid === 0 && !carryOver)) return setError('Số tiền thanh toán phải lớn hơn 0')
    if (paid > remaining) return setError('Số tiền thanh toán vượt quá số tiền cần thanh toán')
    setError(null)
    mutation.mutate({
      id: invoiceId,
      paidAmount: paid,
      isCarryOver: carryOver,
      paymentMethod: method,
      notes: notes.trim() || null,
    })
  }

  return (
    <Dialog open={open} onOpenChange={(o) => !mutation.isPending && onOpenChange(o)}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Ghi nhận thanh toán</DialogTitle>
          <DialogDescription>Còn lại cần thanh toán: {formatMoney(remaining)}</DialogDescription>
        </DialogHeader>
        <div className="space-y-4">
          <div className="space-y-1">
            <Label>Số tiền thanh toán</Label>
            <Input type="number" min={0} value={amount} onChange={(e) => setAmount(e.target.value)} />
            {error && <p className="text-sm text-destructive">{error}</p>}
          </div>
          <div className="space-y-1">
            <Label>Phương thức</Label>
            <Select value={method} onValueChange={setMethod}>
              <SelectTrigger>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {Object.entries(paymentMethodInfo).map(([k, v]) => (
                  <SelectItem key={k} value={k}>
                    {v.label}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
          <div className="flex items-center justify-between rounded-md border p-3">
            <div>
              <Label>Ghi nợ vào tháng sau</Label>
              <p className="text-xs text-muted-foreground">Số còn lại được chuyển sang hóa đơn kỳ sau.</p>
            </div>
            <Switch checked={carryOver} onCheckedChange={setCarryOver} />
          </div>
          <div className="space-y-1">
            <Label>Ghi chú</Label>
            <Textarea value={notes} onChange={(e) => setNotes(e.target.value)} />
          </div>
        </div>
        <DialogFooter>
          <Button variant="outline" disabled={mutation.isPending} onClick={() => onOpenChange(false)}>
            Hủy
          </Button>
          <Button disabled={mutation.isPending} onClick={submit}>
            {mutation.isPending ? 'Đang xử lý...' : 'Xác nhận'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
