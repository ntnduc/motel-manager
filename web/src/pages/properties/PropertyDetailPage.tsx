import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeft, Pencil, Trash2 } from 'lucide-react'
import { toast } from 'sonner'
import ConfirmDialog from '@/components/ConfirmDialog'
import EmptyState from '@/components/EmptyState'
import PageHeader from '@/components/PageHeader'
import StatusBadge from '@/components/StatusBadge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useProperty } from '@/context/PropertyContext'
import { api } from '@/lib/api'
import { errorMessage } from '@/lib/errors'
import { formatMoney } from '@/lib/format'
import type { Paged } from '@/types/common'
import type { PropertyDetailDto } from '@/types/property'
import type { RoomDto } from '@/types/room'

function Info({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <dt className="text-sm text-muted-foreground">{label}</dt>
      <dd className="font-medium">{children}</dd>
    </div>
  )
}

export default function PropertyDetailPage() {
  const { id = '' } = useParams()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { setPropertyId } = useProperty()
  const [confirmOpen, setConfirmOpen] = useState(false)

  const property = useQuery({
    queryKey: ['property', 'detail', id],
    queryFn: () => api.get<PropertyDetailDto>(`/property/${id}`),
    enabled: !!id,
  })
  const rooms = useQuery({
    queryKey: ['rooms', 'byProperty', id],
    queryFn: () =>
      api.get<Paged<RoomDto>>('/rooms', { limit: 100, filters: { propertyId: id }, sort: { name: 'ASC' } }),
    enabled: !!id,
  })

  const remove = useMutation({
    mutationFn: () => api.del(`/property/${id}`),
    onSuccess: () => {
      toast.success('Đã xóa tài sản')
      void queryClient.invalidateQueries({ queryKey: ['property'] })
      navigate('/properties', { replace: true })
    },
  })

  if (property.isLoading) return <p className="text-sm text-muted-foreground">Đang tải...</p>
  if (property.isError || !property.data) {
    return (
      <div className="space-y-3">
        <p className="text-sm text-destructive">{errorMessage(property.error)}</p>
        <Button variant="outline" onClick={() => navigate('/properties')}>
          <ArrowLeft className="mr-1 h-4 w-4" /> Quay lại
        </Button>
      </div>
    )
  }
  const p = property.data

  return (
    <div className="space-y-6">
      <PageHeader
        title={p.name}
        description={p.fullAddress}
        actions={
          <>
            <Button variant="outline" onClick={() => navigate('/properties')}>
              <ArrowLeft className="mr-1 h-4 w-4" /> Danh sách
            </Button>
            <Button variant="outline" onClick={() => navigate(`/properties/${p.id}/edit`)}>
              <Pencil className="mr-1 h-4 w-4" /> Sửa
            </Button>
            <Button variant="destructive" onClick={() => setConfirmOpen(true)}>
              <Trash2 className="mr-1 h-4 w-4" /> Xóa
            </Button>
          </>
        }
      />

      <Card>
        <CardHeader>
          <CardTitle>Thông tin</CardTitle>
        </CardHeader>
        <CardContent>
          <dl className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            <Info label="Địa chỉ">{p.fullAddress}</Info>
            <Info label="Tình trạng phòng">
              <StatusBadge kind="propertyRooms" value={p.statusRooms} />
            </Info>
            <Info label="Tổng số phòng">{p.totalRoom}</Info>
            <Info label="Số tầng">{p.numberFloor ?? '—'}</Info>
            <Info label="Giá thuê mặc định">{formatMoney(p.defaultRoomRent)}</Info>
            <Info label="Ngày thanh toán hằng tháng">Ngày {p.paymentDate}</Info>
          </dl>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Dịch vụ</CardTitle>
        </CardHeader>
        <CardContent>
          {p.services.length === 0 ? (
            <EmptyState title="Chưa có dịch vụ" />
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Dịch vụ</TableHead>
                  <TableHead>Cách tính</TableHead>
                  <TableHead className="text-right">Đơn giá</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {p.services.map((s) => (
                  <TableRow key={s.id}>
                    <TableCell className="font-medium">{s.name}</TableCell>
                    <TableCell>
                      <StatusBadge kind="calculationMethod" value={s.calculationMethod} />
                    </TableCell>
                    <TableCell className="text-right">{formatMoney(s.price)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="flex-row items-center justify-between space-y-0">
          <CardTitle>Phòng</CardTitle>
          <Button variant="outline" size="sm" asChild>
            <Link to="/rooms" onClick={() => setPropertyId(p.id)}>
              Xem sơ đồ phòng
            </Link>
          </Button>
        </CardHeader>
        <CardContent>
          {rooms.isLoading ? (
            <p className="text-sm text-muted-foreground">Đang tải phòng...</p>
          ) : rooms.isError ? (
            <p className="text-sm text-destructive">{errorMessage(rooms.error)}</p>
          ) : !rooms.data || rooms.data.items.length === 0 ? (
            <EmptyState title="Chưa có phòng" />
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Phòng</TableHead>
                  <TableHead>Tầng</TableHead>
                  <TableHead className="text-right">Giá thuê</TableHead>
                  <TableHead>Trạng thái</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {rooms.data.items.map((r) => (
                  <TableRow key={r.id}>
                    <TableCell className="font-medium">{r.name}</TableCell>
                    <TableCell>{r.floor ?? '—'}</TableCell>
                    <TableCell className="text-right">{formatMoney(r.rentAmount)}</TableCell>
                    <TableCell>
                      <StatusBadge kind="room" value={r.status} />
                    </TableCell>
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
        title="Xóa tài sản"
        description={`Bạn có chắc muốn xóa "${p.name}"? Toàn bộ phòng và dịch vụ của tài sản sẽ bị xóa.`}
        confirmText="Xóa"
        destructive
        onConfirm={() => remove.mutateAsync()}
      />
    </div>
  )
}
