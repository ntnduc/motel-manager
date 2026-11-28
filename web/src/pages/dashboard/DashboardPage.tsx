import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { toast } from 'sonner'
import { AlertTriangle, Bell, Info, RefreshCw } from 'lucide-react'
import PageHeader from '@/components/PageHeader'
import EmptyState from '@/components/EmptyState'
import StatusBadge from '@/components/StatusBadge'
import RoomActionButtons from '@/components/RoomActionButtons'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { api } from '@/lib/api'
import { toastError, errorMessage } from '@/lib/errors'
import { formatDate, formatDateTime, formatMoney } from '@/lib/format'
import { cn } from '@/lib/utils'
import { useProperty } from '@/context/PropertyContext'
import type {
  HomepageAlertDto,
  HomepageAlertsDto,
  HomepageSummaryDto,
  RoomFeedItemDto,
} from '@/types/homepage'
import type { JobRunDto } from '@/types/jobs'

const severityStyle: Record<string, string> = {
  critical: 'border-red-200 bg-red-50 hover:bg-red-100',
  warning: 'border-amber-200 bg-amber-50 hover:bg-amber-100',
  info: 'border-blue-200 bg-blue-50 hover:bg-blue-100',
}

function Kpi({ title, value, sub, tone }: { title: string; value: string; sub?: string; tone?: 'danger' | 'warn' }) {
  return (
    <Card>
      <CardHeader className="pb-2">
        <CardDescription>{title}</CardDescription>
        <CardTitle className={cn('text-2xl', tone === 'danger' && 'text-red-600', tone === 'warn' && 'text-amber-600')}>
          {value}
        </CardTitle>
      </CardHeader>
      {sub && <CardContent className="text-xs text-muted-foreground">{sub}</CardContent>}
    </Card>
  )
}

function SummarySection({ propertyId }: { propertyId?: string }) {
  const { data, isLoading, error } = useQuery({
    queryKey: ['homepage', 'summary', propertyId],
    queryFn: () => api.get<HomepageSummaryDto>('/homepage/summary', { propertyId }),
  })
  if (isLoading)
    return (
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        {Array.from({ length: 8 }).map((_, i) => (
          <Skeleton key={i} className="h-24" />
        ))}
      </div>
    )
  if (error || !data) return <p className="text-sm text-destructive">{errorMessage(error)}</p>
  const { rooms, revenue } = data
  return (
    <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
      <Kpi
        title="Phòng"
        value={`${rooms.total} phòng`}
        sub={`Đã thuê ${rooms.occupied} · Trống ${rooms.available} · Bảo trì ${rooms.maintenance} · Chờ cọc ${rooms.pendingDeposit} · Không khả dụng ${rooms.unavailable}`}
      />
      <Kpi title="Tỷ lệ lấp đầy" value={`${rooms.occupancyRate.toLocaleString('vi-VN', { maximumFractionDigits: 1 })}%`} />
      <Kpi title="Người thuê" value={String(data.tenantsCount)} />
      <Kpi
        title={`Doanh thu dự kiến T${data.period.month}/${data.period.year}`}
        value={formatMoney(revenue.expected)}
      />
      <Kpi
        title="Đã thu"
        value={formatMoney(revenue.collected)}
        sub={`Tỷ lệ thu ${revenue.collectionRate.toLocaleString('vi-VN', { maximumFractionDigits: 1 })}%`}
      />
      <Kpi title="Còn phải thu" value={formatMoney(revenue.outstanding)} tone={revenue.outstanding > 0 ? 'warn' : undefined} />
      <Kpi title="Hóa đơn quá hạn" value={String(data.overdueInvoiceCount)} tone={data.overdueInvoiceCount > 0 ? 'danger' : undefined} />
      <Kpi title="Hợp đồng sắp hết hạn" value={String(data.expiringContractCount)} tone={data.expiringContractCount > 0 ? 'warn' : undefined} />
    </div>
  )
}

function RoomFeedSection({ propertyId }: { propertyId?: string }) {
  const navigate = useNavigate()
  const { data, isLoading, error } = useQuery({
    queryKey: ['homepage', 'room-feed', propertyId],
    queryFn: () => api.get<RoomFeedItemDto[]>('/homepage/room-feed', { propertyId, limit: 20 }),
  })
  return (
    <Card>
      <CardHeader>
        <CardTitle>Phòng cần xử lý</CardTitle>
      </CardHeader>
      <CardContent className="space-y-2">
        {isLoading && <Skeleton className="h-40" />}
        {error && <p className="text-sm text-destructive">{errorMessage(error)}</p>}
        {data && data.length === 0 && <EmptyState title="Không có phòng nào cần xử lý" />}
        {data?.map((r) => (
          <div key={r.roomId} className="flex flex-wrap items-center justify-between gap-2 rounded-md border p-3">
            <div className="min-w-0 space-y-1">
              <div className="flex flex-wrap items-center gap-2">
                <button
                  type="button"
                  className="font-medium hover:underline"
                  onClick={() => navigate(`/rooms?q=${encodeURIComponent(r.roomName)}`)}
                >
                  {r.roomName}
                </button>
                <StatusBadge kind="room" value={r.status} />
                {r.hasOverdueAlert && <AlertTriangle className="h-4 w-4 text-red-600" />}
              </div>
              <p className="text-xs text-muted-foreground">
                {r.propertyName} · {formatMoney(r.rentAmount)}
                {r.tenantName ? ` · ${r.tenantName}` : ''}
                {r.pendingTaskCount > 0 ? ` · ${r.pendingTaskCount} việc chờ` : ''}
              </p>
            </div>
            <RoomActionButtons action={r.topAction} />
          </div>
        ))}
      </CardContent>
    </Card>
  )
}

