import { useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { ArrowLeft } from 'lucide-react'
import EmptyState from '@/components/EmptyState'
import PageHeader from '@/components/PageHeader'
import StatusBadge from '@/components/StatusBadge'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { api } from '@/lib/api'
import { formatDate, formatDateTime, formatMoney } from '@/lib/format'
import type { ContractStatus } from '@/types/common'
import type { ContractChangeLogDto, ContractDetailDto } from '@/types/contract'
import ContractServicesTab from './ContractServicesTab'
import ContractTenantsTab from './ContractTenantsTab'
import ActivateDialog from './dialogs/ActivateDialog'
import CancelPreInvoiceDialog from './dialogs/CancelPreInvoiceDialog'
import ConfirmPaymentDialog from './dialogs/ConfirmPaymentDialog'
import RenewDialog from './dialogs/RenewDialog'
import TerminateDialog from './dialogs/TerminateDialog'

type DialogKind = 'activate' | 'confirm-payment' | 'renew' | 'terminate' | 'cancel-pre-invoice'
const DIALOG_KINDS: DialogKind[] = ['activate', 'confirm-payment', 'renew', 'terminate', 'cancel-pre-invoice']

// Which actions are available per status (brief §6.8).
const ACTIONS: Record<ContractStatus, DialogKind[]> = {
  DRAFT: [],
  WAITING_PAYMENT_INVOICE: ['confirm-payment', 'cancel-pre-invoice', 'terminate'],
  PENDING_START: ['activate', 'terminate'],
  ACTIVE: ['renew', 'terminate'],
  EXPIRED: ['renew', 'terminate'],
  ENDED: [],
  TERMINATED_EARLY: [],
}

const ACTION_LABEL: Record<DialogKind, string> = {
  activate: 'Kích hoạt',
  'confirm-payment': 'Xác nhận thanh toán',
  renew: 'Gia hạn',
  terminate: 'Kết thúc hợp đồng',
  'cancel-pre-invoice': 'Hủy hóa đơn đầu',
}

function Info({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <div className="text-xs text-muted-foreground">{label}</div>
      <div className="font-medium">{children}</div>
    </div>
  )
}

export default function ContractDetailPage() {
  const { id = '' } = useParams()
  const [searchParams, setSearchParams] = useSearchParams()
  const [dialog, setDialog] = useState<DialogKind | null>(null)

  const { data: contract, isLoading, error } = useQuery({
    queryKey: ['contract', id],
    queryFn: () => api.get<ContractDetailDto>(`/contract/${id}`),
    enabled: !!id,
  })

  const history = useQuery({
    queryKey: ['contract', id, 'history'],
    queryFn: () => api.get<ContractChangeLogDto[]>(`/contract/${id}/history`),
    enabled: !!id,
  })

  // Deep link from the room action engine: open the matching dialog once, then drop the param.
  const actionParam = searchParams.get('action')
  if (actionParam && contract && (DIALOG_KINDS as string[]).includes(actionParam) && dialog !== actionParam) {
    setDialog(actionParam as DialogKind)
  }
  useEffect(() => {
    if (!actionParam || !contract) return
    const next = new URLSearchParams(searchParams)
    next.delete('action')
    setSearchParams(next, { replace: true })
  }, [actionParam, contract, searchParams, setSearchParams])

  if (isLoading) return <Skeleton className="h-64 w-full" />
  if (error || !contract) {
    return <EmptyState title="Không tìm thấy hợp đồng" description={error ? (error as Error).message : undefined} />
  }

  const editable = contract.status !== 'ENDED' && contract.status !== 'TERMINATED_EARLY'
  const canInvoice = contract.status === 'ACTIVE' || contract.status === 'EXPIRED'
  const close = (o: boolean) => !o && setDialog(null)

  return (
    <div>
      <PageHeader
        title={`Hợp đồng ${contract.code}`}
        description={`Phòng ${contract.roomName}`}
        actions={
          <>
            <Button variant="outline" asChild>
              <Link to="/contracts">
                <ArrowLeft /> Danh sách
              </Link>
            </Button>
            <StatusBadge kind="contract" value={contract.status} />
            {canInvoice && (
              <Button variant="outline" asChild>
                <Link to={`/invoices/new?contractId=${contract.id}`}>Tạo hóa đơn</Link>
              </Button>
            )}
            {ACTIONS[contract.status].map((k) => (
              <Button key={k} variant={k === 'terminate' ? 'destructive' : 'default'} onClick={() => setDialog(k)}>
                {ACTION_LABEL[k]}
              </Button>
            ))}
          </>
        }
      />

      <Card className="mb-6">
        <CardContent className="grid grid-cols-2 gap-4 pt-6 md:grid-cols-4">
          <Info label="Ngày bắt đầu">{formatDate(contract.startDate)}</Info>
          <Info label="Ngày kết thúc">{contract.endDate ? formatDate(contract.endDate) : 'Không thời hạn'}</Info>
          <Info label="Giá thuê">{formatMoney(contract.rentAmountAgreed)}</Info>
          <Info label="Tiền cọc">{formatMoney(contract.depositAmountPaid)}</Info>
          <Info label="Ngày thanh toán hằng tháng">{contract.paymentDueDay}</Info>
          <Info label="Số người ở cùng">{contract.partnerClientCount}</Info>
          <Info label="Phòng trả trước">{contract.isPrepaidRoom ? 'Có' : 'Không'}</Info>
          <Info label="Ghi nợ sang hóa đơn sau">{contract.carryDebtToNextInvoice ? 'Có' : 'Không'}</Info>
          {contract.notes && (
            <div className="col-span-2 md:col-span-4">
              <Info label="Ghi chú">{contract.notes}</Info>
            </div>
          )}
        </CardContent>
      </Card>

      <Tabs defaultValue="tenants">
        <TabsList>
          <TabsTrigger value="tenants">Người thuê</TabsTrigger>
          <TabsTrigger value="services">Dịch vụ</TabsTrigger>
          <TabsTrigger value="invoices">Hóa đơn</TabsTrigger>
          <TabsTrigger value="history">Lịch sử</TabsTrigger>
        </TabsList>
        <TabsContent value="tenants">
          <ContractTenantsTab contract={contract} editable={editable} />
        </TabsContent>
        <TabsContent value="services">
          <ContractServicesTab contract={contract} editable={editable} />
        </TabsContent>
        <TabsContent value="invoices">
          {contract.invoices.length === 0 ? (
            <EmptyState title="Chưa có hóa đơn" />
          ) : (
            <div className="rounded-md border">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Mã</TableHead>
                    <TableHead>Kỳ thanh toán</TableHead>
                    <TableHead>Hạn</TableHead>
                    <TableHead className="text-right">Tổng</TableHead>
                    <TableHead className="text-right">Đã thu</TableHead>
                    <TableHead className="text-right">Còn lại</TableHead>
                    <TableHead>Trạng thái</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {contract.invoices.map((i) => (
                    <TableRow key={i.id}>
                      <TableCell>
                        <Link to={`/invoices/${i.id}`} className="font-medium text-primary hover:underline">
                          {i.code}
                        </Link>
                      </TableCell>
                      <TableCell>
                        {formatDate(i.billingPeriodStart)} - {formatDate(i.billingPeriodEnd)}
                      </TableCell>
                      <TableCell>{formatDate(i.dueDate)}</TableCell>
                      <TableCell className="text-right">{formatMoney(i.totalAmount)}</TableCell>
                      <TableCell className="text-right">{formatMoney(i.paidAmount)}</TableCell>
                      <TableCell className="text-right">{formatMoney(i.remainingAmount)}</TableCell>
                      <TableCell>
                        <StatusBadge kind="invoice" value={i.status} />
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </div>
          )}
        </TabsContent>
        <TabsContent value="history">
          {!history.data || history.data.length === 0 ? (
            <EmptyState title="Chưa có lịch sử thay đổi" />
          ) : (
            <ul className="space-y-3">
              {history.data.map((h) => (
                <li key={h.id} className="rounded-md border p-3">
                  <div className="flex flex-wrap items-center gap-2">
                    <StatusBadge kind="changeType" value={h.changeType} />
                    <span className="text-sm text-muted-foreground">
                      {formatDateTime(h.createdAt)} · {h.actor === 'SYSTEM' ? 'Hệ thống' : 'Người dùng'}
                    </span>
                  </div>
                  {h.changeReason && <p className="mt-1 text-sm">{h.changeReason}</p>}
                  {h.details.length > 0 && (
                    <ul className="mt-1 space-y-0.5 text-sm text-muted-foreground">
                      {h.details.map((d) => (
                        <li key={d.id}>
                          {d.field}: {d.oldValue ?? '—'} → {d.newValue ?? '—'}
                        </li>
                      ))}
                    </ul>
                  )}
                </li>
              ))}
            </ul>
          )}
        </TabsContent>
      </Tabs>

      <ConfirmPaymentDialog contract={contract} open={dialog === 'confirm-payment'} onOpenChange={close} />
      <CancelPreInvoiceDialog contract={contract} open={dialog === 'cancel-pre-invoice'} onOpenChange={close} />
      <ActivateDialog contract={contract} open={dialog === 'activate'} onOpenChange={close} />
      <TerminateDialog contract={contract} open={dialog === 'terminate'} onOpenChange={close} />
      <RenewDialog contract={contract} open={dialog === 'renew'} onOpenChange={close} />
    </div>
  )
}
