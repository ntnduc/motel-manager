import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { api } from '@/lib/api'
import { toastError } from '@/lib/errors'
import { formatMoney, formatNumber } from '@/lib/format'
import { calculateServiceAmount, helperLabel, isCarriedDebtItem, roundMoney } from '@/lib/serviceCalc'
import type { InvoiceCreatedDto, InvoiceItemDto, UpdateInvoiceItemsRequest } from '@/types/invoice'

interface Props {
  open: boolean
  onOpenChange: (open: boolean) => void
  invoiceId: string
  items: InvoiceItemDto[]
}

export default function EditInvoiceItemsDialog({ open, onOpenChange, invoiceId, items }: Props) {
  const qc = useQueryClient()
  // Edited value per item id: helperValue for services, amount otherwise.
  const [values, setValues] = useState<Record<string, number | null>>(() =>
    Object.fromEntries(
      items.filter((i) => i.id).map((i) => [i.id as string, i.type === 'SERVICE_FEE' ? i.helperValue : i.amount]),
    ),
  )

  const isEditable = (it: InvoiceItemDto) =>
    !!it.id &&
    !isCarriedDebtItem(it) &&
    (it.type !== 'SERVICE_FEE' || helperLabel(it.calculationMethod) !== null)

  const amountOf = (it: InvoiceItemDto) => {
    const v = it.id ? values[it.id] : null
    if (it.type === 'SERVICE_FEE' && it.calculationMethod) {
      return calculateServiceAmount(it.calculationMethod, it.price ?? 0, v, it.oldHelperValue)
    }
    return { amount: v ?? it.amount, error: null as string | null }
  }

  const total = roundMoney(items.reduce((s, it) => s + amountOf(it).amount, 0))
  const hasError = items.some((it) => amountOf(it).error)

  const mutation = useMutation({
    mutationFn: (body: UpdateInvoiceItemsRequest) => api.patch<InvoiceCreatedDto>('/invoice/items', body),
    onSuccess: () => {
      toast.success('Đã cập nhật khoản mục')
      qc.invalidateQueries({ queryKey: ['invoice'] })
      onOpenChange(false)
    },
    onError: toastError,
  })

  const submit = () => {
    if (hasError) return toast.error('Vui lòng kiểm tra lại chỉ số')
    mutation.mutate({
      id: invoiceId,
      invoiceItems: items.filter(isEditable).map((it) =>
        it.type === 'SERVICE_FEE'
          ? { id: it.id as string, helperValue: values[it.id as string] ?? 0 }
          : { id: it.id as string, amount: values[it.id as string] ?? 0 },
      ),
    })
  }

  return (
    <Dialog open={open} onOpenChange={(o) => !mutation.isPending && onOpenChange(o)}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>Chỉnh sửa khoản mục</DialogTitle>
        </DialogHeader>
        <div className="space-y-3">
          {items.map((it, idx) => {
            const res = amountOf(it)
            const label = it.type === 'SERVICE_FEE' ? helperLabel(it.calculationMethod) : 'Số tiền'
            return (
              <div key={it.id ?? idx} className="rounded-md border p-3">
                <div className="flex justify-between gap-2">
                  <span className="font-medium">{it.name}</span>
                  <span>{formatMoney(res.amount)}</span>
                </div>
                {isEditable(it) && it.id && (
                  <div className="mt-2 grid gap-3 sm:grid-cols-2">
                    <div className="space-y-1">
                      <Label>{label}</Label>
                      <Input
                        type="number"
                        min={0}
                        step="any"
                        value={values[it.id] ?? ''}
                        onChange={(e) =>
                          setValues((cur) => ({
                            ...cur,
                            [it.id as string]: e.target.value === '' ? null : Number(e.target.value),
                          }))
                        }
                      />
                    </div>
                    {it.calculationMethod === 'PER_UNIT_SIMPLE' && (
                      <div className="space-y-1">
                        <Label>Chỉ số cũ</Label>
                        <Input value={formatNumber(it.oldHelperValue ?? 0)} readOnly disabled />
                      </div>
                    )}
                  </div>
                )}
                {res.error && <p className="mt-1 text-sm text-destructive">{res.error}</p>}
              </div>
            )
          })}
          <p className="text-sm text-muted-foreground">
            Tạm tính: <span className="font-medium text-foreground">{formatMoney(total)}</span> (tổng cuối do máy chủ
            tính)
          </p>
        </div>
        <DialogFooter>
          <Button variant="outline" disabled={mutation.isPending} onClick={() => onOpenChange(false)}>
            Hủy
          </Button>
          <Button disabled={mutation.isPending} onClick={submit}>
            {mutation.isPending ? 'Đang xử lý...' : 'Lưu'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
