import { useEffect, useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import PageHeader from '@/components/PageHeader'
import ConfirmDialog from '@/components/ConfirmDialog'
import StatusBadge from '@/components/StatusBadge'
import EmptyState from '@/components/EmptyState'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { api } from '@/lib/api'
import { errorMessage } from '@/lib/errors'
import { formatDate, formatDateTime, formatMoney } from '@/lib/format'
import { isCarriedDebtItem } from '@/lib/serviceCalc'
import type { InvoiceCreatedDto, InvoiceDetailDto } from '@/types/invoice'
import CancelInvoiceDialog from './dialogs/CancelInvoiceDialog'
import EditInvoiceItemsDialog from './dialogs/EditInvoiceItemsDialog'
import PayInvoiceDialog from './dialogs/PayInvoiceDialog'
import { canCancel, canPay, daysLate } from './invoiceUi'

export default function InvoiceDetailPage() {
  const { id = '' } = useParams()
  const [searchParams, setSearchParams] = useSearchParams()
  const qc = useQueryClient()
  const [payOpen, setPayOpen] = useState(false)
  const [cancelOpen, setCancelOpen] = useState(false)
  const [editOpen, setEditOpen] = useState(false)
  const [confirmOpen, setConfirmOpen] = useState(false)

  const { data: inv, isLoading, error } = useQuery({
    queryKey: ['invoice', 'detail', id],
    queryFn: () => api.get<InvoiceDetailDto>(`/invoice/${id}`),
    enabled: !!id,
  })

  const confirm = useMutation({
    mutationFn: () => api.patch<InvoiceCreatedDto>(`/invoice/confirm/${id}`),
    onSuccess: () => {
      toast.success('Đã xác nhận hóa đơn')
      qc.invalidateQueries({ queryKey: ['invoice'] })
      qc.invalidateQueries({ queryKey: ['contract'] })
      qc.invalidateQueries({ queryKey: ['homepage'] })
    },
  })

  // Deep link ?action=pay opens the pay dialog once, then the param is removed.
  const action = searchParams.get('action')
  const status = inv?.status
  useEffect(() => {
    if (action !== 'pay' || !status) return
    if (canPay(status)) setPayOpen(true) // eslint-disable-line react-hooks/set-state-in-effect
    setSearchParams(
      (p) => {
        p.delete('action')
        return p
      },
      { replace: true },
    )
  }, [action, status, setSearchParams])

  if (isLoading) return <Skeleton className="h-64 w-full" />
  if (error) return <p className="text-sm text-destructive">{errorMessage(error)}</p>
  if (!inv) return <EmptyState title="Không tìm thấy hóa đơn" />

  const late = daysLate(inv.status, inv.dueDate)
  const isDraft = inv.status === 'DRAFT'

  return (
    <div className="space-y-6">
      <PageHeader
        title={`Hóa đơn ${inv.code}`}
        description={`${inv.property.name} - ${inv.room.name}`}
        actions={
          <>
            <Button variant="outline" asChild>
              <Link to={`/contracts/${inv.contract.id}`}>Hợp đồng {inv.contract.code}</Link>
            </Button>
            {isDraft && <Button onClick={() => setConfirmOpen(true)}>Xác nhận hóa đơn</Button>}
            {isDraft && (
              <Button variant="outline" onClick={() => setEditOpen(true)}>
                Chỉnh sửa khoản mục
              </Button>
            )}
            {canPay(inv.status) && <Button onClick={() => setPayOpen(true)}>Ghi nhận thanh toán</Button>}
            {canCancel(inv.status) && (
              <Button variant="destructive" onClick={() => setCancelOpen(true)}>
                Hủy hóa đơn
              </Button>
            )}
          </>
        }
      />

      <Card>
        <CardContent className="grid gap-4 pt-6 sm:grid-cols-2 lg:grid-cols-4">
          <Info label="Trạng thái">
            <div className="flex flex-wrap items-center gap-1">
              <StatusBadge kind="invoice" value={inv.status} />
              {late > 0 && (
                <Badge variant="outline" className="border-transparent bg-red-100 text-red-800">
                  Trễ {late} ngày
                </Badge>
              )}
            </div>
          </Info>
          <Info label="Kỳ hóa đơn">
            {formatDate(inv.billingPeriodStart)} - {formatDate(inv.billingPeriodEnd)}
          </Info>
          <Info label="Hạn thanh toán">{formatDate(inv.dueDate)}</Info>
          <Info label="Ngày tạo">{formatDateTime(inv.createdAt)}</Info>
          <Info label="Người thuê">
            {inv.tenants.filter((t) => t.isActiveInContract).map((t) => t.name).join(', ') || '-'}
          </Info>
          <Info label="Địa chỉ">{inv.property.address}</Info>
          {inv.notes && <Info label="Ghi chú">{inv.notes}</Info>}
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Khoản mục</CardTitle>
        </CardHeader>
        <CardContent>
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Tên</TableHead>
                <TableHead>Loại</TableHead>
                <TableHead className="text-right">Số tiền</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {inv.invoiceItems.map((it, i) => (
                <TableRow key={it.id ?? i}>
                  <TableCell>
                    {it.name}
                    {isCarriedDebtItem(it) && (
                      <span className="ml-2 text-xs text-muted-foreground">(nợ kỳ trước)</span>
                    )}
                    {it.type === 'SERVICE_FEE' && it.helperValue != null && (
                      <span className="ml-2 text-xs text-muted-foreground">
                        {it.calculationMethod === 'PER_UNIT_SIMPLE'
                          ? `${it.oldHelperValue ?? 0} → ${it.helperValue}`
                          : `x ${it.helperValue}`}
                      </span>
                    )}
                  </TableCell>
                  <TableCell>
                    <StatusBadge kind="invoiceItemType" value={it.type} />
                  </TableCell>
                  <TableCell className="text-right">{formatMoney(it.amount)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
          <div className="mt-4 ml-auto max-w-xs space-y-1 text-sm">
            <Row label="Tổng tiền" value={formatMoney(inv.totalAmount)} bold />
            <Row label="Đã thanh toán" value={formatMoney(inv.paidAmount)} />
            <Row label="Còn lại" value={formatMoney(inv.remainingAmount)} bold />
            {inv.carriedOverAmount > 0 && (
              <Row label="Nợ chuyển sang kỳ sau" value={formatMoney(inv.carriedOverAmount)} />
            )}
          </div>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Thanh toán</CardTitle>
        </CardHeader>
        <CardContent>
          {inv.payments.length === 0 ? (
            <EmptyState title="Chưa có thanh toán" />
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Ngày</TableHead>
                  <TableHead>Phương thức</TableHead>
                  <TableHead>Ghi chú</TableHead>
                  <TableHead className="text-right">Số tiền</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {inv.payments.map((p) => (
                  <TableRow key={p.id}>
                    <TableCell>{formatDate(p.paymentDate)}</TableCell>
                    <TableCell>
                      <StatusBadge kind="paymentMethod" value={p.paymentMethod} />
                    </TableCell>
                    <TableCell>{p.notes}</TableCell>
                    <TableCell className="text-right">{formatMoney(p.amount)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
        </CardContent>
      </Card>

      <ConfirmDialog
        open={confirmOpen}
        onOpenChange={setConfirmOpen}
        title="Xác nhận hóa đơn"
        description="Hóa đơn sẽ chuyển sang trạng thái chờ thanh toán."
        onConfirm={() => confirm.mutateAsync()}
      />
      {editOpen && (
        <EditInvoiceItemsDialog open onOpenChange={setEditOpen} invoiceId={inv.id} items={inv.invoiceItems} />
      )}
      {payOpen && <PayInvoiceDialog open onOpenChange={setPayOpen} invoiceId={inv.id} remaining={inv.remainingAmount} />}
      {cancelOpen && <CancelInvoiceDialog open onOpenChange={setCancelOpen} invoiceId={inv.id} />}
    </div>
  )
}

function Info({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <p className="text-xs text-muted-foreground">{label}</p>
      <div className="text-sm font-medium">{children}</div>
    </div>
  )
}

function Row({ label, value, bold }: { label: string; value: string; bold?: boolean }) {
  return (
    <div className={`flex justify-between ${bold ? 'font-semibold' : ''}`}>
      <span>{label}</span>
      <span>{value}</span>
    </div>
  )
}
