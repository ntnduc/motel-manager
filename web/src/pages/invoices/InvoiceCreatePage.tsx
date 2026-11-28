import { useMemo, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import PageHeader from '@/components/PageHeader'
import StatusBadge from '@/components/StatusBadge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Textarea } from '@/components/ui/textarea'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { api } from '@/lib/api'
import { errorMessage, toastError } from '@/lib/errors'
import { formatDate, formatMoney, formatNumber } from '@/lib/format'
import { calculateServiceAmount, helperLabel, isCarriedDebtItem, roundMoney } from '@/lib/serviceCalc'
import { useProperty } from '@/context/PropertyContext'
import type { Paged } from '@/types/common'
import type { ContractListItemDto } from '@/types/contract'
import type { CreateInvoiceRequest, InvoiceCreatedDto, InvoiceDraftDto, InvoiceItemDto } from '@/types/invoice'

export default function InvoiceCreatePage() {
  const [params, setParams] = useSearchParams()
  const { propertyId } = useProperty()
  const contractId = params.get('contractId') ?? ''

  const contracts = useQuery({
    queryKey: ['contract', 'active-picker', propertyId],
    queryFn: () =>
      api.get<Paged<ContractListItemDto>>('/contract', {
        limit: 100,
        filters: { status: 'ACTIVE', propertyId },
      }),
  })

  const draft = useQuery({
    queryKey: ['invoice', 'draft', contractId],
    queryFn: () => api.get<InvoiceDraftDto>(`/invoice/draft-for-contract/${contractId}`),
    enabled: !!contractId,
    // Defaults are seeded into local form state once; refetching would not reset it anyway.
    refetchOnWindowFocus: false,
  })

  return (
    <div>
      <PageHeader title="Tạo hóa đơn" description="Hóa đơn định kỳ cho hợp đồng đang hiệu lực" />

      <div className="mb-6 max-w-md space-y-1">
        <Label>Hợp đồng</Label>
        <Select value={contractId} onValueChange={(v) => setParams({ contractId: v })}>
          <SelectTrigger>
            <SelectValue placeholder={contracts.isLoading ? 'Đang tải...' : 'Chọn hợp đồng'} />
          </SelectTrigger>
          <SelectContent>
            {(contracts.data?.items ?? []).map((c) => (
              <SelectItem key={c.id} value={c.id}>
                {c.code} - {c.roomName}
                {c.primaryTenantName ? ` - ${c.primaryTenantName}` : ''}
              </SelectItem>
            ))}
            {contractId && !contracts.data?.items.some((c) => c.id === contractId) && (
              <SelectItem value={contractId}>Hợp đồng đã chọn</SelectItem>
            )}
          </SelectContent>
        </Select>
      </div>

      {!contractId ? (
        <p className="text-sm text-muted-foreground">Vui lòng chọn hợp đồng để tạo hóa đơn.</p>
      ) : draft.isLoading ? (
        <div className="space-y-2">
          <Skeleton className="h-10 w-full" />
          <Skeleton className="h-40 w-full" />
        </div>
      ) : draft.error ? (
        <p className="text-sm text-destructive">{errorMessage(draft.error)}</p>
      ) : draft.data ? (
        <InvoiceForm key={contractId} draft={draft.data} />
      ) : null}
    </div>
  )
}

function InvoiceForm({ draft }: { draft: InvoiceDraftDto }) {
  const navigate = useNavigate()
  const qc = useQueryClient()
  const [start, setStart] = useState(draft.billingPeriodStart)
  const [end, setEnd] = useState(draft.billingPeriodEnd)
  const [due, setDue] = useState(draft.dueDate)
  const [notes, setNotes] = useState('')
  const [passPre, setPassPre] = useState(false)
  // Editable value per line index: helperValue for services, amount for other lines.
  const [items, setItems] = useState<InvoiceItemDto[]>(() =>
    draft.invoiceItems.filter((i) => i.calculationMethod !== 'PER_UNIT_TIERED'),
  )

  const setItem = (idx: number, patch: Partial<InvoiceItemDto>) =>
    setItems((cur) => cur.map((it, i) => (i === idx ? { ...it, ...patch } : it)))

  const computed = useMemo(
    () =>
      items.map((it) => {
        if (it.type === 'SERVICE_FEE' && it.calculationMethod) {
          return calculateServiceAmount(it.calculationMethod, it.price ?? 0, it.helperValue, it.oldHelperValue)
        }
        return { amount: it.amount, error: null as string | null }
      }),
    [items],
  )
  const total = roundMoney(computed.reduce((s, c) => s + c.amount, 0))
  const hasError = computed.some((c) => c.error)

  const mutation = useMutation({
    mutationFn: (saveAsDraft: boolean) => {
      const body: CreateInvoiceRequest = {
        contractId: draft.contractId,
        roomId: draft.roomId,
        propertyId: draft.propertyId,
        billingPeriodStart: start,
        billingPeriodEnd: end,
        dueDate: due,
        // Server drops client-sent carried-debt lines and recomputes SERVICE_FEE amounts.
        invoiceItems: items
          .map((it, i) => ({ ...it, amount: computed[i].amount }))
          .filter((it) => !isCarriedDebtItem(it)),
        notes: notes.trim() || null,
        isPassPreInvoice: passPre,
        saveAsDraft,
      }
      return api.post<InvoiceCreatedDto>('/invoice', body)
    },
    onSuccess: (res, saveAsDraft) => {
      toast.success(saveAsDraft ? 'Đã lưu hóa đơn nháp' : 'Đã phát hành hóa đơn')
      qc.invalidateQueries({ queryKey: ['invoice'] })
      qc.invalidateQueries({ queryKey: ['contract'] })
      qc.invalidateQueries({ queryKey: ['homepage'] })
      navigate(`/invoices/${res.id}`)
    },
    onError: toastError,
  })

  const submit = (saveAsDraft: boolean) => {
    if (hasError) return toast.error('Vui lòng kiểm tra lại chỉ số')
    if (!start || !end || !due) return toast.error('Vui lòng nhập đầy đủ kỳ hóa đơn và hạn thanh toán')
    mutation.mutate(saveAsDraft)
  }

  return (
    <div className="grid gap-6 lg:grid-cols-3">
      <div className="space-y-6 lg:col-span-2">
        <Card>
          <CardHeader>
            <CardTitle>Kỳ hóa đơn</CardTitle>
          </CardHeader>
          <CardContent className="grid gap-4 sm:grid-cols-3">
            <div className="space-y-1">
              <Label>Từ ngày</Label>
              <Input type="date" value={start} onChange={(e) => setStart(e.target.value)} />
            </div>
            <div className="space-y-1">
              <Label>Đến ngày</Label>
              <Input type="date" value={end} onChange={(e) => setEnd(e.target.value)} />
            </div>
            <div className="space-y-1">
              <Label>Hạn thanh toán</Label>
              <Input type="date" value={due} onChange={(e) => setDue(e.target.value)} />
            </div>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Khoản mục</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            {items.map((it, idx) => {
              const label = it.type === 'SERVICE_FEE' && it.calculationMethod ? helperLabel(it.calculationMethod) : null
              const c = computed[idx]
              const carried = isCarriedDebtItem(it)
              return (
                <div key={`${it.id ?? it.contractServiceId ?? it.name}-${idx}`} className="rounded-md border p-3">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      <span className="font-medium">{it.name}</span>
                      <StatusBadge kind="invoiceItemType" value={it.type} />
                      {it.calculationMethod && <StatusBadge kind="calculationMethod" value={it.calculationMethod} />}
                    </div>
                    <span className="font-medium">{formatMoney(c.amount)}</span>
                  </div>
                  {it.type === 'SERVICE_FEE' && (
                    <p className="mt-1 text-xs text-muted-foreground">Đơn giá: {formatMoney(it.price)}</p>
                  )}
                  {label && (
                    <div className="mt-2 grid gap-3 sm:grid-cols-2">
                      <div className="space-y-1">
                        <Label>{label}</Label>
                        <Input
                          type="number"
                          min={0}
                          step="any"
                          value={it.helperValue ?? ''}
                          onChange={(e) =>
                            setItem(idx, { helperValue: e.target.value === '' ? null : Number(e.target.value) })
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
                  {c.error && <p className="mt-1 text-sm text-destructive">{c.error}</p>}
                  {it.type !== 'SERVICE_FEE' && !carried && (
                    <div className="mt-2 max-w-xs space-y-1">
                      <Label>Số tiền</Label>
                      <Input
                        type="number"
                        min={0}
                        value={it.amount}
                        onChange={(e) => setItem(idx, { amount: Number(e.target.value) || 0 })}
                      />
                    </div>
                  )}
                  {carried && (
                    <p className="mt-1 text-xs text-muted-foreground">Nợ kỳ trước, không thể chỉnh sửa.</p>
                  )}
                </div>
              )
            })}
            {items.length === 0 && <p className="text-sm text-muted-foreground">Chưa có khoản mục nào.</p>}
          </CardContent>
        </Card>

        <Card>
          <CardContent className="space-y-3 pt-6">
            <div className="space-y-1">
              <Label>Ghi chú</Label>
              <Textarea value={notes} onChange={(e) => setNotes(e.target.value)} />
            </div>
            <label className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={passPre} onChange={(e) => setPassPre(e.target.checked)} />
              Không cộng dồn nợ từ hóa đơn trước
            </label>
          </CardContent>
        </Card>
      </div>

      <div>
        <Card className="sticky top-4">
          <CardHeader>
            <CardTitle>Tạm tính</CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            <p className="text-xs text-muted-foreground">
              Chỉ là số tạm tính ({formatDate(start)} - {formatDate(end)}). Tổng tiền cuối cùng do máy chủ tính và có
              thể cộng thêm nợ kỳ trước.
            </p>
            <p className="text-2xl font-bold">{formatMoney(total)}</p>
            <div className="flex flex-col gap-2">
              <Button variant="outline" disabled={mutation.isPending} onClick={() => submit(true)}>
                Lưu nháp
              </Button>
              <Button disabled={mutation.isPending} onClick={() => submit(false)}>
                Phát hành
              </Button>
              <Button variant="ghost" asChild>
                <Link to="/invoices">Hủy</Link>
              </Button>
            </div>
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
