import { useCallback, useMemo, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { useForm, useWatch, type UseFormReturn } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeft, ArrowRight, Check } from 'lucide-react'
import { toast } from 'sonner'
import { z } from 'zod'
import LocationSelect from '@/components/LocationSelect'
import PageHeader from '@/components/PageHeader'
import ServicePicker, { buildServicePayload, type ServiceRow } from '@/components/ServicePicker'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Form, FormControl, FormDescription, FormField, FormItem, FormLabel, FormMessage } from '@/components/ui/form'
import { Input } from '@/components/ui/input'
import { api } from '@/lib/api'
import { errorMessage, handleFormError } from '@/lib/errors'
import { formatMoney, formatNumber, parseMoney } from '@/lib/format'
import { cn } from '@/lib/utils'
import type { PropertyDetailDto, PropertyRequest } from '@/types/property'

const schema = z.object({
  name: z.string().trim().min(1, 'Vui lòng nhập tên tài sản').max(200, 'Tên tài sản tối đa 200 ký tự'),
  defaultRoomRent: z.number({ message: 'Giá thuê không hợp lệ' }).min(0, 'Giá thuê mặc định không hợp lệ'),
  totalRoom: z
    .number({ message: 'Tổng số phòng không hợp lệ' })
    .int('Tổng số phòng phải là số nguyên')
    .min(0, 'Tổng số phòng không hợp lệ')
    .max(1000, 'Tổng số phòng tối đa 1000'),
  numberFloor: z.number().int('Số tầng phải là số nguyên').min(1, 'Số tầng không hợp lệ').nullable(),
  paymentDate: z
    .number()
    .int('Ngày thanh toán phải là số nguyên!')
    .min(1, 'Ngày thanh toán không hợp lệ!')
    .max(31, 'Ngày thanh toán không hợp lệ!')
    .nullable(),
  address: z.string().trim().min(1, 'Vui lòng nhập địa chỉ'),
  provinceCode: z.string().nullable(),
  districtCode: z.string().nullable(),
  wardCode: z.string().nullable(),
})
type FormValues = z.infer<typeof schema>

const STEPS = ['Thông tin', 'Địa chỉ', 'Dịch vụ', 'Xem trước phòng']
const STEP_FIELDS: (keyof FormValues)[][] = [
  ['name', 'defaultRoomRent', 'totalRoom', 'numberFloor', 'paymentDate'],
  ['address', 'provinceCode', 'districtCode', 'wardCode'],
  [],
  [],
]

interface PreviewRoom {
  name: string
  floor: number | null
}

/**
 * Mirrors the backend RoomGenerator: rooms "Phòng 1..N" numbered continuously; with floors the rooms are
 * split evenly and the first (total % floors) floors get one extra room.
 */
function generateRooms(totalRoom: number, numberFloor: number | null): PreviewRoom[] {
  const rooms: PreviewRoom[] = []
  if (!(totalRoom > 0)) return rooms
  let number = 1
  if (numberFloor && numberFloor > 0) {
    const base = Math.floor(totalRoom / numberFloor)
    const remainder = totalRoom % numberFloor
    for (let floor = 1; floor <= numberFloor; floor++) {
      const count = base + (floor <= remainder ? 1 : 0)
      for (let i = 0; i < count; i++) rooms.push({ name: `Phòng ${number++}`, floor })
    }
  } else {
    for (let i = 0; i < totalRoom; i++) rooms.push({ name: `Phòng ${number++}`, floor: null })
  }
  return rooms
}

function NumberField({
  form,
  name,
  label,
  nullable,
  money,
  disabled,
  hint,
}: {
  form: UseFormReturn<FormValues>
  name: 'defaultRoomRent' | 'totalRoom' | 'numberFloor' | 'paymentDate'
  label: string
  nullable?: boolean
  money?: boolean
  disabled?: boolean
  hint?: string
}) {
  return (
    <FormField
      control={form.control}
      name={name}
      render={({ field }) => (
        <FormItem>
          <FormLabel>{label}</FormLabel>
          <FormControl>
            <Input
              inputMode="numeric"
              disabled={disabled}
              value={field.value == null ? '' : money ? formatNumber(field.value) : String(field.value)}
              onBlur={field.onBlur}
              onChange={(e) => {
                const raw = e.target.value.trim()
                if (raw === '') return field.onChange(nullable ? null : 0)
                field.onChange(money ? parseMoney(raw) : Number(raw.replace(/[^\d.-]/g, '')) || 0)
              }}
            />
          </FormControl>
          {hint && <FormDescription>{hint}</FormDescription>}
          <FormMessage />
        </FormItem>
      )}
    />
  )
}

