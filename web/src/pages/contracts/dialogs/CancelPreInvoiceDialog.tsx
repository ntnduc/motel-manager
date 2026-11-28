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
import type { CancelPreInvoiceRequest, ContractDetailDto } from '@/types/contract'
import { invalidateContract } from './invalidate'

interface Props {
  contract: ContractDetailDto
  open: boolean
  onOpenChange: (open: boolean) => void
}

function Form({ contract, onOpenChange }: Omit<Props, 'open'>) {
  const qc = useQueryClient()
  const [reason, setReason] = useState('')
  const [error, setError] = useState('')

  const mutation = useMutation({
    mutationFn: () => {
      const body: CancelPreInvoiceRequest = { reason: reason.trim() }
      return api.post(`/contract/${contract.id}/cancel-pre-invoice`, body)
    },
    onSuccess: () => {
      toast.success('Đã hủy hóa đơn đầu tiên')
      invalidateContract(qc, contract.id)
      onOpenChange(false)
    },
    onError: toastError,
  })

  const submit = () => {
    if (!reason.trim()) {
      setError('Vui lòng nhập lý do hủy hóa đơn')
      return
    }
    setError('')
    mutation.mutate()
  }

  return (
    <>
      <DialogHeader>
        <DialogTitle>Hủy hóa đơn đầu tiên</DialogTitle>
        <DialogDescription>Hợp đồng {contract.code} sẽ chuyển sang bước tiếp theo mà không cần thu hóa đơn này.</DialogDescription>
      </DialogHeader>
      <div className="space-y-2">
        <Label htmlFor="cpi-reason">Lý do *</Label>
        <Textarea id="cpi-reason" value={reason} onChange={(e) => setReason(e.target.value)} />
        {error && <p className="text-sm text-destructive">{error}</p>}
      </div>
      <DialogFooter>
        <Button variant="outline" onClick={() => onOpenChange(false)} disabled={mutation.isPending}>
          Đóng
        </Button>
        <Button variant="destructive" onClick={submit} disabled={mutation.isPending}>
          {mutation.isPending ? 'Đang xử lý...' : 'Hủy hóa đơn'}
        </Button>
      </DialogFooter>
    </>
  )
}

export default function CancelPreInvoiceDialog({ open, ...rest }: Props) {
  return (
    <Dialog open={open} onOpenChange={rest.onOpenChange}>
      <DialogContent>{open && <Form {...rest} />}</DialogContent>
    </Dialog>
  )
}
