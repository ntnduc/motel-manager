import { useState } from 'react'
import { useMutation, useQuery, useQueryClient, keepPreviousData } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { toast } from 'sonner'
import { Pencil, Plus, Search, Trash2 } from 'lucide-react'
import PageHeader from '@/components/PageHeader'
import ConfirmDialog from '@/components/ConfirmDialog'
import DataTablePagination from '@/components/DataTablePagination'
import EmptyState from '@/components/EmptyState'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Form, FormControl, FormField, FormItem, FormLabel, FormMessage } from '@/components/ui/form'
import { Input } from '@/components/ui/input'
import { Switch } from '@/components/ui/switch'
import { Textarea } from '@/components/ui/textarea'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { api } from '@/lib/api'
import { handleFormError } from '@/lib/errors'
import { formatDate } from '@/lib/format'
import { useDebounce } from '@/lib/useDebounce'
import type { ClientDto, ClientRequest } from '@/types/client'
import type { Paged } from '@/types/common'

const PAGE_SIZE = 20

// Rules mirror the server validator (ClientRequestValidator).
const schema = z.object({
  fullName: z.string().trim().min(1, 'Họ tên không được để trống').max(200, 'Họ tên tối đa 200 ký tự'),
  phoneNumber: z
    .string()
    .trim()
    .min(1, 'Số điện thoại không được để trống')
    .refine((v) => {
      const n = v.replace(/\D/g, '').length
      return n >= 9 && n <= 12
    }, 'Số điện thoại không hợp lệ'),
  email: z
    .string()
    .trim()
    .refine((v) => v === '' || /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(v), 'Email không hợp lệ'),
  idCardNumber: z.string().trim(),
  permanentAddress: z.string().trim(),
  dateOfBirth: z.string(),
  notes: z.string().trim(),
  isActive: z.boolean(),
})
type FormValues = z.infer<typeof schema>

const emptyValues: FormValues = {
  fullName: '',
  phoneNumber: '',
  email: '',
  idCardNumber: '',
  permanentAddress: '',
  dateOfBirth: '',
  notes: '',
  isActive: true,
}

function toFormValues(c: ClientDto): FormValues {
  return {
    fullName: c.fullName,
    phoneNumber: c.phoneNumber,
    email: c.email ?? '',
    idCardNumber: c.idCardNumber ?? '',
    permanentAddress: c.permanentAddress ?? '',
    dateOfBirth: c.dateOfBirth?.slice(0, 10) ?? '',
    notes: c.notes ?? '',
    isActive: c.isActive,
  }
}

function ClientFormDialog({
  client,
  open,
  onOpenChange,
}: {
  client: ClientDto | null
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const qc = useQueryClient()
  const form = useForm<FormValues>({
    resolver: zodResolver(schema),
    values: client ? toFormValues(client) : emptyValues,
  })

  const onSubmit = async (v: FormValues) => {
    const body: ClientRequest = {
      id: client?.id ?? null,
      fullName: v.fullName,
      phoneNumber: v.phoneNumber,
      email: v.email || null,
      idCardNumber: v.idCardNumber || null,
      permanentAddress: v.permanentAddress || null,
      dateOfBirth: v.dateOfBirth || null,
      notes: v.notes || null,
      isActive: v.isActive,
    }
    try {
      if (client) await api.put<ClientDto>('/client', body)
      else await api.post<ClientDto>('/client', body)
      toast.success(client ? 'Đã cập nhật khách thuê' : 'Đã thêm khách thuê')
      qc.invalidateQueries({ queryKey: ['client'] })
      onOpenChange(false)
    } catch (err) {
      handleFormError(form, err)
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>{client ? 'Sửa khách thuê' : 'Thêm khách thuê'}</DialogTitle>
        </DialogHeader>
        <Form {...form}>
          <form onSubmit={form.handleSubmit(onSubmit)} className="space-y-4">
            <FormField
              control={form.control}
              name="fullName"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Họ và tên</FormLabel>
                  <FormControl>
                    <Input {...field} />
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />
            <div className="grid gap-4 sm:grid-cols-2">
              <FormField
                control={form.control}
                name="phoneNumber"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Số điện thoại</FormLabel>
                    <FormControl>
                      <Input type="tel" {...field} />
                    </FormControl>
                    <FormMessage />
                  </FormItem>
                )}
              />
              <FormField
                control={form.control}
                name="email"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Email</FormLabel>
                    <FormControl>
                      <Input type="email" {...field} />
                    </FormControl>
                    <FormMessage />
                  </FormItem>
                )}
              />
              <FormField
                control={form.control}
                name="idCardNumber"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>CCCD/CMND</FormLabel>
                    <FormControl>
                      <Input {...field} />
                    </FormControl>
                    <FormMessage />
                  </FormItem>
                )}
              />
              <FormField
                control={form.control}
                name="dateOfBirth"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Ngày sinh</FormLabel>
                    <FormControl>
                      <Input type="date" {...field} />
                    </FormControl>
                    <FormMessage />
                  </FormItem>
                )}
              />
            </div>
            <FormField
              control={form.control}
              name="permanentAddress"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Địa chỉ thường trú</FormLabel>
                  <FormControl>
                    <Input {...field} />
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />
            <FormField
              control={form.control}
              name="notes"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Ghi chú</FormLabel>
                  <FormControl>
                    <Textarea rows={3} {...field} />
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />
            <FormField
              control={form.control}
              name="isActive"
              render={({ field }) => (
                <FormItem className="flex items-center gap-3 space-y-0">
                  <FormControl>
                    <Switch checked={field.value} onCheckedChange={field.onChange} />
                  </FormControl>
                  <FormLabel>Đang hoạt động</FormLabel>
                </FormItem>
              )}
            />
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
                Hủy
              </Button>
              <Button type="submit" disabled={form.formState.isSubmitting}>
                {form.formState.isSubmitting ? 'Đang lưu...' : 'Lưu'}
              </Button>
            </DialogFooter>
          </form>
        </Form>
      </DialogContent>
    </Dialog>
  )
}

