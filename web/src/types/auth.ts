import type { DateTimeString, Guid } from './common'

export interface RegisterRequest {
  username: string
  password: string
  confirmPassword: string
  fullName: string
  email?: string | null
  phone?: string | null
}

export interface LoginRequest {
  username: string
  password: string
}

export interface AuthUserDto {
  id: Guid
  username: string
  fullName: string
  email: string | null
  phone: string | null
}

/** Refresh token is delivered only through the httpOnly cookie. */
export interface AuthResponse {
  accessToken: string
  accessTokenExpiresAt: DateTimeString
  user: AuthUserDto
}

export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
  confirmPassword: string
}