function alertPath(a: HomepageAlertDto): string | null {
  if (a.target.invoiceId) return `/invoices/${a.target.invoiceId}`
  if (a.target.contractId) return `/contracts/${a.target.contractId}`
  return null
}

function AlertsSection({ propertyId }: { propertyId?: string }) {
  const navigate = useNavigate()
  const { data, isLoading, error } = useQuery({
    queryKey: ['homepage', 'alerts', propertyId],
    queryFn: () => api.get<HomepageAlertsDto>('/homepage/alerts', { propertyId, limit: 20 }),
  })
  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <Bell className="h-4 w-4" /> Cảnh báo {data ? `(${data.total})` : ''}
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-2">
        {isLoading && <Skeleton className="h-40" />}
        {error && <p className="text-sm text-destructive">{errorMessage(error)}</p>}
        {data && data.items.length === 0 && <EmptyState title="Không có cảnh báo" />}
        {data?.items.map((a) => {
          const path = alertPath(a)
          const Icon = a.severity === 'info' ? Info : AlertTriangle
          return (
            <button
              key={a.id}
              type="button"
              disabled={!path}
              onClick={() => path && navigate(path)}
              className={cn(
                'flex w-full items-start gap-3 rounded-md border p-3 text-left transition-colors',
                severityStyle[a.severity] ?? 'border-gray-200 bg-gray-50',
              )}
            >
              <Icon className="mt-0.5 h-4 w-4 shrink-0" />
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="font-medium">{a.title}</span>
                  <StatusBadge kind="alertSeverity" value={a.severity} />
                </div>
                <p className="text-sm">{a.message}</p>
                <p className="text-xs text-muted-foreground">
                  {a.propertyName} · {a.roomName}
                  {a.amount != null ? ` · ${formatMoney(a.amount)}` : ''}
                  {a.date ? ` · ${formatDate(a.date)}` : ''}
                </p>
              </div>
            </button>
          )
        })}
      </CardContent>
    </Card>
  )
}

function JobSection() {
  const qc = useQueryClient()
  const { data, isLoading } = useQuery({
    queryKey: ['jobs', 'status-sync', 'last'],
    queryFn: () => api.get<JobRunDto | null>('/jobs/status-sync/last'),
  })
  const sync = useMutation({
    mutationFn: () => api.post<Record<string, number>>('/jobs/status-sync'),
    onSuccess: () => {
      toast.success('Đã đồng bộ trạng thái')
      void qc.invalidateQueries({ queryKey: ['homepage'] })
      void qc.invalidateQueries({ queryKey: ['jobs'] })
    },
    onError: toastError,
  })
  return (
    <Card>
      <CardHeader className="flex flex-row items-start justify-between gap-2">
        <div>
          <CardTitle>Đồng bộ trạng thái</CardTitle>
          <CardDescription>Lần chạy gần nhất của tác vụ tự động</CardDescription>
        </div>
        <Button size="sm" onClick={() => sync.mutate()} disabled={sync.isPending}>
          <RefreshCw className={cn('mr-2 h-4 w-4', sync.isPending && 'animate-spin')} />
          {sync.isPending ? 'Đang đồng bộ...' : 'Đồng bộ trạng thái'}
        </Button>
      </CardHeader>
      <CardContent className="text-sm">
        {isLoading && <Skeleton className="h-10" />}
        {!isLoading && !data && <p className="text-muted-foreground">Chưa có lần chạy nào</p>}
        {data && (
          <div className="space-y-1">
            <p>
              {formatDateTime(data.startedAt)}
              {data.finishedAt ? ` → ${formatDateTime(data.finishedAt)}` : ''} ·{' '}
              <span className={data.status === 'SUCCESS' ? 'text-green-700' : 'text-red-600'}>
                {data.status === 'SUCCESS' ? 'Thành công' : data.status === 'FAILED' ? 'Thất bại' : data.status}
              </span>
            </p>
            {data.error && <p className="text-red-600">{data.error}</p>}
            {data.summary && (
              <p className="text-xs text-muted-foreground">
                {Object.entries(data.summary)
                  .map(([k, v]) => `${JOB_SUMMARY_LABELS[k.charAt(0).toLowerCase() + k.slice(1)] ?? k}: ${String(v)}`)
                  .join(' · ')}
              </p>
            )}
          </div>
        )}
      </CardContent>
    </Card>
  )
}

// Vietnamese labels for the StatusSyncResult counts (spec 8.4).
const JOB_SUMMARY_LABELS: Record<string, string> = {
  invoicesOverdue: 'Hóa đơn quá hạn',
  contractsActivated: 'HĐ kích hoạt',
  roomsPendingDeposit: 'Phòng chờ cọc',
  contractsEnded: 'HĐ kết thúc',
  contractsExpired: 'HĐ hết hạn',
  expiredSettled: 'HĐ đã tất toán',
  skipped: 'Bỏ qua',
}

export default function DashboardPage() {
  const { propertyId } = useProperty()
  return (
    <div>
      <PageHeader title="Trang chủ" description="Tổng quan hoạt động kinh doanh" />
      <div className="space-y-4">
        <SummarySection propertyId={propertyId} />
        <JobSection />
        <div className="grid gap-4 lg:grid-cols-2">
          <RoomFeedSection propertyId={propertyId} />
          <AlertsSection propertyId={propertyId} />
        </div>
      </div>
    </div>
  )
}
