import { useEffect } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Form, FormControl, FormField, FormItem, FormLabel, FormMessage } from '@/components/ui/form'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { Switch } from '@/components/ui/switch'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { api } from '@/lib/api'
import { handleFormError } from '@/lib/errors'
import { roomStatusInfo } from '@/lib/labels'
import { useProperty } from '@/context/PropertyContext'
import type { RoomDto, RoomRequest } from '@/types/room'
import type { RoomStatus } from '@/types/common'

// Numeric inputs are kept as strings in the form and converted on submit.
const optNum = (label: string, min = 0, max?: number) =>
  z
    .string()
    .trim()
    .refine((v) => v === '' || (!Number.isNaN(Number(v)) && Number(v) >= min), `${label} không hợp lệ`)
    .refine((v) => v === '' || max === undefined || Number(v) <= max, `${label} không hợp lệ`)

const schema = z.object({
  propertyId: z.string().min(1, 'Vui lòng chọn tài sản'),
  name: z.string().trim().min(1, 'Vui lòng nhập tên phòng'),
  area: optNum('Diện tích'),
  rentAmount: z.string().trim().min(1, 'Vui lòng nhập giá thuê').pipe(optNum('Giá thuê')),
  defaultDepositAmount: optNum('Tiền cọc'),
  maxOccupancy: optNum('Số người tối đa', 1),
  floor: optNum('Tầng', 0),
  defaultPaymentDueDay: optNum('Ngày đến hạn', 1, 31),
  description: z.string(),
  isPrepaidRoom: z.boolean(),
  status: z.string(),
})
type FormValues = z.infer<typeof schema>

const MANUAL_STATUSES: RoomStatus[] = ['AVAILABLE', 'MAINTENANCE', 'UNAVAILABLE']
const num = (v: string) => (v.trim() === '' ? null : Number(v))

const toValues = (room: RoomDto | null, defaultPropertyId?: string): FormValues => ({
  propertyId: room?.propertyId ?? defaultPropertyId ?? '',
  name: room?.name ?? '',
  area: room?.area?.toString() ?? '',
  rentAmount: room?.rentAmount?.toString() ?? '',
  defaultDepositAmount: room?.defaultDepositAmount?.toString() ?? '0',
  maxOccupancy: room?.maxOccupancy?.toString() ?? '',
  floor: room?.floor?.toString() ?? '',
  defaultPaymentDueDay: room?.defaultPaymentDueDay?.toString() ?? '5',
  description: room?.description ?? '',
  isPrepaidRoom: room?.isPrepaidRoom ?? false,
  status: room?.status ?? 'AVAILABLE',
})

interface Props {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** null = create */
  room: RoomDto | null
}

