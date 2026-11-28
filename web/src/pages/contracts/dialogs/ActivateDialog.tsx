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
import type { ActivateContractRequest, ContractDetailDto } from '@/types/contract'
import { invalidateContract } from './invalidate'

interface Props {
  contract: ContractDetailDto
  open: boolean
  onOpenChange: (open: boolean) => void
}

function Form({ contract, onOpenChange }: Omit<Props, 'open'>) {
  const qc = useQueryClient()
  const [reason, setReason] = useState('')

  const mutation = useMutation({
    mutationFn: () => {
      const body: ActivateContractRequest = { reason: reason.trim() || null }
      return api.post(`/contract/${contract.id}/activate`, body)
    },
    onSuccess: () => {
      toast.success('Đã kích hoạt hợp đồng')
      invalidateContract(qc, contract.id)
      onOpenChange(false)
    },
    onError: toastError,
  })

  return (
    <>
      <DialogHeader>
        <DialogTitle>Kích hoạt hợp đồng</DialogTitle>
        <DialogDescription>Hợp đồng {contract.code} sẽ chuyển sang trạng thái đang hiệu lực.</DialogDescription>
      </DialogHeader>
      <div className="space-y-2">
        <Label htmlFor="act-reason">Lý do (không bắt buộc)</Label>
        <Textarea id="act-reason" value={reason} onChange={(e) => setReason(e.target.value)} />
      </div>
      <DialogFooter>
        <Button variant="outline" onClick={() => onOpenChange(false)} disabled={mutation.isPending}>
          Hủy
        </Button>
        <Button onClick={() => mutation.mutate()} disabled={mutation.isPending}>
          {mutation.isPending ? 'Đang xử lý...' : 'Kích hoạt'}
        </Button>
      </DialogFooter>
    </>
  )
}

export default function ActivateDialog({ open, ...rest }: Props) {
  return (
    <Dialog open={open} onOpenChange={rest.onOpenChange}>
      <DialogContent>{open && <Form {...rest} />}</DialogContent>
    </Dialog>
  )
}
