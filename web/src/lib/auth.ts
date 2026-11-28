import { useSyncExternalStore } from 'react'
import { api, refreshAccessToken, setAccessToken, setAuthFailureHandler } from './api'
import type { AuthResponse, AuthUserDto, LoginRequest, RegisterRequest } from '@/types/auth'

export type AuthStatus = 'loading' | 'authenticated' | 'anonymous'

export interface AuthState {
  status: AuthStatus
  user: AuthUserDto | null
}

let state: AuthState = { status: 'loading', user: null }
const listeners = new Set<() => void>()

function setState(next: AuthState) {
  state = next
  listeners.forEach((l) => l())
}

export const getAuthState = () => state
export const subscribeAuth = (listener: () => void) => {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

function applySession(res: AuthResponse) {
  setAccessToken(res.accessToken)
  setState({ status: 'authenticated', user: res.user })
}

export function clearAuth() {
  setAccessToken(null)
  setState({ status: 'anonymous', user: null })
}

// A failed refresh anywhere clears the session; RequireAuth then redirects to /login.
setAuthFailureHandler(clearAuth)

let bootstrapPromise: Promise<void> | null = null

/** Restores the session on page load using the httpOnly refresh cookie. Safe to call repeatedly. */
export function bootstrapAuth(): Promise<void> {
  if (!bootstrapPromise) {
    bootstrapPromise = refreshAccessToken().then(applySession, clearAuth)
  }
  return bootstrapPromise
}

export async function login(req: LoginRequest) {
  applySession(await api.post<AuthResponse>('/auth/login', req))
}

export async function register(req: RegisterRequest) {
  applySession(await api.post<AuthResponse>('/auth/register', req))
}

export async function logout() {
  try {
    await api.post('/auth/logout')
  } catch {
    // Local sign-out proceeds even if the server call fails.
  }
  clearAuth()
}

export function updateCurrentUser(user: AuthUserDto) {
  if (state.status === 'authenticated') setState({ status: 'authenticated', user })
}

export function useAuth() {
  const s = useSyncExternalStore(subscribeAuth, getAuthState, getAuthState)
  return { ...s, isAuthenticated: s.status === 'authenticated', login, register, logout }
}
