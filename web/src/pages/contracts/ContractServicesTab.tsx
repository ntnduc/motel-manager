import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Pencil } from 'lucide-react'
import { toast } from 'sonner'
import EmptyState from '@/components/EmptyState'
import StatusBadge from '@/components/StatusBadge'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { api } from '@/lib/api'
import { toastError } from '@/lib/errors'
import { formatMoney } from '@/lib/format'
import type { ContractDetailDto } from '@/types/contract'
import type { ContractServiceDto } from '@/types/contractService'

function PriceForm({
  service,
  contractId,
  onClose,
}: {
  service: ContractServiceDto
  contractId: string
  onClose: () => void
}) {
  const qc = useQueryClient()
  const [price, setPrice] = useState(String(service.price))
  const mutation = useMutation({
    mutationFn: () => api.patch(`/contract-services/${service.id}/price`, { price: Number(price) }),
    onSuccess: () => {
      toast.success('Đã cập nhật đơn giá')
      qc.invalidateQueries({ queryKey: ['contract', contractId] })
      onClose()
    },
    onError: toastError,
  })
  return (
    <>
      <DialogHeader>
        <DialogTitle>Sửa đơn giá: {service.name}</DialogTitle>
      </DialogHeader>
      <div className="space-y-2">
        <Label>Đơn giá (đ)</Label>
        <Input type="number" min={0} value={price} onChange={(e) => setPrice(e.target.value)} />
      </div>
      <DialogFooter>
        <Button variant="outline" onClick={onClose} disabled={mutation.isPending}>
          Hủy
        </Button>
        <Button onClick={() => mutation.mutate()} disabled={price === '' || Number(price) < 0 || mutation.isPending}>
          {mutation.isPending ? 'Đang xử lý...' : 'Lưu'}
        </Button>
      </DialogFooter>
    </>
  )
}

export default function ContractServicesTab({ contract, editable }: { contract: ContractDetailDto; editable: boolean }) {
  const qc = useQueryClient()
  const [editing, setEditing] = useState<ContractServiceDto | null>(null)

  const toggle = useMutation({
    mutationFn: (s: ContractServiceDto) =>
      api.patch(`/contract-services/${s.id}/toggle`, { isEnabled: !s.isEnabled }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['contract', contract.id] }),
    onError: toastError,
  })

  if (contract.services.length === 0) return <EmptyState title="Chưa có dịch vụ" />
  return (
    <>
      <div className="rounded-md border">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Dịch vụ</TableHead>
              <TableHead>Cách tính</TableHead>
              <TableHead className="text-right">Đơn giá</TableHead>
              <TableHead>Áp dụng</TableHead>
              {editable && <TableHead />}
            </TableRow>
          </TableHeader>
          <TableBody>
            {contract.services.map((s) => (
              <TableRow key={s.id}>
                <TableCell className="font-medium">{s.name}</TableCell>
                <TableCell>
                  <StatusBadge kind="calculationMethod" value={s.calculationMethod} />
                </TableCell>
                <TableCell className="text-right">{formatMoney(s.price)}</TableCell>
                <TableCell>
                  <Switch
                    checked={s.isEnabled}
                    disabled={!editable || toggle.isPending}
                    onCheckedChange={() => toggle.mutate(s)}
                  />
                </TableCell>
                {editable && (
                  <TableCell className="text-right">
                    <Button size="sm" variant="outline" onClick={() => setEditing(s)}>
                      <Pencil /> Sửa giá
                    </Button>
                  </TableCell>
                )}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
      <Dialog open={!!editing} onOpenChange={(o) => !o && setEditing(null)}>
        <DialogContent>
          {editing && <PriceForm service={editing} contractId={contract.id} onClose={() => setEditing(null)} />}
        </DialogContent>
      </Dialog>
    </>
  )
}