export default function RoomFormDialog({ open, onOpenChange, room }: Props) {
  const qc = useQueryClient()
  const { propertyId, properties } = useProperty()
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: toValues(room, propertyId) })

  useEffect(() => {
    if (open) form.reset(toValues(room, propertyId))
  }, [open, room, propertyId, form])

  const mutation = useMutation({
    mutationFn: (v: FormValues) => {
      const body: RoomRequest = {
        id: room?.id ?? null,
        propertyId: room ? room.propertyId : v.propertyId,
        name: v.name.trim(),
        area: num(v.area),
        rentAmount: Number(v.rentAmount),
        defaultDepositAmount: num(v.defaultDepositAmount) ?? 0,
        maxOccupancy: num(v.maxOccupancy),
        floor: num(v.floor),
        defaultPaymentDueDay: num(v.defaultPaymentDueDay),
        description: v.description.trim() || null,
        isPrepaidRoom: v.isPrepaidRoom,
        status: room ? (v.status as RoomStatus) : null,
      }
      return room ? api.put<RoomDto>('/rooms', body) : api.post<RoomDto>('/rooms', body)
    },
    onSuccess: () => {
      toast.success(room ? 'Đã cập nhật phòng' : 'Đã tạo phòng')
      void qc.invalidateQueries({ queryKey: ['rooms'] })
      void qc.invalidateQueries({ queryKey: ['homepage'] })
      onOpenChange(false)
    },
    onError: (err) => handleFormError(form, err),
  })

  const canEditStatus = !!room && MANUAL_STATUSES.includes(room.status)

  const textField = (name: keyof FormValues, label: string, type = 'text', inputMode?: 'numeric' | 'decimal') => (
    <FormField
      control={form.control}
      name={name}
      render={({ field }) => (
        <FormItem>
          <FormLabel>{label}</FormLabel>
          <FormControl>
            <Input type={type} inputMode={inputMode} {...field} value={String(field.value)} />
          </FormControl>
          <FormMessage />
        </FormItem>
      )}
    />
  )

  return (
    <Dialog open={open} onOpenChange={(o) => !mutation.isPending && onOpenChange(o)}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>{room ? 'Sửa phòng' : 'Thêm phòng'}</DialogTitle>
        </DialogHeader>
        <Form {...form}>
          <form onSubmit={form.handleSubmit((v) => mutation.mutate(v))} className="space-y-4">
            <FormField
              control={form.control}
              name="propertyId"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Tài sản</FormLabel>
                  <Select value={field.value} onValueChange={field.onChange} disabled={!!room}>
                    <FormControl>
                      <SelectTrigger>
                        <SelectValue placeholder="Chọn tài sản" />
                      </SelectTrigger>
                    </FormControl>
                    <SelectContent>
                      {properties.map((p) => (
                        <SelectItem key={p.value} value={p.value}>
                          {p.label}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                  <FormMessage />
                </FormItem>
              )}
            />
            {textField('name', 'Tên phòng')}
            <div className="grid gap-4 sm:grid-cols-2">
              {textField('rentAmount', 'Giá thuê (đ)', 'text', 'numeric')}
              {textField('defaultDepositAmount', 'Tiền cọc mặc định (đ)', 'text', 'numeric')}
              {textField('area', 'Diện tích (m²)', 'text', 'decimal')}
              {textField('floor', 'Tầng', 'text', 'numeric')}
              {textField('maxOccupancy', 'Số người tối đa', 'text', 'numeric')}
              {textField('defaultPaymentDueDay', 'Ngày đến hạn thanh toán (1-31)', 'text', 'numeric')}
            </div>
            {room && (
              <FormField
                control={form.control}
                name="status"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Trạng thái</FormLabel>
                    <Select value={field.value} onValueChange={field.onChange} disabled={!canEditStatus}>
                      <FormControl>
                        <SelectTrigger>
                          <SelectValue />
                        </SelectTrigger>
                      </FormControl>
                      <SelectContent>
                        {(canEditStatus ? MANUAL_STATUSES : [room.status]).map((s) => (
                          <SelectItem key={s} value={s}>
                            {roomStatusInfo[s].label}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>
                    {!canEditStatus && (
                      <p className="text-xs text-muted-foreground">Phòng đang có hợp đồng, không thể đổi trạng thái thủ công.</p>
                    )}
                    <FormMessage />
                  </FormItem>
                )}
              />
            )}
            <FormField
              control={form.control}
              name="description"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Mô tả</FormLabel>
                  <FormControl>
                    <Textarea rows={3} {...field} />
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />
            <FormField
              control={form.control}
              name="isPrepaidRoom"
              render={({ field }) => (
                <FormItem className="flex items-center justify-between rounded-md border p-3">
                  <FormLabel>Phòng trả trước</FormLabel>
                  <FormControl>
                    <Switch checked={field.value} onCheckedChange={field.onChange} />
                  </FormControl>
                </FormItem>
              )}
            />
            <DialogFooter>
              <Button type="button" variant="outline" disabled={mutation.isPending} onClick={() => onOpenChange(false)}>
                Hủy
              </Button>
              <Button type="submit" disabled={mutation.isPending}>
                {mutation.isPending ? 'Đang lưu...' : 'Lưu'}
              </Button>
            </DialogFooter>
          </form>
        </Form>
      </DialogContent>
    </Dialog>
  )
}
