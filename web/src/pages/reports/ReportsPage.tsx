import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Bar, BarChart, CartesianGrid, Legend, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import PageHeader from '@/components/PageHeader'
import EmptyState from '@/components/EmptyState'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useProperty } from '@/context/PropertyContext'
import { api } from '@/lib/api'
import { formatDate, formatMoney } from '@/lib/format'
import type { DebtReportItemDto, OccupancyReportDto, RevenueMonthDto } from '@/types/report'

const ALL = '__all__'

const monthLabel = (m: RevenueMonthDto) => `${String(m.month).padStart(2, '0')}/${m.year}`
const compactMoney = (v: number) =>
  Math.abs(v) >= 1_000_000 ? `${Math.round(v / 100_000) / 10}tr` : v.toLocaleString('vi-VN')

function Loading() {
  return <p className="py-6 text-center text-sm text-muted-foreground">Đang tải...</p>
}

export default function ReportsPage() {
  const { propertyId: globalId, properties } = useProperty()
  // null = follow the global selection; otherwise the page-level override (ALL = every property).
  const [override, setOverride] = useState<string | null>(null)
  const effective = override === null ? globalId : override === ALL ? undefined : override
  const params = { propertyId: effective }

  const revenue = useQuery({
    queryKey: ['report', 'revenue', effective],
    queryFn: () => api.get<RevenueMonthDto[]>('/report/revenue', params),
  })
  const occupancy = useQuery({
    queryKey: ['report', 'occupancy', effective],
    queryFn: () => api.get<OccupancyReportDto[]>('/report/occupancy', params),
  })
  const debts = useQuery({
    queryKey: ['report', 'debts', effective],
    queryFn: () => api.get<DebtReportItemDto[]>('/report/debts', params),
  })

  const revenueRows = revenue.data ?? []
  const chartData = revenueRows.map((m) => ({
    name: monthLabel(m),
    'Dự kiến': m.expected,
    'Đã thu': m.collected,
    'Còn nợ': m.outstanding,
  }))
  const totals = revenueRows.reduce(
    (a, m) => ({
      expected: a.expected + m.expected,
      collected: a.collected + m.collected,
      outstanding: a.outstanding + m.outstanding,
    }),
    { expected: 0, collected: 0, outstanding: 0 },
  )
  const debtRows = debts.data ?? []
  const debtTotals = debtRows.reduce(
    (a, d) => ({
      total: a.total + d.totalOutstanding,
      d30: a.d30 + d.aging.days0To30,
      d60: a.d60 + d.aging.days31To60,
      over: a.over + d.aging.over60,
    }),
    { total: 0, d30: 0, d60: 0, over: 0 },
  )

  return (
    <div className="space-y-6">
      <PageHeader
        title="Báo cáo"
        description="Doanh thu, tỷ lệ lấp đầy và công nợ"
        actions={
          <Select
            value={override ?? globalId ?? ALL}
            onValueChange={(v) => setOverride(v)}
          >
            <SelectTrigger className="w-[240px]" aria-label="Lọc theo tài sản">
              <SelectValue placeholder="Tất cả tài sản" />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={ALL}>Tất cả tài sản</SelectItem>
              {properties.map((p) => (
                <SelectItem key={p.value} value={p.value}>
                  {p.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        }
      />

      <Card>
        <CardHeader>
          <CardTitle>Doanh thu 12 tháng</CardTitle>
        </CardHeader>
        <CardContent>
          {revenue.isLoading ? (
            <Loading />
          ) : revenue.isError ? (
            <EmptyState title="Không tải được báo cáo doanh thu" />
          ) : (
            <>
              <div className="h-72 w-full">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={chartData}>
                    <CartesianGrid strokeDasharray="3 3" />
                    <XAxis dataKey="name" fontSize={12} />
                    <YAxis tickFormatter={compactMoney} fontSize={12} width={60} />
                    <Tooltip formatter={(v) => formatMoney(Number(v))} />
                    <Legend />
                    <Bar dataKey="Dự kiến" fill="#94a3b8" />
                    <Bar dataKey="Đã thu" fill="#16a34a" />
                    <Bar dataKey="Còn nợ" fill="#dc2626" />
                  </BarChart>
                </ResponsiveContainer>
              </div>
              <div className="mt-4 overflow-x-auto rounded-md border">
                <Table>
                  <TableHeader>
                    <TableRow>
                      <TableHead>Tháng</TableHead>
                      <TableHead className="text-right">Dự kiến</TableHead>
                      <TableHead className="text-right">Đã thu</TableHead>
                      <TableHead className="text-right">Còn nợ</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {revenueRows.map((m) => (
                      <TableRow key={`${m.year}-${m.month}`}>
                        <TableCell>{monthLabel(m)}</TableCell>
                        <TableCell className="text-right">{formatMoney(m.expected)}</TableCell>
                        <TableCell className="text-right">{formatMoney(m.collected)}</TableCell>
                        <TableCell className="text-right">{formatMoney(m.outstanding)}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                  <TableFooter>
                    <TableRow>
                      <TableCell className="font-semibold">Tổng</TableCell>
                      <TableCell className="text-right font-semibold">{formatMoney(totals.expected)}</TableCell>
                      <TableCell className="text-right font-semibold">{formatMoney(totals.collected)}</TableCell>
                      <TableCell className="text-right font-semibold">{formatMoney(totals.outstanding)}</TableCell>
                    </TableRow>
                  </TableFooter>
                </Table>
              </div>
            </>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Tỷ lệ lấp đầy theo tài sản</CardTitle>
        </CardHeader>
        <CardContent>
          {occupancy.isLoading ? (
            <Loading />
          ) : (occupancy.data ?? []).length === 0 ? (
            <EmptyState title="Chưa có dữ liệu" />
          ) : (
            <div className="overflow-x-auto rounded-md border">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Tài sản</TableHead>
                    <TableHead className="text-right">Tổng phòng</TableHead>
                    <TableHead className="text-right">Đang thuê</TableHead>
                    <TableHead className="text-right">Trống</TableHead>
                    <TableHead className="text-right">Bảo trì</TableHead>
                    <TableHead className="text-right">Chờ cọc</TableHead>
                    <TableHead className="text-right">Ngừng dùng</TableHead>
                    <TableHead className="text-right">Lấp đầy</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {occupancy.data!.map((o) => (
                    <TableRow key={o.propertyId}>
                      <TableCell className="font-medium">{o.propertyName}</TableCell>
                      <TableCell className="text-right">{o.total}</TableCell>
                      <TableCell className="text-right">{o.occupied}</TableCell>
                      <TableCell className="text-right">{o.available}</TableCell>
                      <TableCell className="text-right">{o.maintenance}</TableCell>
                      <TableCell className="text-right">{o.pendingDeposit}</TableCell>
                      <TableCell className="text-right">{o.unavailable}</TableCell>
                      <TableCell className="text-right font-medium">
                        {Math.round(o.occupancyRate * 10) / 10}%
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </div>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Công nợ</CardTitle>
        </CardHeader>
        <CardContent>
          {debts.isLoading ? (
            <Loading />
          ) : debtRows.length === 0 ? (
            <EmptyState title="Không có công nợ" />
          ) : (
            <div className="overflow-x-auto rounded-md border">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Phòng</TableHead>
                    <TableHead>Hợp đồng</TableHead>
                    <TableHead>Khách thuê</TableHead>
                    <TableHead className="text-right">0-30 ngày</TableHead>
                    <TableHead className="text-right">31-60 ngày</TableHead>
                    <TableHead className="text-right">Trên 60 ngày</TableHead>
                    <TableHead className="text-right">Tổng nợ</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {debtRows.map((d) => (
                    <TableRow key={d.contractId}>
                      <TableCell>
                        <div className="font-medium">{d.roomName}</div>
                        <div className="text-xs text-muted-foreground">{d.propertyName}</div>
                      </TableCell>
                      <TableCell>
                        <div>{d.contractCode}</div>
                        <div className="text-xs text-muted-foreground">
                          {d.invoices.map((i) => `${i.code} (hạn ${formatDate(i.dueDate)})`).join(', ')}
                        </div>
                      </TableCell>
                      <TableCell>{d.tenantName}</TableCell>
                      <TableCell className="text-right">{formatMoney(d.aging.days0To30)}</TableCell>
                      <TableCell className="text-right">{formatMoney(d.aging.days31To60)}</TableCell>
                      <TableCell className="text-right text-destructive">{formatMoney(d.aging.over60)}</TableCell>
                      <TableCell className="text-right font-semibold">{formatMoney(d.totalOutstanding)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
                <TableFooter>
                  <TableRow>
                    <TableCell colSpan={3} className="font-semibold">
                      Tổng
                    </TableCell>
                    <TableCell className="text-right font-semibold">{formatMoney(debtTotals.d30)}</TableCell>
                    <TableCell className="text-right font-semibold">{formatMoney(debtTotals.d60)}</TableCell>
                    <TableCell className="text-right font-semibold">{formatMoney(debtTotals.over)}</TableCell>
                    <TableCell className="text-right font-semibold">{formatMoney(debtTotals.total)}</TableCell>
                  </TableRow>
                </TableFooter>
              </Table>
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
