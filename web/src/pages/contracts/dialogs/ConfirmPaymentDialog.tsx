import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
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
import { api } from '@/lib/api'
import { toastError } from '@/lib/errors'
import { formatMoney } from '@/lib/format'
import { paymentMethodInfo } from '@/lib/labels'
import type { ConfirmContractPaymentRequest, ContractDetailDto } from '@/types/contract'
import { invalidateContract } from './invalidate'

interface Props {
  contract: ContractDetailDto
  open: boolean
  onOpenChange: (open: boolean) => void
}

/** Remaining amount of the first unpaid invoice (the pre-invoice). */
function pendingRemaining(contract: ContractDetailDto): number {
  const target =
    contract.invoices.find((i) => i.id === contract.preInvoiceId) ??
    contract.invoices.find((i) => ['DRAFT', 'PENDING', 'PARTIALLY_PAID', 'OVERDUE'].includes(i.status))
  return target?.remainingAmount ?? 0
}

function Form({ contract, onOpenChange }: Omit<Props, 'open'>) {
  const qc = useQueryClient()
  const remaining = pendingRemaining(contract)
  const [amount, setAmount] = useState(String(remaining))
  const [method, setMethod] = useState('CASH')
  const [carry, setCarry] = useState(false)
  const [notes, setNotes] = useState('')

  const mutation = useMutation({
    mutationFn: () => {
      const body: ConfirmContractPaymentRequest = {
        paidAmount: amount === '' ? null : Number(amount),
        isCarryOver: carry,
        paymentMethod: method,
        notes: notes.trim() || null,
      }
      return api.post(`/contract/${contract.id}/confirm-payment`, body)
    },
    onSuccess: () => {
      toast.success('Đã xác nhận thanh toán')
      invalidateContract(qc, contract.id)
      onOpenChange(false)
    },
    onError: toastError,
  })

  return (
    <>
      <DialogHeader>
        <DialogTitle>Xác nhận thanh toán hóa đơn đầu tiên</DialogTitle>
        <DialogDescription>Còn phải thu: {formatMoney(remaining)}</DialogDescription>
      </DialogHeader>
      <div className="space-y-4">
        <div className="space-y-2">
          <Label htmlFor="cp-amount">Số tiền thanh toán</Label>
          <Input
            id="cp-amount"
            type="number"
            min={0}
            value={amount}
            onChange={(e) => setAmount(e.target.value)}
          />
        </div>
        <div className="space-y-2">
          <Label>Phương thức thanh toán</Label>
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
        <div className="flex items-center gap-2">
          <Checkbox id="cp-carry" checked={carry} onCheckedChange={(c) => setCarry(c === true)} />
          <Label htmlFor="cp-carry">Ghi nợ vào tháng sau</Label>
        </div>
        <div className="space-y-2">
          <Label htmlFor="cp-notes">Ghi chú</Label>
          <Textarea id="cp-notes" value={notes} onChange={(e) => setNotes(e.target.value)} />
        </div>
      </div>
      <DialogFooter>
        <Button variant="outline" onClick={() => onOpenChange(false)} disabled={mutation.isPending}>
          Hủy
        </Button>
        <Button onClick={() => mutation.mutate()} disabled={mutation.isPending}>
          {mutation.isPending ? 'Đang xử lý...' : 'Xác nhận'}
        </Button>
      </DialogFooter>
    </>
  )
}

export default function ConfirmPaymentDialog({ open, ...rest }: Props) {
  return (
    <Dialog open={open} onOpenChange={rest.onOpenChange}>
      <DialogContent>{open && <Form {...rest} />}</DialogContent>
    </Dialog>
  )
}
