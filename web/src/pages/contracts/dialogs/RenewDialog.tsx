import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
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
import { api } from '@/lib/api'
import { toastError } from '@/lib/errors'
import type { ContractDetailDto, RenewContractRequest } from '@/types/contract'
import { invalidateContract } from './invalidate'

interface Props {
  contract: ContractDetailDto
  open: boolean
  onOpenChange: (open: boolean) => void
}

function Form({ contract, onOpenChange }: Omit<Props, 'open'>) {
  const qc = useQueryClient()
  const navigate = useNavigate()
  const [endDate, setEndDate] = useState('')
  const [rent, setRent] = useState(String(contract.rentAmountAgreed))

  const mutation = useMutation({
    mutationFn: () => {
      const body: RenewContractRequest = {
        newEndDate: endDate || null,
        rentAmountAgreed: rent === '' ? null : Number(rent),
      }
      return api.post<ContractDetailDto>(`/contract/${contract.id}/renew`, body)
    },
    onSuccess: (created) => {
      toast.success('Đã gia hạn hợp đồng')
      invalidateContract(qc, contract.id)
      onOpenChange(false)
      if (created?.id && created.id !== contract.id) navigate(`/contracts/${created.id}`)
    },
    onError: toastError,
  })

  return (
    <>
      <DialogHeader>
        <DialogTitle>Gia hạn hợp đồng</DialogTitle>
        <DialogDescription>
          Hệ thống tạo hợp đồng mới cho cùng phòng và người thuê, bắt đầu từ ngày sau khi hợp đồng hiện tại kết thúc.
        </DialogDescription>
      </DialogHeader>
      <div className="space-y-4">
        <div className="space-y-2">
          <Label htmlFor="rn-end">Ngày kết thúc mới</Label>
          <Input id="rn-end" type="date" value={endDate} onChange={(e) => setEndDate(e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label htmlFor="rn-rent">Giá thuê thỏa thuận (đ)</Label>
          <Input id="rn-rent" type="number" min={0} value={rent} onChange={(e) => setRent(e.target.value)} />
        </div>
      </div>
      <DialogFooter>
        <Button variant="outline" onClick={() => onOpenChange(false)} disabled={mutation.isPending}>
          Hủy
        </Button>
        <Button onClick={() => mutation.mutate()} disabled={mutation.isPending}>
          {mutation.isPending ? 'Đang xử lý...' : 'Gia hạn'}
        </Button>
      </DialogFooter>
    </>
  )
}

export default function RenewDialog({ open, ...rest }: Props) {
  return (
    <Dialog open={open} onOpenChange={rest.onOpenChange}>
      <DialogContent>{open && <Form {...rest} />}</DialogContent>
    </Dialog>
  )
}