export default function ClientListPage() {
  const qc = useQueryClient()
  const [search, setSearch] = useState('')
  const [offset, setOffset] = useState(0)
  const [editing, setEditing] = useState<ClientDto | null>(null)
  const [formOpen, setFormOpen] = useState(false)
  const [deleting, setDeleting] = useState<ClientDto | null>(null)
  const globalKey = useDebounce(search.trim(), 300)

  const { data, isLoading, isError, error } = useQuery({
    queryKey: ['client', 'list', globalKey, offset],
    queryFn: () =>
      api.get<Paged<ClientDto>>('/client', {
        limit: PAGE_SIZE,
        offset,
        globalKey: globalKey || undefined,
      }),
    placeholderData: keepPreviousData,
  })

  const deleteMutation = useMutation({
    mutationFn: (id: string) => api.del(`/client/${id}`),
    onSuccess: () => {
      toast.success('Đã xóa khách thuê')
      qc.invalidateQueries({ queryKey: ['client'] })
    },
  })

  const items = data?.items ?? []

  return (
    <div>
      <PageHeader
        title="Khách thuê"
        description="Quản lý danh sách khách thuê"
        actions={
          <Button
            onClick={() => {
              setEditing(null)
              setFormOpen(true)
            }}
          >
            <Plus className="mr-1 h-4 w-4" /> Thêm khách thuê
          </Button>
        }
      />
      <div className="relative mb-4 max-w-sm">
        <Search className="absolute left-3 top-2.5 h-4 w-4 text-muted-foreground" />
        <Input
          className="pl-9"
          placeholder="Tìm theo tên, số điện thoại, CCCD..."
          value={search}
          onChange={(e) => {
            setSearch(e.target.value)
            setOffset(0)
          }}
        />
      </div>

      {isError ? (
        <EmptyState title="Không tải được dữ liệu" description={(error as Error).message} />
      ) : !isLoading && items.length === 0 ? (
        <EmptyState title="Chưa có khách thuê" />
      ) : (
        <>
          <div className="rounded-md border">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Họ tên</TableHead>
                  <TableHead>Số điện thoại</TableHead>
                  <TableHead className="hidden md:table-cell">Email</TableHead>
                  <TableHead className="hidden md:table-cell">CCCD/CMND</TableHead>
                  <TableHead className="hidden lg:table-cell">Ngày sinh</TableHead>
                  <TableHead>Trạng thái</TableHead>
                  <TableHead className="w-24 text-right">Thao tác</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {isLoading ? (
                  <TableRow>
                    <TableCell colSpan={7} className="py-8 text-center text-muted-foreground">
                      Đang tải...
                    </TableCell>
                  </TableRow>
                ) : (
                  items.map((c) => (
                    <TableRow key={c.id}>
                      <TableCell className="font-medium">{c.fullName}</TableCell>
                      <TableCell>{c.phoneNumber}</TableCell>
                      <TableCell className="hidden md:table-cell">{c.email}</TableCell>
                      <TableCell className="hidden md:table-cell">{c.idCardNumber}</TableCell>
                      <TableCell className="hidden lg:table-cell">{formatDate(c.dateOfBirth)}</TableCell>
                      <TableCell>
                        <Badge variant={c.isActive ? 'default' : 'secondary'}>
                          {c.isActive ? 'Hoạt động' : 'Ngừng'}
                        </Badge>
                      </TableCell>
                      <TableCell className="text-right">
                        <Button
                          variant="ghost"
                          size="icon"
                          aria-label="Sửa"
                          onClick={() => {
                            setEditing(c)
                            setFormOpen(true)
                          }}
                        >
                          <Pencil className="h-4 w-4" />
                        </Button>
                        <Button variant="ghost" size="icon" aria-label="Xóa" onClick={() => setDeleting(c)}>
                          <Trash2 className="h-4 w-4 text-destructive" />
                        </Button>
                      </TableCell>
                    </TableRow>
                  ))
                )}
              </TableBody>
            </Table>
          </div>
          <DataTablePagination
            total={data?.total ?? 0}
            limit={PAGE_SIZE}
            offset={offset}
            onOffsetChange={setOffset}
          />
        </>
      )}

      <ClientFormDialog client={editing} open={formOpen} onOpenChange={setFormOpen} />
      <ConfirmDialog
        open={!!deleting}
        onOpenChange={(o) => !o && setDeleting(null)}
        title="Xóa khách thuê"
        description={`Bạn có chắc muốn xóa khách thuê "${deleting?.fullName ?? ''}"?`}
        confirmText="Xóa"
        destructive
        onConfirm={() => deleteMutation.mutateAsync(deleting!.id)}
      />
    </div>
  )
}
