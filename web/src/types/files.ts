import type { DateTimeString, Guid } from './common'

export interface FileUploadRequest {
  /** avatar | contract | property | room */
  category: string
  collectionId?: Guid
  relatedEntityType?: string
  relatedEntityId?: Guid
  propertyId?: Guid
  isPublic?: boolean
  name?: string
}

export interface FileEntryDto {
  id: Guid
  originalName: string
  fileName: string
  mimeType: string
  fileSize: number
  extension: string
  order: number
  isPublic: boolean
  collectionId: Guid | null
  category: string
  url: string
  createdAt: DateTimeString
}

export interface FileCollectionDto {
  id: Guid
  name: string
  category: string
  relatedEntityType: string | null
  relatedEntityId: Guid | null
  isPublic: boolean
  propertyId: Guid | null
  files: FileEntryDto[]
}
