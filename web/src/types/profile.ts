import type { DateTimeString, Guid } from './common'

export interface ProfileDto {
  id: Guid
  username: string
  fullName: string
  email: string | null
  phone: string | null
  avatarFileId: Guid | null
  avatarUrl: string | null
  createdAt: DateTimeString
}

export interface UpdateProfileRequest {
  fullName: string
  email?: string | null
  phone?: string | null
}
