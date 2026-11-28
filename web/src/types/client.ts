import type { DateOnly, DateTimeString, Guid } from './common'

export interface ClientRequest {
  id?: Guid | null
  fullName: string
  phoneNumber: string
  email?: string | null
  idCardNumber?: string | null
  permanentAddress?: string | null
  dateOfBirth?: DateOnly | null
  profilePictureURL?: string | null
  isActive?: boolean | null
  notes?: string | null
}

export interface ClientDto {
  id: Guid
  fullName: string
  phoneNumber: string
  email: string | null
  idCardNumber: string | null
  permanentAddress: string | null
  dateOfBirth: DateOnly | null
  profilePictureURL: string | null
  isActive: boolean
  notes: string | null
  createdAt: DateTimeString
}

export interface ClientComboExtra {
  phoneNumber: string
  idCardNumber: string | null
}
