import { useMemo, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { AlertTriangle, MoreVertical, Pencil, Plus, Trash2 } from 'lucide-react'
import PageHeader from '@/components/PageHeader'
import EmptyState from '@/components/EmptyState'
import ConfirmDialog from '@/components/ConfirmDialog'
import StatusBadge from '@/components/StatusBadge'
import RoomActionButtons from '@/components/RoomActionButtons'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { api } from '@/lib/api'
import { errorMessage } from '@/lib/errors'
import { formatMoney } from '@/lib/format'
import { useDebounce } from '@/lib/useDebounce'
import { useProperty } from '@/context/PropertyContext'
import type { Paged } from '@/types/common'
import type { RoomDto } from '@/types/room'
import RoomFormDialog from './RoomFormDialog'

export default function RoomGridPage() {
  const { propertyId } = useProperty()
  const qc = useQueryClient()
  const [searchParams] = useSearchParams()
  const [search, setSearch] = useState(searchParams.get('q') ?? '')
  const globalKey = useDebounce(search.trim(), 300)
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<RoomDto | null>(null)
  const [deleting, setDeleting] = useState<RoomDto | null>(null)

  const { data, isLoading, error } = useQuery({
    queryKey: ['rooms', 'grid', propertyId, globalKey],
    queryFn: () =>
      api.get<Paged<RoomDto>>('/rooms', {
        limit: 100,
        globalKey,
        filters: { propertyId },
        sort: { name: 'ASC' },
      }),
  })

  const deleteMutation = useMutation({
    mutationFn: (id: string) => api.del<unknown>(`/rooms/${id}`),
    onSuccess: () => {
      toast.success('Đã xóa phòng')
      void qc.invalidateQueries({ queryKey: ['rooms'] })
      void qc.invalidateQueries({ queryKey: ['homepage'] })
    },
  })

  // property -> floor -> rooms
  const groups = useMemo(() => {
    const byProperty = new Map<string, { name: string; floors: Map<number | null, RoomDto[]> }>()
    for (const r of data?.items ?? []) {
      let p = byProperty.get(r.propertyId)
      if (!p) byProperty.set(r.propertyId, (p = { name: r.propertyName, floors: new Map() }))
      const list = p.floors.get(r.floor) ?? []
      list.push(r)
      p.floors.set(r.floor, list)
    }
    return [...byProperty.entries()].map(([id, p]) => ({
      id,
      name: p.name,
      floors: [...p.floors.entries()].sort(([a], [b]) => (a ?? Infinity) - (b ?? Infinity)),
    }))
  }, [data])

  const openCreate = () => {
    setEditing(null)
    setFormOpen(true)
  }

  return (
    <div>
      <PageHeader
        title="Phòng"
        description="Quản lý phòng theo tài sản và tầng"
        actions={
          <>
            <Input
              className="w-56"
              placeholder="Tìm phòng..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
            <Button onClick={openCreate}>
              <Plus className="mr-2 h-4 w-4" /> Thêm phòng
            </Button>
          </>
        }
      />

      {isLoading && (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
          {Array.from({ length: 8 }).map((_, i) => (
            <Skeleton key={i} className="h-36" />
          ))}
        </div>
      )}
      {error && <p className="text-sm text-destructive">{errorMessage(error)}</p>}
      {data && groups.length === 0 && (
        <EmptyState
          title="Chưa có phòng"
          description="Thêm phòng mới hoặc đổi từ khóa tìm kiếm"
          action={<Button onClick={openCreate}>Thêm phòng</Button>}
        />
      )}

      <div className="space-y-8">
        {groups.map((g) => (
          <section key={g.id} className="space-y-4">
            <h2 className="text-lg font-semibold">{g.name}</h2>
            {g.floors.map(([floor, rooms]) => (
              <div key={String(floor)} className="space-y-2">
                <h3 className="text-sm font-medium text-muted-foreground">
                  {floor == null ? 'Chưa phân tầng' : `Tầng ${floor}`}
                </h3>
                <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
                  {rooms.map((r) => (
                    <Card key={r.id}>
                      <CardContent className="space-y-2 p-4">
                        <div className="flex items-start justify-between gap-2">
                          <div className="min-w-0">
                            <div className="flex items-center gap-1 font-semibold">
                              <span className="truncate">{r.name}</span>
                              {r.hasOverdueAlert && (
                                <span title={r.overdueAlertMessage ?? 'Có hóa đơn quá hạn'}>
                                  <AlertTriangle className="h-4 w-4 shrink-0 text-red-600" />
                                </span>
                              )}
                            </div>
                            <p className="text-sm text-muted-foreground">{formatMoney(r.rentAmount)}</p>
                          </div>
                          <DropdownMenu>
                            <DropdownMenuTrigger asChild>
                              <Button variant="ghost" size="icon" className="h-8 w-8" aria-label="Thao tác">
                                <MoreVertical className="h-4 w-4" />
                              </Button>
                            </DropdownMenuTrigger>
                            <DropdownMenuContent align="end">
                              <RoomActionButtons actions={r.actions} variant="menu" />
                              {r.actions.length > 0 && <DropdownMenuSeparator />}
                              <DropdownMenuItem
                                onSelect={() => {
                                  setEditing(r)
                                  setFormOpen(true)
                                }}
                              >
                                <Pencil className="mr-2 h-4 w-4" /> Sửa
                              </DropdownMenuItem>
                              <DropdownMenuItem
                                className="text-destructive focus:text-destructive"
                                onSelect={() => setDeleting(r)}
                              >
                                <Trash2 className="mr-2 h-4 w-4" /> Xóa
                              </DropdownMenuItem>
                            </DropdownMenuContent>
                          </DropdownMenu>
                        </div>
                        <div className="flex flex-wrap items-center gap-2">
                          <StatusBadge kind="room" value={r.status} />
                          {r.pendingTaskCount > 0 && (
                            <span className="text-xs text-muted-foreground">{r.pendingTaskCount} việc chờ</span>
                          )}
                        </div>
                        {r.hasOverdueAlert && r.overdueAlertMessage && (
                          <p className="text-xs text-red-600">{r.overdueAlertMessage}</p>
                        )}
                      </CardContent>
                    </Card>
                  ))}
                </div>
              </div>
            ))}
          </section>
        ))}
      </div>

      <RoomFormDialog open={formOpen} onOpenChange={setFormOpen} room={editing} />
      <ConfirmDialog
        open={!!deleting}
        onOpenChange={(o) => !o && setDeleting(null)}
        title="Xóa phòng"
        description={`Bạn có chắc muốn xóa phòng "${deleting?.name ?? ''}"? Thao tác này không thể hoàn tác.`}
        confirmText="Xóa"
        destructive
        onConfirm={() => deleteMutation.mutateAsync(deleting!.id)}
      />
    </div>
  )
}
