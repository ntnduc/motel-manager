import type { DateTimeString, Guid } from './common'

export interface JobRunDto {
  id: Guid
  jobName: string
  startedAt: DateTimeString
  finishedAt: DateTimeString | null
  status: 'SUCCESS' | 'FAILED' | (string & {})
  summary: Record<string, unknown> | null
  error: string | null
}
