import { useRef, useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { toast } from 'sonner'
import PageHeader from '@/components/PageHeader'
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Form, FormControl, FormField, FormItem, FormLabel, FormMessage } from '@/components/ui/form'
import { Input } from '@/components/ui/input'
import { api } from '@/lib/api'
import { updateCurrentUser } from '@/lib/auth'
import { handleFormError, toastError } from '@/lib/errors'
import { formatDate } from '@/lib/format'
import type { ChangePasswordRequest } from '@/types/auth'
import type { ProfileDto, UpdateProfileRequest } from '@/types/profile'

const MAX_AVATAR_BYTES = 5 * 1024 * 1024

const PASSWORD_MSG = 'Mật khẩu tối thiểu 8 ký tự, gồm chữ và số'

const infoSchema = z.object({
  fullName: z.string().trim().min(1, 'Họ tên không được để trống').max(200, 'Họ tên tối đa 200 ký tự'),
  email: z
    .string()
    .trim()
    .refine((v) => v === '' || /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(v), 'Email không hợp lệ'),
  phone: z.string().trim(),
})
type InfoValues = z.infer<typeof infoSchema>

const passwordSchema = z
  .object({
    currentPassword: z.string().min(1, 'Mật khẩu hiện tại không được để trống'),
    newPassword: z
      .string()
      .min(8, PASSWORD_MSG)
      .regex(/[A-Za-z]/, PASSWORD_MSG)
      .regex(/\d/, PASSWORD_MSG),
    confirmPassword: z.string(),
  })
  .refine((v) => v.newPassword === v.confirmPassword, {
    path: ['confirmPassword'],
    message: 'Mật khẩu xác nhận không khớp',
  })
type PasswordValues = z.infer<typeof passwordSchema>

function InfoForm({ profile, onSaved }: { profile: ProfileDto; onSaved: (p: ProfileDto) => void }) {
  const form = useForm<InfoValues>({
    resolver: zodResolver(infoSchema),
    values: { fullName: profile.fullName, email: profile.email ?? '', phone: profile.phone ?? '' },
  })

  const onSubmit = async (v: InfoValues) => {
    const body: UpdateProfileRequest = { fullName: v.fullName, email: v.email || null, phone: v.phone || null }
    try {
      const saved = await api.put<ProfileDto>('/profile', body)
      onSaved(saved)
      toast.success('Đã cập nhật thông tin')
    } catch (err) {
      handleFormError(form, err)
    }
  }

  return (
    <Form {...form}>
      <form onSubmit={form.handleSubmit(onSubmit)} className="space-y-4">
        <FormItem>
          <FormLabel>Tên đăng nhập</FormLabel>
          <Input value={profile.username} disabled readOnly />
        </FormItem>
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
          name="phone"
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
        <Button type="submit" disabled={form.formState.isSubmitting}>
          {form.formState.isSubmitting ? 'Đang lưu...' : 'Lưu thay đổi'}
        </Button>
      </form>
    </Form>
  )
}

