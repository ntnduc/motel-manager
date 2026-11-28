import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Eye, Pencil, Plus, Search, Trash2 } from 'lucide-react'
import { toast } from 'sonner'
import ConfirmDialog from '@/components/ConfirmDialog'
import DataTablePagination from '@/components/DataTablePagination'
import EmptyState from '@/components/EmptyState'
import PageHeader from '@/components/PageHeader'
import StatusBadge from '@/components/StatusBadge'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { api } from '@/lib/api'
import { errorMessage } from '@/lib/errors'
import { formatMoney } from '@/lib/format'
import { useDebounce } from '@/lib/useDebounce'
import type { Paged } from '@/types/common'
import type { PropertyDto } from '@/types/property'

const LIMIT = 20

export default function PropertyListPage() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [search, setSearch] = useState('')
  const [offset, setOffset] = useState(0)
  const [toDelete, setToDelete] = useState<PropertyDto | null>(null)
  const globalKey = useDebounce(search.trim(), 300)

  const { data, isLoading, isError, error } = useQuery({
    queryKey: ['property', 'list', globalKey, offset],
    queryFn: () => api.get<Paged<PropertyDto>>('/property', { limit: LIMIT, offset, globalKey }),
    placeholderData: keepPreviousData,
  })

  const remove = useMutation({
    mutationFn: (id: string) => api.del(`/property/${id}`),
    onSuccess: () => {
      toast.success('Đã xóa tài sản')
      void queryClient.invalidateQueries({ queryKey: ['property'] })
    },
  })

  return (
    <div>
      <PageHeader
        title="Tài sản"
        description="Quản lý nhà trọ, tòa nhà của bạn"
        actions={
          <Button onClick={() => navigate('/properties/new')}>
            <Plus className="mr-1 h-4 w-4" /> Thêm tài sản
          </Button>
        }
      />
      <div className="relative mb-4 max-w-sm">
        <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
        <Input
          className="pl-9"
          placeholder="Tìm theo tên, địa chỉ..."
          value={search}
          onChange={(e) => {
            setSearch(e.target.value)
            setOffset(0)
          }}
        />
      </div>

      {isError ? (
        <p className="text-sm text-destructive">{errorMessage(error)}</p>
      ) : isLoading ? (
        <p className="text-sm text-muted-foreground">Đang tải...</p>
      ) : !data || data.items.length === 0 ? (
        <EmptyState
          title="Chưa có tài sản"
          description={globalKey ? 'Không tìm thấy tài sản phù hợp' : 'Hãy thêm tài sản đầu tiên của bạn'}
        />
      ) : (
        <>
          <div className="rounded-md border">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Tên</TableHead>
                  <TableHead>Địa chỉ</TableHead>
                  <TableHead className="text-right">Số phòng</TableHead>
                  <TableHead className="text-right">Giá thuê mặc định</TableHead>
                  <TableHead>Tình trạng</TableHead>
                  <TableHead className="w-[140px]" />
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((p) => (
                  <TableRow key={p.id}>
                    <TableCell className="font-medium">
                      <Link to={`/properties/${p.id}`} className="hover:underline">
                        {p.name}
                      </Link>
                    </TableCell>
                    <TableCell className="max-w-[320px] truncate" title={p.fullAddress}>
                      {p.fullAddress}
                    </TableCell>
                    <TableCell className="text-right">{p.totalRoom}</TableCell>
                    <TableCell className="text-right">{formatMoney(p.defaultRoomRent)}</TableCell>
                    <TableCell>
                      <StatusBadge kind="propertyRooms" value={p.statusRooms} />
                    </TableCell>
                    <TableCell className="text-right">
                      <Button variant="ghost" size="icon" aria-label="Xem" onClick={() => navigate(`/properties/${p.id}`)}>
                        <Eye className="h-4 w-4" />
                      </Button>
                      <Button
                        variant="ghost"
                        size="icon"
                        aria-label="Sửa"
                        onClick={() => navigate(`/properties/${p.id}/edit`)}
                      >
                        <Pencil className="h-4 w-4" />
                      </Button>
                      <Button variant="ghost" size="icon" aria-label="Xóa" onClick={() => setToDelete(p)}>
                        <Trash2 className="h-4 w-4 text-destructive" />
                      </Button>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>
          <DataTablePagination total={data.total} limit={LIMIT} offset={offset} onOffsetChange={setOffset} />
        </>
      )}

      <ConfirmDialog
        open={!!toDelete}
        onOpenChange={(o) => !o && setToDelete(null)}
        title="Xóa tài sản"
        description={`Bạn có chắc muốn xóa "${toDelete?.name ?? ''}"? Toàn bộ phòng và dịch vụ của tài sản sẽ bị xóa.`}
        confirmText="Xóa"
        destructive
        onConfirm={() => remove.mutateAsync(toDelete!.id)}
      />
    </div>
  )
}
