import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { Plus, Trash2 } from 'lucide-react'
import { toast } from 'sonner'
import PageHeader from '@/components/PageHeader'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Switch } from '@/components/ui/switch'
import { Textarea } from '@/components/ui/textarea'
import { useProperty } from '@/context/PropertyContext'
import { ApiError, api } from '@/lib/api'
import { errorMessage } from '@/lib/errors'
import { formatDate, formatMoney, todayDateOnly } from '@/lib/format'
import { serviceCalculationMethodInfo } from '@/lib/labels'
import { cn } from '@/lib/utils'
import type { ClientComboExtra } from '@/types/client'
import type { ComboItem, ServiceCalculationMethod } from '@/types/common'
import type { ContractDetailDto, CreateContractRequest } from '@/types/contract'
import type { RoomComboExtra, RoomServicesDto } from '@/types/room'
import { invalidateContract } from './dialogs/invalidate'

const STEPS = ['Phòng', 'Người thuê', 'Dịch vụ', 'Điều khoản', 'Xem lại']

interface TenantRow {
  key: number
  fullName: string
  phoneNumber: string
  idCardNumber: string
  isLandlordClient: boolean
}

interface ServiceRow {
  key: number
  name: string
  price: string
  calculationMethod: ServiceCalculationMethod
  isEnabled: boolean
  helperValue: number | null
}

interface Terms {
  startDate: string
  endDate: string
  rentAmountAgreed: string
  depositAmountPaid: string
  paymentDueDay: string
  partnerClientCount: string
  isPrepaidRoom: boolean
  carryDebtToNextInvoice: boolean
  contractScanURL: string
  notes: string
}

let keySeq = 0
const nextKey = () => ++keySeq

