import { api } from './apiClient'
import type { AccountInfo } from '../store/authSlice'

// One small function per server endpoint. Screens call these, never `api` directly.

export async function getMe(): Promise<AccountInfo> {
  const response = await api.get<AccountInfo>('/api/auth/me')
  return response.data
}

export async function login(email: string, password: string): Promise<void> {
  await api.post('/api/auth/login', { email, password })
}

export async function register(email: string, password: string, householdName: string): Promise<void> {
  await api.post('/api/auth/register', { email, password, householdName })
}

export async function logout(): Promise<void> {
  await api.post('/api/auth/logout')
}
