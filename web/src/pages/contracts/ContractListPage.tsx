import { useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useNavigate } from 'react-router-dom'
import { Plus, Search } from 'lucide-react'
import DataTablePagination from '@/components/DataTablePagination'
import EmptyState from '@/components/EmptyState'
import PageHeader from '@/components/PageHeader'
import StatusBadge from '@/components/StatusBadge'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useProperty } from '@/context/PropertyContext'
import { api } from '@/lib/api'
import { toastError } from '@/lib/errors'
import { formatDate, formatMoney } from '@/lib/format'
import { contractStatusInfo } from '@/lib/labels'
import { useDebounce } from '@/lib/useDebounce'
import type { Paged } from '@/types/common'
import type { ContractListItemDto } from '@/types/contract'

const LIMIT = 20
const ALL = 'ALL'

export default function ContractListPage() {
  const { propertyId } = useProperty()
  const navigate = useNavigate()
  const [status, setStatus] = useState(ALL)
  const [search, setSearch] = useState('')
  const debounced = useDebounce(search)
  // The page offset is tied to the filter set, so changing a filter resets to page 1.
  const filterKey = `${debounced}|${status}|${propertyId ?? ''}`
  const [page, setPage] = useState({ key: filterKey, offset: 0 })
  const offset = page.key === filterKey ? page.offset : 0
  const setOffset = (o: number) => setPage({ key: filterKey, offset: o })

  const { data, isLoading, error } = useQuery({
    queryKey: ['contracts', 'list', { propertyId, status, debounced, offset }],
    queryFn: () =>
      api.get<Paged<ContractListItemDto>>('/contract', {
        limit: LIMIT,
        offset,
        globalKey: debounced.trim(),
        filters: { propertyId, status: status === ALL ? undefined : status },
        sort: { createdAt: 'DESC' },
      }),
  })

  useEffect(() => {
    if (error) toastError(error)
  }, [error])

  return (
    <div>
      <PageHeader
        title="Hợp đồng"
        actions={
          <Button asChild>
            <Link to="/contracts/new">
              <Plus /> Tạo hợp đồng
            </Link>
          </Button>
        }
      />
      <div className="mb-4 flex flex-col gap-2 sm:flex-row">
        <div className="relative flex-1">
          <Search className="absolute left-3 top-3 h-4 w-4 text-muted-foreground" />
          <Input
            className="pl-9"
            placeholder="Tìm theo mã, người thuê, phòng..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
        </div>
        <Select value={status} onValueChange={setStatus}>
          <SelectTrigger className="sm:w-60">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Tất cả trạng thái</SelectItem>
            {Object.entries(contractStatusInfo).map(([k, v]) => (
              <SelectItem key={k} value={k}>
                {v.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>

      {isLoading ? (
        <div className="space-y-2">
          {Array.from({ length: 5 }).map((_, i) => (
            <Skeleton key={i} className="h-12 w-full" />
          ))}
        </div>
      ) : !data || data.items.length === 0 ? (
        <EmptyState title="Chưa có hợp đồng" />
      ) : (
        <>
          <div className="rounded-md border">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Mã</TableHead>
                  <TableHead>Phòng</TableHead>
                  <TableHead>Người thuê chính</TableHead>
                  <TableHead>Thời hạn</TableHead>
                  <TableHead className="text-right">Giá thuê</TableHead>
                  <TableHead className="text-right">Tiền cọc</TableHead>
                  <TableHead>Trạng thái</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((c) => (
                  <TableRow key={c.id} className="cursor-pointer" onClick={() => navigate(`/contracts/${c.id}`)}>
                    <TableCell className="font-medium">{c.code}</TableCell>
                    <TableCell>{c.roomName}</TableCell>
                    <TableCell>{c.primaryTenantName ?? '—'}</TableCell>
                    <TableCell>
                      {formatDate(c.startDate)} - {c.endDate ? formatDate(c.endDate) : 'Không thời hạn'}
                    </TableCell>
                    <TableCell className="text-right">{formatMoney(c.rentAmountAgreed)}</TableCell>
                    <TableCell className="text-right">{formatMoney(c.depositAmountPaid)}</TableCell>
                    <TableCell>
                      <StatusBadge kind="contract" value={c.status} />
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>
          <DataTablePagination total={data.total} limit={LIMIT} offset={offset} onOffsetChange={setOffset} />
        </>
      )}
    </div>
  )
}