export default function ContractCreatePage() {
  const navigate = useNavigate()
  const qc = useQueryClient()
  const { propertyId } = useProperty()
  const [searchParams] = useSearchParams()

  const [step, setStep] = useState(0)
  const [roomId, setRoomId] = useState(searchParams.get('roomId') ?? '')
  const [tenants, setTenants] = useState<TenantRow[]>([])
  const [services, setServices] = useState<ServiceRow[]>([])
  const [terms, setTerms] = useState<Terms>({
    startDate: todayDateOnly(),
    endDate: '',
    rentAmountAgreed: '0',
    depositAmountPaid: '0',
    paymentDueDay: '5',
    partnerClientCount: '',
    isPrepaidRoom: false,
    carryDebtToNextInvoice: false,
    contractScanURL: '',
    notes: '',
  })
  const [prefilledFor, setPrefilledFor] = useState('')
  const [stepError, setStepError] = useState('')
  const [serverError, setServerError] = useState<ApiError | Error | null>(null)

  const roomCombo = useQuery({
    queryKey: ['rooms', 'combo-contractable', propertyId],
    queryFn: () => api.get<ComboItem<RoomComboExtra>[]>('/rooms/combo-contractable', { propertyId }),
  })
  const clientCombo = useQuery({
    queryKey: ['client', 'combo'],
    queryFn: () => api.get<ComboItem<ClientComboExtra>[]>('/client/combo'),
  })
  const roomServices = useQuery({
    queryKey: ['rooms', roomId, 'services'],
    queryFn: () => api.get<RoomServicesDto>(`/rooms/${roomId}/services`),
    enabled: !!roomId,
  })

  // Prefill services and terms once per selected room (derived-state pattern, no effect).
  if (roomServices.data && roomId && prefilledFor !== roomId) {
    const { room, services: svc } = roomServices.data
    setPrefilledFor(roomId)
    setServices(
      svc.map((s) => ({
        key: nextKey(),
        name: s.name,
        price: String(s.price),
        calculationMethod: s.calculationMethod,
        isEnabled: s.isEnabled,
        helperValue: s.helperValue,
      })),
    )
    setTerms((t) => ({
      ...t,
      rentAmountAgreed: String(room.rentAmount),
      depositAmountPaid: String(room.defaultDepositAmount),
      paymentDueDay: String(room.defaultPaymentDueDay),
      isPrepaidRoom: room.isPrepaidRoom,
    }))
  }

  const roomLabel =
    roomCombo.data?.find((r) => r.value === roomId)?.label ?? roomServices.data?.room.name ?? ''

  const submit = useMutation({
    mutationFn: () => {
      const body: CreateContractRequest = {
        propertyId: roomServices.data!.room.propertyId,
        roomId,
        startDate: terms.startDate,
        endDate: terms.endDate || null,
        rentAmountAgreed: Number(terms.rentAmountAgreed),
        depositAmountPaid: terms.depositAmountPaid === '' ? null : Number(terms.depositAmountPaid),
        partnerClientCount: terms.partnerClientCount === '' ? null : Number(terms.partnerClientCount),
        paymentDueDay: Number(terms.paymentDueDay),
        contractScanURL: terms.contractScanURL.trim() || null,
        notes: terms.notes.trim() || null,
        isPrepaidRoom: terms.isPrepaidRoom,
        carryDebtToNextInvoice: terms.carryDebtToNextInvoice,
        contractClient: tenants.map((t) => ({
          fullName: t.fullName.trim(),
          phoneNumber: t.phoneNumber.trim(),
          idCardNumber: t.idCardNumber.trim() || null,
          isLandlordClient: t.isLandlordClient,
          moveInDate: terms.startDate,
        })),
        contractServices: services.map((s) => ({
          name: s.name,
          price: Number(s.price),
          calculationMethod: s.calculationMethod,
          isEnabled: s.isEnabled,
          helperValue: s.helperValue,
        })),
      }
      return api.post<ContractDetailDto>('/contract', body)
    },
    onSuccess: (created) => {
      toast.success('Đã tạo hợp đồng')
      invalidateContract(qc)
      navigate(`/contracts/${created.id}${created.preInvoiceId ? '?action=confirm-payment' : ''}`)
    },
    onError: (err) => setServerError(err instanceof Error ? err : new Error(errorMessage(err))),
  })

  const validate = (s: number): string => {
    if (s === 0 && !roomId) return 'Vui lòng chọn phòng'
    if (s === 1) {
      if (tenants.length < 1) return 'Phải có ít nhất 1 người thuê'
      if (tenants.some((t) => !t.fullName.trim() || !t.phoneNumber.trim()))
        return 'Vui lòng nhập họ tên và số điện thoại cho từng người thuê'
      if (tenants.filter((t) => t.isLandlordClient).length !== 1) return 'Phải có ít nhất 1 người thuê chính'
    }
    if (s === 2 && services.some((x) => x.price === '' || Number(x.price) < 0)) return 'Đơn giá dịch vụ không hợp lệ'
    if (s === 3) {
      if (!terms.startDate) return 'Vui lòng nhập ngày bắt đầu'
      if (terms.endDate && terms.endDate < terms.startDate) return 'Ngày kết thúc phải sau hoặc bằng ngày bắt đầu'
      if (Number(terms.rentAmountAgreed) < 0 || terms.rentAmountAgreed === '') return 'Giá thuê không hợp lệ'
      if (Number(terms.depositAmountPaid) < 0) return 'Tiền cọc không hợp lệ'
      const d = Number(terms.paymentDueDay)
      if (!Number.isInteger(d) || d < 1 || d > 31) return 'Ngày thanh toán không hợp lệ!'
    }
    return ''
  }

  const next = () => {
    const err = validate(step)
    setStepError(err)
    if (!err) setStep(step + 1)
  }

  const updateTenant = (key: number, patch: Partial<TenantRow>) =>
    setTenants((rows) => rows.map((r) => (r.key === key ? { ...r, ...patch } : r)))
  const setPrimary = (key: number) =>
    setTenants((rows) => rows.map((r) => ({ ...r, isLandlordClient: r.key === key })))
  const addTenant = (row?: Partial<TenantRow>) =>
    setTenants((rows) => [
      ...rows,
      {
        key: nextKey(),
        fullName: '',
        phoneNumber: '',
        idCardNumber: '',
        isLandlordClient: rows.length === 0,
        ...row,
      },
    ])
  const removeTenant = (key: number) =>
    setTenants((rows) => {
      const left = rows.filter((r) => r.key !== key)
      if (left.length > 0 && !left.some((r) => r.isLandlordClient)) left[0] = { ...left[0], isLandlordClient: true }
      return left
    })
  const updateService = (key: number, patch: Partial<ServiceRow>) =>
    setServices((rows) => rows.map((r) => (r.key === key ? { ...r, ...patch } : r)))
  const setTerm = <K extends keyof Terms>(k: K, v: Terms[K]) => setTerms((t) => ({ ...t, [k]: v }))

  const serverFieldErrors =
    serverError instanceof ApiError && serverError.errors && typeof serverError.errors === 'object'
      ? Object.entries(serverError.errors as Record<string, unknown>).map(
          ([k, v]) => `${k}: ${Array.isArray(v) ? v.join(', ') : String(v)}`,
        )
      : []

  return (
    <div className="mx-auto max-w-3xl">
      <PageHeader title="Tạo hợp đồng" />

      <ol className="mb-6 flex flex-wrap gap-2 text-sm">
        {STEPS.map((label, i) => (
          <li
            key={label}
            className={cn(
              'rounded-full border px-3 py-1',
              i === step && 'border-primary bg-primary text-primary-foreground',
              i < step && 'bg-muted',
            )}
          >
            {i + 1}. {label}
          </li>
        ))}
      </ol>

      <Card>
        <CardContent className="space-y-4 pt-6">
          {step === 0 && (
            <div className="space-y-2">
              <Label>Phòng *</Label>
              <Select
                value={roomId}
                onValueChange={(v) => {
                  setRoomId(v)
                  setPrefilledFor('')
                }}
              >
                <SelectTrigger>
                  <SelectValue placeholder="Chọn phòng có thể cho thuê" />
                </SelectTrigger>
                <SelectContent>
                  {roomId && !roomCombo.data?.some((r) => r.value === roomId) && roomLabel && (
                    <SelectItem value={roomId}>{roomLabel}</SelectItem>
                  )}
                  {(roomCombo.data ?? []).map((r) => (
                    <SelectItem key={r.value} value={r.value}>
                      {r.label}
                      {r.extra ? ` - ${r.extra.propertyName} - ${formatMoney(r.extra.rentAmount)}` : ''}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
              {roomCombo.data?.length === 0 && (
                <p className="text-sm text-muted-foreground">Không có phòng nào sẵn sàng để cho thuê.</p>
              )}
            </div>
          )}

          {step === 1 && (
            <>
              <div className="flex flex-wrap gap-2">
                <Select
                  value=""
                  onValueChange={(v) => {
                    const c = clientCombo.data?.find((x) => x.value === v)
                    if (c)
                      addTenant({
                        fullName: c.label,
                        phoneNumber: c.extra?.phoneNumber ?? '',
                        idCardNumber: c.extra?.idCardNumber ?? '',
                      })
                  }}
                >
                  <SelectTrigger className="w-64">
                    <SelectValue placeholder="Thêm khách có sẵn" />
                  </SelectTrigger>
                  <SelectContent>
                    {(clientCombo.data ?? []).map((c) => (
                      <SelectItem key={c.value} value={c.value}>
                        {c.label} {c.extra?.phoneNumber ? `- ${c.extra.phoneNumber}` : ''}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
                <Button variant="outline" onClick={() => addTenant()}>
                  <Plus /> Thêm khách mới
                </Button>
              </div>
              {tenants.map((t) => (
                <div key={t.key} className="grid gap-2 rounded-md border p-3 sm:grid-cols-2">
                  <div className="space-y-1">
                    <Label>Họ tên *</Label>
                    <Input value={t.fullName} onChange={(e) => updateTenant(t.key, { fullName: e.target.value })} />
                  </div>
                  <div className="space-y-1">
                    <Label>Số điện thoại *</Label>
                    <Input
                      value={t.phoneNumber}
                      onChange={(e) => updateTenant(t.key, { phoneNumber: e.target.value })}
                    />
                  </div>
                  <div className="space-y-1">
                    <Label>CCCD/CMND</Label>
                    <Input
                      value={t.idCardNumber}
                      onChange={(e) => updateTenant(t.key, { idCardNumber: e.target.value })}
                    />
                  </div>
                  <div className="flex items-end justify-between gap-2">
                    <label className="flex items-center gap-2 text-sm">
                      <input
                        type="radio"
                        name="primary"
                        checked={t.isLandlordClient}
                        onChange={() => setPrimary(t.key)}
                      />
                      Người thuê chính
                    </label>
                    <Button variant="ghost" size="icon" onClick={() => removeTenant(t.key)}>
                      <Trash2 />
                    </Button>
                  </div>
                </div>
              ))}
            </>
          )}

          {step === 2 &&
            (roomServices.isLoading ? (
              <p className="text-sm text-muted-foreground">Đang tải dịch vụ...</p>
            ) : services.length === 0 ? (
              <p className="text-sm text-muted-foreground">Không có dịch vụ nào.</p>
            ) : (
              services.map((s) => (
                <div key={s.key} className="grid items-end gap-2 rounded-md border p-3 sm:grid-cols-[1fr_160px_auto]">
                  <div>
                    <div className="font-medium">{s.name}</div>
                    <div className="text-xs text-muted-foreground">
                      {serviceCalculationMethodInfo[s.calculationMethod]?.label}
                    </div>
                  </div>
                  <div className="space-y-1">
                    <Label>Đơn giá (đ)</Label>
                    <Input
                      type="number"
                      min={0}
                      value={s.price}
                      onChange={(e) => updateService(s.key, { price: e.target.value })}
                    />
                  </div>
                  <div className="flex items-center gap-2">
                    <Switch checked={s.isEnabled} onCheckedChange={(c) => updateService(s.key, { isEnabled: c })} />
                    <span className="text-sm">Áp dụng</span>
                  </div>
                </div>
              ))
            ))}

          {step === 3 && (
            <div className="grid gap-4 sm:grid-cols-2">
              <div className="space-y-1">
                <Label>Ngày bắt đầu *</Label>
                <Input type="date" value={terms.startDate} onChange={(e) => setTerm('startDate', e.target.value)} />
              </div>
              <div className="space-y-1">
                <Label>Ngày kết thúc</Label>
                <Input type="date" value={terms.endDate} onChange={(e) => setTerm('endDate', e.target.value)} />
              </div>
              <div className="space-y-1">
                <Label>Giá thuê (đ) *</Label>
                <Input
                  type="number"
                  min={0}
                  value={terms.rentAmountAgreed}
                  onChange={(e) => setTerm('rentAmountAgreed', e.target.value)}
                />
              </div>
              <div className="space-y-1">
                <Label>Tiền cọc (đ)</Label>
                <Input
                  type="number"
                  min={0}
                  value={terms.depositAmountPaid}
                  onChange={(e) => setTerm('depositAmountPaid', e.target.value)}
                />
              </div>
              <div className="space-y-1">
                <Label>Ngày thanh toán hằng tháng (1-31) *</Label>
                <Input
                  type="number"
                  min={1}
                  max={31}
                  value={terms.paymentDueDay}
                  onChange={(e) => setTerm('paymentDueDay', e.target.value)}
                />
              </div>
              <div className="space-y-1">
                <Label>Số người ở cùng</Label>
                <Input
                  type="number"
                  min={0}
                  value={terms.partnerClientCount}
                  onChange={(e) => setTerm('partnerClientCount', e.target.value)}
                />
              </div>
              <div className="space-y-1 sm:col-span-2">
                <Label>Link bản scan hợp đồng</Label>
                <Input value={terms.contractScanURL} onChange={(e) => setTerm('contractScanURL', e.target.value)} />
              </div>
              <div className="flex items-center gap-2">
                <Switch checked={terms.isPrepaidRoom} onCheckedChange={(c) => setTerm('isPrepaidRoom', c)} />
                <Label>Phòng trả trước</Label>
              </div>
              <div className="flex items-center gap-2">
                <Checkbox
                  id="carry"
                  checked={terms.carryDebtToNextInvoice}
                  onCheckedChange={(c) => setTerm('carryDebtToNextInvoice', c === true)}
                />
                <Label htmlFor="carry">Ghi nợ vào hóa đơn sau</Label>
              </div>
              <div className="space-y-1 sm:col-span-2">
                <Label>Ghi chú</Label>
                <Textarea value={terms.notes} onChange={(e) => setTerm('notes', e.target.value)} />
              </div>
            </div>
          )}

          {step === 4 && (
            <dl className="grid gap-x-6 gap-y-2 text-sm sm:grid-cols-2">
              <div>
                <dt className="text-muted-foreground">Phòng</dt>
                <dd className="font-medium">{roomLabel}</dd>
              </div>
              <div>
                <dt className="text-muted-foreground">Thời hạn</dt>
                <dd className="font-medium">
                  {formatDate(terms.startDate)} - {terms.endDate ? formatDate(terms.endDate) : 'Không thời hạn'}
                </dd>
              </div>
              <div>
                <dt className="text-muted-foreground">Giá thuê</dt>
                <dd className="font-medium">{formatMoney(Number(terms.rentAmountAgreed))}</dd>
              </div>
              <div>
                <dt className="text-muted-foreground">Tiền cọc</dt>
                <dd className="font-medium">{formatMoney(Number(terms.depositAmountPaid || 0))}</dd>
              </div>
              <div>
                <dt className="text-muted-foreground">Ngày thanh toán hằng tháng</dt>
                <dd className="font-medium">{terms.paymentDueDay}</dd>
              </div>
              <div>
                <dt className="text-muted-foreground">Người thuê</dt>
                <dd className="font-medium">
                  {tenants.map((t) => `${t.fullName}${t.isLandlordClient ? ' (chính)' : ''}`).join(', ')}
                </dd>
              </div>
              <div className="sm:col-span-2">
                <dt className="text-muted-foreground">Dịch vụ áp dụng</dt>
                <dd className="font-medium">
                  {services
                    .filter((s) => s.isEnabled)
                    .map((s) => `${s.name} (${formatMoney(Number(s.price))})`)
                    .join(', ') || 'Không có'}
                </dd>
              </div>
            </dl>
          )}

          {stepError && <p className="text-sm text-destructive">{stepError}</p>}
          {serverError && (
            <div className="rounded-md border border-destructive/50 bg-destructive/5 p-3 text-sm text-destructive">
              <p className="font-medium">{errorMessage(serverError)}</p>
              {serverFieldErrors.length > 0 && (
                <ul className="mt-1 list-disc pl-5">
                  {serverFieldErrors.map((e) => (
                    <li key={e}>{e}</li>
                  ))}
                </ul>
              )}
            </div>
          )}

          <div className="flex justify-between pt-2">
            <Button
              variant="outline"
              disabled={step === 0 || submit.isPending}
              onClick={() => {
                setStepError('')
                setStep(step - 1)
              }}
            >
              Quay lại
            </Button>
            {step < STEPS.length - 1 ? (
              <Button onClick={next}>Tiếp tục</Button>
            ) : (
              <Button
                disabled={submit.isPending}
                onClick={() => {
                  setServerError(null)
                  submit.mutate()
                }}
              >
                {submit.isPending ? 'Đang xử lý...' : 'Tạo hợp đồng'}
              </Button>
            )}
          </div>
        </CardContent>
      </Card>
    </div>
  )
}
