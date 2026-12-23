import type { ReactNode } from 'react'
import { Navigate } from 'react-router-dom'
import { useAppSelector } from '../store/hooks'

// Wraps a page that only a signed-in user may see.
// 'unknown' means we are still asking the server, so we wait instead of bouncing to the login page.
export default function RequireAuth({ children }: { children: ReactNode }) {
  const status = useAppSelector((state) => state.auth.status)

  if (status === 'unknown') return <p className="auth-page">טוען…</p>
  if (status === 'signedOut') return <Navigate to="/login" replace />
  return children
}