function Wizard({ initial }: { initial?: PropertyDetailDto }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const isEdit = !!initial
  const [step, setStep] = useState(0)
  const [rows, setRows] = useState<ServiceRow[] | null>(null)

  const form = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      name: initial?.name ?? '',
      defaultRoomRent: initial?.defaultRoomRent ?? 0,
      totalRoom: initial?.totalRoom ?? 0,
      numberFloor: initial?.numberFloor ?? null,
      paymentDate: initial?.paymentDate ?? 5,
      address: initial?.address ?? '',
      provinceCode: initial?.provinceCode ?? null,
      districtCode: initial?.districtCode ?? null,
      wardCode: initial?.wardCode ?? null,
    },
  })

  const steps = isEdit ? STEPS.slice(0, 3) : STEPS
  const last = step === steps.length - 1
  const [totalRoom, numberFloor, defaultRoomRent] = useWatch({
    control: form.control,
    name: ['totalRoom', 'numberFloor', 'defaultRoomRent'],
  })
  const [provinceCode, districtCode, wardCode] = useWatch({
    control: form.control,
    name: ['provinceCode', 'districtCode', 'wardCode'],
  })
  const preview = useMemo(() => generateRooms(totalRoom, numberFloor), [totalRoom, numberFloor])
  const floorGroups = useMemo(() => {
    const m = new Map<number | null, PreviewRoom[]>()
    for (const r of preview) m.set(r.floor, [...(m.get(r.floor) ?? []), r])
    return [...m.entries()]
  }, [preview])
  const handleRows = useCallback((r: ServiceRow[]) => setRows(r), [])

  const save = useMutation({
    mutationFn: (body: PropertyRequest) =>
      isEdit ? api.put<PropertyDetailDto>('/property', body) : api.post<PropertyDetailDto>('/property', body),
  })

  const goNext = async () => {
    if (await form.trigger(STEP_FIELDS[step])) setStep(step + 1)
  }

  const submit = async (values: FormValues) => {
    if (rows?.some((r) => r.selected && !r.name.trim())) {
      setStep(2)
      toast.error('Tên dịch vụ không được để trống')
      return
    }
    const { services, removeServiceIds } = buildServicePayload(rows ?? [])
    const body: PropertyRequest = {
      id: initial?.id ?? null,
      name: values.name.trim(),
      address: values.address.trim(),
      provinceCode: values.provinceCode,
      districtCode: values.districtCode,
      wardCode: values.wardCode,
      latitude: initial?.latitude ?? null,
      longitude: initial?.longitude ?? null,
      defaultRoomRent: values.defaultRoomRent,
      numberFloor: values.numberFloor,
      totalRoom: values.totalRoom,
      paymentDate: values.paymentDate,
      services,
      removeServiceIds,
    }
    try {
      const saved = await save.mutateAsync(body)
      toast.success(isEdit ? 'Đã cập nhật tài sản' : 'Đã tạo tài sản')
      await queryClient.invalidateQueries({ queryKey: ['property'] })
      void queryClient.invalidateQueries({ queryKey: ['rooms'] })
      navigate(`/properties/${saved.id}`)
    } catch (err) {
      handleFormError(form, err)
      // Jump to the first step holding a field the server complained about.
      const bad = STEP_FIELDS.findIndex((fields) => fields.some((f) => form.getFieldState(f).error))
      if (bad >= 0) setStep(bad)
    }
  }

  return (
    <div className="mx-auto max-w-3xl">
      <PageHeader title={isEdit ? 'Sửa tài sản' : 'Thêm tài sản'} />
      <ol className="mb-6 flex flex-wrap gap-2">
        {steps.map((label, i) => (
          <li
            key={label}
            className={cn(
              'flex items-center gap-2 rounded-full border px-3 py-1 text-sm',
              i === step && 'border-primary bg-primary text-primary-foreground',
              i < step && 'text-muted-foreground',
            )}
          >
            <span className="font-semibold">{i < step ? <Check className="h-3 w-3" /> : i + 1}</span>
            {label}
          </li>
        ))}
      </ol>

      <Form {...form}>
        <form
          onSubmit={(e) => {
            e.preventDefault()
            // Enter must not submit early; only the final step's button submits.
          }}
          className="space-y-6"
        >
          <Card>
            <CardHeader>
              <CardTitle>{steps[step]}</CardTitle>
            </CardHeader>
            <CardContent>
              <div className={cn('space-y-4', step !== 0 && 'hidden')}>
                <FormField
                  control={form.control}
                  name="name"
                  render={({ field }) => (
                    <FormItem>
                      <FormLabel>Tên tài sản</FormLabel>
                      <FormControl>
                        <Input {...field} />
                      </FormControl>
                      <FormMessage />
                    </FormItem>
                  )}
                />
                <div className="grid gap-4 sm:grid-cols-2">
                  <NumberField form={form} name="defaultRoomRent" label="Giá thuê mặc định (đ)" money />
                  <NumberField form={form} name="paymentDate" label="Ngày thanh toán hằng tháng" nullable />
                  <NumberField
                    form={form}
                    name="totalRoom"
                    label="Tổng số phòng"
                    disabled={isEdit}
                    hint={isEdit ? 'Danh sách phòng hiện có không bị thay đổi khi sửa tài sản' : undefined}
                  />
                  <NumberField form={form} name="numberFloor" label="Số tầng" nullable disabled={isEdit} />
                </div>
              </div>

              <div className={cn('space-y-4', step !== 1 && 'hidden')}>
                <FormField
                  control={form.control}
                  name="address"
                  render={({ field }) => (
                    <FormItem>
                      <FormLabel>Địa chỉ (số nhà, đường)</FormLabel>
                      <FormControl>
                        <Input {...field} />
                      </FormControl>
                      <FormMessage />
                    </FormItem>
                  )}
                />
                <LocationSelect
                  value={{ provinceCode, districtCode, wardCode }}
                  onChange={(v) => {
                    form.setValue('provinceCode', v.provinceCode ?? null, { shouldDirty: true })
                    form.setValue('districtCode', v.districtCode ?? null, { shouldDirty: true })
                    form.setValue('wardCode', v.wardCode ?? null, { shouldDirty: true })
                  }}
                />
              </div>

              <div className={cn(step !== 2 && 'hidden')}>
                <ServicePicker value={rows} onChange={handleRows} existing={initial?.services} />
              </div>

              {!isEdit && step === 3 && (
                <div className="space-y-4">
                  <p className="text-sm text-muted-foreground">
                    Hệ thống sẽ tạo {preview.length} phòng với giá thuê {formatMoney(defaultRoomRent)}.
                  </p>
                  {preview.length === 0 ? (
                    <p className="text-sm">Không tạo phòng nào. Bạn có thể thêm phòng sau.</p>
                  ) : (
                    <div className="max-h-80 space-y-3 overflow-y-auto">
                      {floorGroups.map(([floor, list]) => (
                        <div key={floor ?? 'none'}>
                          {floor !== null && (
                            <p className="mb-1 text-sm font-medium">
                              Tầng {floor} ({list.length} phòng)
                            </p>
                          )}
                          <div className="flex flex-wrap gap-2">
                            {list.map((r) => (
                              <span key={r.name} className="rounded-md border px-2 py-1 text-sm">
                                {r.name}
                              </span>
                            ))}
                          </div>
                        </div>
                      ))}
                    </div>
                  )}
                </div>
              )}
            </CardContent>
          </Card>

          <div className="flex justify-between">
            <Button
              type="button"
              variant="outline"
              onClick={() => (step === 0 ? navigate(-1) : setStep(step - 1))}
            >
              <ArrowLeft className="mr-1 h-4 w-4" /> {step === 0 ? 'Hủy' : 'Quay lại'}
            </Button>
            {last ? (
              <Button type="button" disabled={save.isPending} onClick={form.handleSubmit(submit)}>
                {save.isPending ? 'Đang lưu...' : isEdit ? 'Lưu thay đổi' : 'Tạo tài sản'}
              </Button>
            ) : (
              <Button type="button" onClick={goNext}>
                Tiếp tục <ArrowRight className="ml-1 h-4 w-4" />
              </Button>
            )}
          </div>
        </form>
      </Form>
    </div>
  )
}

export default function PropertyFormPage() {
  const { id } = useParams()
  const property = useQuery({
    queryKey: ['property', 'detail', id],
    queryFn: () => api.get<PropertyDetailDto>(`/property/${id}`),
    enabled: !!id,
  })
  if (id) {
    if (property.isLoading) return <p className="text-sm text-muted-foreground">Đang tải...</p>
    if (property.isError || !property.data) {
      return <p className="text-sm text-destructive">{errorMessage(property.error)}</p>
    }
    return <Wizard key={property.data.id} initial={property.data} />
  }
  return <Wizard />
}
