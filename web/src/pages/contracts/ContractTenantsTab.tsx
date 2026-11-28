import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Plus, Star } from 'lucide-react'
import { toast } from 'sonner'
import EmptyState from '@/components/EmptyState'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { api } from '@/lib/api'
import { toastError } from '@/lib/errors'
import { formatDate, todayDateOnly } from '@/lib/format'
import type { ComboItem } from '@/types/common'
import type { ClientComboExtra } from '@/types/client'
import type { AddContractClientRequest, ContractClientDto } from '@/types/contractClient'
import type { ContractDetailDto } from '@/types/contract'

const NEW = '__new__'

function AddTenantForm({ contract, onClose }: { contract: ContractDetailDto; onClose: () => void }) {
  const qc = useQueryClient()
  const { data: combo } = useQuery({
    queryKey: ['client', 'combo'],
    queryFn: () => api.get<ComboItem<ClientComboExtra>[]>('/client/combo'),
  })
  const [pick, setPick] = useState(NEW)
  const [fullName, setFullName] = useState('')
  const [phone, setPhone] = useState('')
  const [idCard, setIdCard] = useState('')
  const [moveIn, setMoveIn] = useState(todayDateOnly())

  const choose = (value: string) => {
    setPick(value)
    const item = combo?.find((c) => c.value === value)
    if (item) {
      setFullName(item.label)
      setPhone(item.extra?.phoneNumber ?? '')
      setIdCard(item.extra?.idCardNumber ?? '')
    }
  }

  const mutation = useMutation({
    mutationFn: () => {
      const body: AddContractClientRequest = {
        contractId: contract.id,
        fullName: fullName.trim(),
        phoneNumber: phone.trim(),
        idCardNumber: idCard.trim() || null,
        moveInDate: moveIn || null,
      }
      return api.post('/contract-clients', body)
    },
    onSuccess: () => {
      toast.success('Đã thêm người thuê')
      qc.invalidateQueries({ queryKey: ['contract', contract.id] })
      onClose()
    },
    onError: toastError,
  })

  const valid = fullName.trim() && phone.trim()
  return (
    <>
      <DialogHeader>
        <DialogTitle>Thêm người thuê</DialogTitle>
      </DialogHeader>
      <div className="space-y-4">
        <div className="space-y-2">
          <Label>Khách thuê</Label>
          <Select value={pick} onValueChange={choose}>
            <SelectTrigger>
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={NEW}>+ Nhập khách mới</SelectItem>
              {(combo ?? []).map((c) => (
                <SelectItem key={c.value} value={c.value}>
                  {c.label} {c.extra?.phoneNumber ? `- ${c.extra.phoneNumber}` : ''}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-2">
          <Label>Họ tên *</Label>
          <Input value={fullName} onChange={(e) => setFullName(e.target.value)} disabled={pick !== NEW} />
        </div>
        <div className="space-y-2">
          <Label>Số điện thoại *</Label>
          <Input value={phone} onChange={(e) => setPhone(e.target.value)} disabled={pick !== NEW} />
        </div>
        <div className="space-y-2">
          <Label>CCCD/CMND</Label>
          <Input value={idCard} onChange={(e) => setIdCard(e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label>Ngày vào ở</Label>
          <Input type="date" value={moveIn} onChange={(e) => setMoveIn(e.target.value)} />
        </div>
      </div>
      <DialogFooter>
        <Button variant="outline" onClick={onClose} disabled={mutation.isPending}>
          Hủy
        </Button>
        <Button onClick={() => mutation.mutate()} disabled={!valid || mutation.isPending}>
          {mutation.isPending ? 'Đang xử lý...' : 'Thêm'}
        </Button>
      </DialogFooter>
    </>
  )
}

function MoveForm({
  tenant,
  contractId,
  onClose,
}: {
  tenant: ContractClientDto
  contractId: string
  onClose: () => void
}) {
  const qc = useQueryClient()
  const movingOut = tenant.isActiveInContract
  const [date, setDate] = useState(todayDateOnly())
  const mutation = useMutation({
    mutationFn: () =>
      movingOut
        ? api.patch(`/contract-clients/${tenant.id}/move-out`, { moveOutDate: date })
        : api.patch(`/contract-clients/${tenant.id}/move-in`, { moveInDate: date }),
    onSuccess: () => {
      toast.success(movingOut ? 'Đã cập nhật ngày chuyển đi' : 'Đã cập nhật ngày chuyển vào')
      qc.invalidateQueries({ queryKey: ['contract', contractId] })
      onClose()
    },
    onError: toastError,
  })
  return (
    <>
      <DialogHeader>
        <DialogTitle>
          {movingOut ? 'Chuyển đi' : 'Chuyển vào lại'}: {tenant.name}
        </DialogTitle>
      </DialogHeader>
      <div className="space-y-2">
        <Label>{movingOut ? 'Ngày chuyển đi' : 'Ngày chuyển vào'}</Label>
        <Input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
      </div>
      <DialogFooter>
        <Button variant="outline" onClick={onClose} disabled={mutation.isPending}>
          Hủy
        </Button>
        <Button onClick={() => mutation.mutate()} disabled={!date || mutation.isPending}>
          {mutation.isPending ? 'Đang xử lý...' : 'Xác nhận'}
        </Button>
      </DialogFooter>
    </>
  )
}

export default function ContractTenantsTab({ contract, editable }: { contract: ContractDetailDto; editable: boolean }) {
  const [adding, setAdding] = useState(false)
  const [moving, setMoving] = useState<ContractClientDto | null>(null)

  return (
    <div className="space-y-3">
      {editable && (
        <div className="flex justify-end">
          <Button size="sm" onClick={() => setAdding(true)}>
            <Plus /> Thêm người thuê
          </Button>
        </div>
      )}
      {contract.clients.length === 0 ? (
        <EmptyState title="Chưa có người thuê" />
      ) : (
        <div className="rounded-md border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Họ tên</TableHead>
                <TableHead>Số điện thoại</TableHead>
                <TableHead>Ngày vào</TableHead>
                <TableHead>Ngày đi</TableHead>
                <TableHead>Trạng thái</TableHead>
                {editable && <TableHead />}
              </TableRow>
            </TableHeader>
            <TableBody>
              {contract.clients.map((c) => (
                <TableRow key={c.id}>
                  <TableCell className="font-medium">
                    {c.name}
                    {c.isLandlordClient && (
                      <Badge variant="outline" className="ml-2 gap-1">
                        <Star className="h-3 w-3" /> Người thuê chính
                      </Badge>
                    )}
                  </TableCell>
                  <TableCell>{c.phoneNumber}</TableCell>
                  <TableCell>{formatDate(c.moveInDate)}</TableCell>
                  <TableCell>{formatDate(c.moveOutDate)}</TableCell>
                  <TableCell>{c.isActiveInContract ? 'Đang ở' : 'Đã chuyển đi'}</TableCell>
                  {editable && (
                    <TableCell className="text-right">
                      <Button size="sm" variant="outline" onClick={() => setMoving(c)}>
                        {c.isActiveInContract ? 'Chuyển đi' : 'Chuyển vào lại'}
                      </Button>
                    </TableCell>
                  )}
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </div>
      )}
      <Dialog open={adding} onOpenChange={setAdding}>
        <DialogContent>{adding && <AddTenantForm contract={contract} onClose={() => setAdding(false)} />}</DialogContent>
      </Dialog>
      <Dialog open={!!moving} onOpenChange={(o) => !o && setMoving(null)}>
        <DialogContent>
          {moving && <MoveForm tenant={moving} contractId={contract.id} onClose={() => setMoving(null)} />}
        </DialogContent>
      </Dialog>
    </div>
  )
}