function AvatarSection({ profile, onChanged }: { profile: ProfileDto; onChanged: (p: ProfileDto) => void }) {
  const inputRef = useRef<HTMLInputElement>(null)
  const [preview, setPreview] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const onFile = async (file: File | undefined) => {
    if (!file) return
    if (!file.type.startsWith('image/')) return toast.error('Vui lòng chọn tệp hình ảnh')
    if (file.size > MAX_AVATAR_BYTES) return toast.error('Ảnh đại diện tối đa 5MB')
    const url = URL.createObjectURL(file)
    setPreview(url)
    setBusy(true)
    try {
      const fd = new FormData()
      fd.append('file', file)
      onChanged(await api.upload<ProfileDto>('/profile/avatar', fd))
      toast.success('Đã cập nhật ảnh đại diện')
    } catch (err) {
      toastError(err)
    } finally {
      setBusy(false)
      setPreview(null)
      URL.revokeObjectURL(url)
      if (inputRef.current) inputRef.current.value = ''
    }
  }

  const remove = async () => {
    setBusy(true)
    try {
      onChanged(await api.del<ProfileDto>('/profile/avatar'))
      toast.success('Đã xóa ảnh đại diện')
    } catch (err) {
      toastError(err)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="flex items-center gap-4">
      <Avatar className="h-20 w-20">
        <AvatarImage src={preview ?? profile.avatarUrl ?? undefined} alt={profile.fullName} />
        <AvatarFallback className="text-xl">{profile.fullName.trim().charAt(0).toUpperCase()}</AvatarFallback>
      </Avatar>
      <div className="flex flex-wrap gap-2">
        <input
          ref={inputRef}
          type="file"
          accept="image/*"
          className="hidden"
          onChange={(e) => onFile(e.target.files?.[0])}
        />
        <Button type="button" variant="outline" disabled={busy} onClick={() => inputRef.current?.click()}>
          {busy ? 'Đang xử lý...' : 'Tải ảnh lên'}
        </Button>
        {profile.avatarFileId && (
          <Button type="button" variant="ghost" disabled={busy} onClick={remove}>
            Xóa ảnh
          </Button>
        )}
      </div>
    </div>
  )
}

function PasswordForm() {
  const form = useForm<PasswordValues>({
    resolver: zodResolver(passwordSchema),
    defaultValues: { currentPassword: '', newPassword: '', confirmPassword: '' },
  })

  const onSubmit = async (v: PasswordValues) => {
    const body: ChangePasswordRequest = v
    try {
      // The auth endpoint keeps the current session's refresh token valid.
      await api.post('/auth/change-password', body)
      toast.success('Đổi mật khẩu thành công')
      form.reset()
    } catch (err) {
      handleFormError(form, err)
    }
  }

  return (
    <Form {...form}>
      <form onSubmit={form.handleSubmit(onSubmit)} className="space-y-4">
        {(['currentPassword', 'newPassword', 'confirmPassword'] as const).map((name) => (
          <FormField
            key={name}
            control={form.control}
            name={name}
            render={({ field }) => (
              <FormItem>
                <FormLabel>
                  {name === 'currentPassword'
                    ? 'Mật khẩu hiện tại'
                    : name === 'newPassword'
                      ? 'Mật khẩu mới'
                      : 'Xác nhận mật khẩu mới'}
                </FormLabel>
                <FormControl>
                  <Input
                    type="password"
                    autoComplete={name === 'currentPassword' ? 'current-password' : 'new-password'}
                    {...field}
                  />
                </FormControl>
                <FormMessage />
              </FormItem>
            )}
          />
        ))}
        <Button type="submit" disabled={form.formState.isSubmitting}>
          {form.formState.isSubmitting ? 'Đang xử lý...' : 'Đổi mật khẩu'}
        </Button>
      </form>
    </Form>
  )
}

export default function ProfilePage() {
  const qc = useQueryClient()
  const { data: profile, isLoading, isError } = useQuery({
    queryKey: ['profile'],
    queryFn: () => api.get<ProfileDto>('/profile'),
  })

  // Keep the cached profile and the auth store (header/sidebar user) in sync.
  const sync = (p: ProfileDto) => {
    qc.setQueryData(['profile'], p)
    updateCurrentUser({ id: p.id, username: p.username, fullName: p.fullName, email: p.email, phone: p.phone })
  }

  if (isLoading) return <p className="text-muted-foreground">Đang tải...</p>
  if (isError || !profile) return <p className="text-destructive">Không tải được hồ sơ</p>

  return (
    <div>
      <PageHeader title="Hồ sơ" description={`Tham gia từ ${formatDate(profile.createdAt)}`} />
      <div className="grid max-w-5xl gap-6 lg:grid-cols-2">
        <Card>
          <CardHeader>
            <CardTitle>Thông tin cá nhân</CardTitle>
            <CardDescription>Cập nhật ảnh đại diện và thông tin liên hệ</CardDescription>
          </CardHeader>
          <CardContent className="space-y-6">
            <AvatarSection profile={profile} onChanged={sync} />
            <InfoForm profile={profile} onSaved={sync} />
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle>Đổi mật khẩu</CardTitle>
          </CardHeader>
          <CardContent>
            <PasswordForm />
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
