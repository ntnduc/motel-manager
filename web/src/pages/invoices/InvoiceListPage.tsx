import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { useQuery, keepPreviousData } from '@tanstack/react-query'
import { Plus, Search } from 'lucide-react'
import PageHeader from '@/components/PageHeader'
import StatusBadge from '@/components/StatusBadge'
import DataTablePagination from '@/components/DataTablePagination'
import EmptyState from '@/components/EmptyState'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { api } from '@/lib/api'
import { errorMessage } from '@/lib/errors'
import { formatDate, formatMoney } from '@/lib/format'
import { invoiceStatusInfo } from '@/lib/labels'
import { cn } from '@/lib/utils'
import { useDebounce } from '@/lib/useDebounce'
import { useProperty } from '@/context/PropertyContext'
import type { InvoiceStatus, Paged } from '@/types/common'
import type { InvoiceListItemDto } from '@/types/invoice'
import { daysLate } from './invoiceUi'

const LIMIT = 20
const STATUSES = Object.keys(invoiceStatusInfo) as InvoiceStatus[]

export default function InvoiceListPage() {
  const navigate = useNavigate()
  const { propertyId } = useProperty()
  const [search, setSearch] = useState('')
  const [statuses, setStatuses] = useState<InvoiceStatus[]>([])
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [overdue, setOverdue] = useState(false)
  const [offset, setOffset] = useState(0)
  const globalKey = useDebounce(search.trim())

  const params = {
    limit: LIMIT,
    offset,
    globalKey: globalKey || undefined,
    filters: {
      propertyId,
      statuses: statuses.length ? statuses.join(',') : undefined,
      createdFrom: from || undefined,
      createdTo: to || undefined,
      overdue: overdue ? true : undefined,
    },
  }

  const { data, isLoading, error } = useQuery({
    queryKey: ['invoice', 'list', params],
    queryFn: () => api.get<Paged<InvoiceListItemDto>>('/invoice', params),
    placeholderData: keepPreviousData,
  })

  const reset = () => setOffset(0)
  const toggleStatus = (s: InvoiceStatus) => {
    setStatuses((cur) => (cur.includes(s) ? cur.filter((x) => x !== s) : [...cur, s]))
    reset()
  }

  return (
    <div>
      <PageHeader
        title="Hóa đơn"
        description="Quản lý hóa đơn và thanh toán"
        actions={
          <Button asChild>
            <Link to="/invoices/new">
              <Plus className="h-4 w-4" /> Tạo hóa đơn
            </Link>
          </Button>
        }
      />

      <div className="mb-4 space-y-3">
        <div className="relative max-w-md">
          <Search className="absolute left-2.5 top-2.5 h-4 w-4 text-muted-foreground" />
          <Input
            className="pl-8"
            placeholder="Tìm theo mã hóa đơn, phòng, hợp đồng, người thuê..."
            value={search}
            onChange={(e) => {
              setSearch(e.target.value)
              reset()
            }}
          />
        </div>
        <div className="flex flex-wrap gap-2">
          {STATUSES.map((s) => (
            <button
              key={s}
              type="button"
              onClick={() => toggleStatus(s)}
              className={cn(
                'rounded-full border px-3 py-1 text-xs transition-colors',
                statuses.includes(s) ? 'border-primary bg-primary text-primary-foreground' : 'hover:bg-muted',
              )}
            >
              {invoiceStatusInfo[s].label}
            </button>
          ))}
        </div>
        <div className="flex flex-wrap items-end gap-3">
          <div className="space-y-1">
            <Label htmlFor="inv-from">Tạo từ ngày</Label>
            <Input
              id="inv-from"
              type="date"
              value={from}
              onChange={(e) => {
                setFrom(e.target.value)
                reset()
              }}
            />
          </div>
          <div className="space-y-1">
            <Label htmlFor="inv-to">Đến ngày</Label>
            <Input
              id="inv-to"
              type="date"
              value={to}
              onChange={(e) => {
                setTo(e.target.value)
                reset()
              }}
            />
          </div>
          <label className="flex items-center gap-2 pb-2 text-sm">
            <input
              type="checkbox"
              checked={overdue}
              onChange={(e) => {
                setOverdue(e.target.checked)
                reset()
              }}
            />
            Chỉ hóa đơn quá hạn
          </label>
        </div>
      </div>

      {error ? (
        <p className="text-sm text-destructive">{errorMessage(error)}</p>
      ) : isLoading ? (
        <div className="space-y-2">
          {Array.from({ length: 5 }).map((_, i) => (
            <Skeleton key={i} className="h-10 w-full" />
          ))}
        </div>
      ) : !data || data.items.length === 0 ? (
        <EmptyState title="Chưa có hóa đơn" description="Không tìm thấy hóa đơn phù hợp" />
      ) : (
        <>
          <div className="rounded-md border">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Mã</TableHead>
                  <TableHead>Phòng</TableHead>
                  <TableHead>Hợp đồng</TableHead>
                  <TableHead>Kỳ</TableHead>
                  <TableHead>Hạn thanh toán</TableHead>
                  <TableHead className="text-right">Tổng tiền</TableHead>
                  <TableHead className="text-right">Còn lại</TableHead>
                  <TableHead>Trạng thái</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((inv) => {
                  const late = daysLate(inv.status, inv.dueDate)
                  return (
                    <TableRow
                      key={inv.id}
                      className="cursor-pointer"
                      onClick={() => navigate(`/invoices/${inv.id}`)}
                    >
                      <TableCell className="font-medium">{inv.code}</TableCell>
                      <TableCell>{inv.roomName}</TableCell>
                      <TableCell>{inv.contractCode}</TableCell>
                      <TableCell className="whitespace-nowrap">
                        {formatDate(inv.billingPeriodStart)} - {formatDate(inv.billingPeriodEnd)}
                      </TableCell>
                      <TableCell>{formatDate(inv.dueDate)}</TableCell>
                      <TableCell className="text-right">{formatMoney(inv.totalAmount)}</TableCell>
                      <TableCell className="text-right">{formatMoney(inv.remainingAmount)}</TableCell>
                      <TableCell>
                        <div className="flex flex-wrap items-center gap-1">
                          <StatusBadge kind="invoice" value={inv.status} />
                          {late > 0 && (
                            <Badge variant="outline" className="border-transparent bg-red-100 text-red-800">
                              Trễ {late} ngày
                            </Badge>
                          )}
                        </div>
                      </TableCell>
                    </TableRow>
                  )
                })}
              </TableBody>
            </Table>
          </div>
          <DataTablePagination total={data.total} limit={data.limit} offset={data.offset} onOffsetChange={setOffset} />
        </>
      )}
    </div>
  )
}
