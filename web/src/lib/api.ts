import type { ApiEnvelope, PagingParams } from '@/types/common'
import type { AuthResponse } from '@/types/auth'

const BASE_URL = '/api'

// Auth endpoints where a 401 must never trigger a refresh attempt.
const NO_REFRESH_PATHS = ['/auth/login', '/auth/register', '/auth/refresh-token']

export class ApiError extends Error {
  status: number
  code: number
  errors: unknown

  constructor(message: string, status: number, code: number, errors: unknown = null) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.errors = errors
  }
}

// ---- Access token (memory only) and auth failure hook ----

let accessToken: string | null = null
let onAuthFailure: (() => void) | null = null

export const getAccessToken = () => accessToken
export const setAccessToken = (token: string | null) => {
  accessToken = token
}
/** Registered by the auth store; called when a refresh fails. */
export const setAuthFailureHandler = (handler: (() => void) | null) => {
  onAuthFailure = handler
}

// ---- Query string ----

type QueryValue = string | number | boolean | null | undefined
export type QueryParams = Partial<PagingParams> & Record<string, unknown>

/** Builds `limit, offset, globalKey, filters[x], sort[x]` plus any extra flat params. */
export function buildQuery(params?: QueryParams): string {
  if (!params) return ''
  const sp = new URLSearchParams()
  const add = (key: string, value: unknown) => {
    if (value === null || value === undefined || value === '') return
    sp.append(key, String(value))
  }
  for (const [key, value] of Object.entries(params)) {
    if (key === 'filters' || key === 'sort') {
      for (const [field, v] of Object.entries((value ?? {}) as Record<string, QueryValue>)) {
        add(`${key}[${field}]`, v)
      }
    } else {
      add(key, value)
    }
  }
  const s = sp.toString()
  return s ? `?${s}` : ''
}

// ---- Core request ----

interface RequestOptions {
  method?: string
  params?: QueryParams
  body?: unknown
  formData?: FormData
  signal?: AbortSignal
}

async function parseEnvelope<T>(res: Response): Promise<T> {
  let envelope: ApiEnvelope<T> | null = null
  try {
    envelope = (await res.json()) as ApiEnvelope<T>
  } catch {
    envelope = null
  }
  if (!res.ok || (envelope && envelope.success === false)) {
    throw new ApiError(
      envelope?.message || `Yêu cầu thất bại (${res.status})`,
      res.status,
      envelope?.code ?? 0,
      envelope?.errors ?? null,
    )
  }
  return (envelope?.data ?? null) as T
}

async function send(path: string, opts: RequestOptions): Promise<Response> {
  const headers: Record<string, string> = { Accept: 'application/json' }
  if (accessToken) headers.Authorization = `Bearer ${accessToken}`
  let body: BodyInit | undefined
  if (opts.formData) {
    body = opts.formData // browser sets the multipart boundary
  } else if (opts.body !== undefined) {
    headers['Content-Type'] = 'application/json'
    body = JSON.stringify(opts.body)
  }
  return fetch(`${BASE_URL}${path}${buildQuery(opts.params)}`, {
    method: opts.method ?? 'GET',
    headers,
    body,
    credentials: 'include',
    signal: opts.signal,
  })
}

let refreshPromise: Promise<AuthResponse> | null = null

/** One in-flight refresh shared by all callers (the refresh token rotates, so it must not run twice). */
export function refreshAccessToken(): Promise<AuthResponse> {
  if (!refreshPromise) {
    const p = (async () => {
      const res = await send('/auth/refresh-token', { method: 'POST', body: {} })
      const data = await parseEnvelope<AuthResponse>(res)
      accessToken = data.accessToken
      return data
    })()
    refreshPromise = p
    const clear = () => {
      if (refreshPromise === p) refreshPromise = null
    }
    p.then(clear, clear)
  }
  return refreshPromise
}

async function request<T>(path: string, opts: RequestOptions = {}): Promise<T> {
  let res = await send(path, opts)
  if (res.status === 401 && !NO_REFRESH_PATHS.includes(path)) {
    try {
      await refreshAccessToken()
    } catch {
      accessToken = null
      onAuthFailure?.()
      throw new ApiError('Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại', 401, 1003)
    }
    res = await send(path, opts) // exactly one retry
    if (res.status === 401) {
      accessToken = null
      onAuthFailure?.()
    }
  }
  return parseEnvelope<T>(res)
}

export const api = {
  get: <T>(path: string, params?: QueryParams, signal?: AbortSignal) =>
    request<T>(path, { params, signal }),
  post: <T>(path: string, body?: unknown) => request<T>(path, { method: 'POST', body: body ?? {} }),
  put: <T>(path: string, body?: unknown) => request<T>(path, { method: 'PUT', body: body ?? {} }),
  patch: <T>(path: string, body?: unknown) => request<T>(path, { method: 'PATCH', body: body ?? {} }),
  del: <T>(path: string, params?: QueryParams) => request<T>(path, { method: 'DELETE', params }),
  /** Multipart upload; Content-Type is left to the browser. */
  upload: <T>(path: string, formData: FormData) => request<T>(path, { method: 'POST', formData }),
}

export const { get, post, put, patch, del, upload } = api
