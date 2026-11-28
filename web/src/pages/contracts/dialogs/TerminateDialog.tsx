import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { toast } from 'sonner'
import StatusBadge from '@/components/StatusBadge'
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
import { Textarea } from '@/components/ui/textarea'
import { ApiError, api } from '@/lib/api'
import { toastError } from '@/lib/errors'
import { formatDate, formatMoney } from '@/lib/format'
import type { InvoiceStatus } from '@/types/common'
import type { ContractDetailDto, DeactivateContractRequest } from '@/types/contract'
import { invalidateContract } from './invalidate'

interface Props {
  contract: ContractDetailDto
  open: boolean
  onOpenChange: (open: boolean) => void
}

interface UnpaidInvoice {
  id: string
  code: string
  status: InvoiceStatus
  dueDate: string
  totalAmount: number
}

function extractUnpaid(err: unknown): UnpaidInvoice[] | null {
  if (!(err instanceof ApiError) || err.status !== 409) return null
  const e = err.errors as { invoices?: UnpaidInvoice[] } | null
  return Array.isArray(e?.invoices) ? e.invoices : null
}

function Form({ contract, onOpenChange }: Omit<Props, 'open'>) {
  const qc = useQueryClient()
  const [reason, setReason] = useState('')
  const [status, setStatus] = useState<'TERMINATED_EARLY' | 'ENDED'>('TERMINATED_EARLY')
  const [date, setDate] = useState('')
  const [error, setError] = useState('')
  const [unpaid, setUnpaid] = useState<UnpaidInvoice[] | null>(null)
  const [unpaidMessage, setUnpaidMessage] = useState('')

  const mutation = useMutation({
    mutationFn: () => {
      const body: DeactivateContractRequest = {
        reason: reason.trim(),
        status,
        terminationDate: date || null,
      }
      return api.post(`/contract/${contract.id}/deactivate`, body)
    },
    onSuccess: () => {
      toast.success('Đã kết thúc hợp đồng')
      invalidateContract(qc, contract.id)
      onOpenChange(false)
    },
    onError: (err) => {
      const list = extractUnpaid(err)
      if (list) {
        setUnpaid(list)
        setUnpaidMessage((err as ApiError).message)
      } else toastError(err)
    },
  })

  const submit = () => {
    if (!reason.trim()) {
      setError('Lý do hủy hợp đồng không được để trống')
      return
    }
    setError('')
    setUnpaid(null)
    mutation.mutate()
  }

  return (
    <>
      <DialogHeader>
        <DialogTitle>Kết thúc hợp đồng</DialogTitle>
        <DialogDescription>Hợp đồng {contract.code}</DialogDescription>
      </DialogHeader>
      <div className="space-y-4">
        {unpaid && (
          <div className="rounded-md border border-destructive/50 bg-destructive/5 p-3 text-sm">
            <p className="mb-2 font-medium text-destructive">{unpaidMessage}</p>
            <ul className="space-y-1">
              {unpaid.map((i) => (
                <li key={i.id} className="flex flex-wrap items-center justify-between gap-2">
                  <Link to={`/invoices/${i.id}`} className="font-medium text-primary hover:underline">
                    {i.code}
                  </Link>
                  <StatusBadge kind="invoice" value={i.status} />
                  <span className="text-muted-foreground">Hạn {formatDate(i.dueDate)}</span>
                  <span>{formatMoney(i.totalAmount)}</span>
                </li>
              ))}
            </ul>
          </div>
        )}
        <div className="space-y-2">
          <Label htmlFor="tm-reason">Lý do *</Label>
          <Textarea id="tm-reason" value={reason} onChange={(e) => setReason(e.target.value)} />
          {error && <p className="text-sm text-destructive">{error}</p>}
        </div>
        <div className="space-y-2">
          <Label>Trạng thái sau khi kết thúc</Label>
          <Select value={status} onValueChange={(v) => setStatus(v as typeof status)}>
            <SelectTrigger>
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="TERMINATED_EARLY">Chấm dứt sớm</SelectItem>
              <SelectItem value="ENDED">Đã kết thúc</SelectItem>
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-2">
          <Label htmlFor="tm-date">Ngày chấm dứt</Label>
          <Input id="tm-date" type="date" value={date} onChange={(e) => setDate(e.target.value)} />
        </div>
      </div>
      <DialogFooter>
        <Button variant="outline" onClick={() => onOpenChange(false)} disabled={mutation.isPending}>
          Đóng
        </Button>
        <Button variant="destructive" onClick={submit} disabled={mutation.isPending}>
          {mutation.isPending ? 'Đang xử lý...' : 'Kết thúc hợp đồng'}
        </Button>
      </DialogFooter>
    </>
  )
}

export default function TerminateDialog({ open, ...rest }: Props) {
  return (
    <Dialog open={open} onOpenChange={rest.onOpenChange}>
      <DialogContent>{open && <Form {...rest} />}</DialogContent>
    </Dialog>
  )
}
