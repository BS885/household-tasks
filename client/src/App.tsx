import { useEffect, useState } from 'react'
import { Link, Navigate, Route, Routes } from 'react-router-dom'
import { api } from './api/apiClient'
import { getMe } from './api/authApi'
import RequireAuth from './components/RequireAuth'
import DeleteAccountPage from './pages/DeleteAccountPage'
import ForgotPasswordPage from './pages/ForgotPasswordPage'
import LoginPage from './pages/LoginPage'
import RegisterPage from './pages/RegisterPage'
import ResetPasswordPage from './pages/ResetPasswordPage'
import SettingsPage from './pages/SettingsPage'
import { signedIn, signedOut } from './store/authSlice'
import { useAppDispatch, useAppSelector } from './store/hooks'
import './App.css'

type ServerStatus = 'בודק…' | 'תקין' | 'אין חיבור לשרת'

function Home() {
  const status = useAppSelector((state) => state.auth.status)
  const [serverStatus, setServerStatus] = useState<ServerStatus>('בודק…')

  useEffect(() => {
    api
      .get('/health')
      .then(() => setServerStatus('תקין'))
      .catch(() => setServerStatus('אין חיבור לשרת'))
  }, [])

  // Google sign-in ends on "/", so a signed-in person is sent on to the settings screen.
  // While we do not know yet (the page just loaded), show nothing instead of the welcome text.
  if (status === 'unknown') return <p className="welcome">טוען…</p>
  if (status === 'signedIn') return <Navigate to="/settings" replace />

  return (
    <main className="welcome">
      <h1>ניהול משימות הבית</h1>
      <p>מה עושים היום, ובאיזו שעה.</p>
      <p className="status">מצב השרת: {serverStatus}</p>
      <p>
        <Link to="/login">כניסה</Link> · <Link to="/register">הרשמה</Link>
      </p>
    </main>
  )
}

// Temporary page: only a title. Each one is replaced by the real screen in a later step.
function Placeholder({ title }: { title: string }) {
  return (
    <main className="welcome">
      <h1>{title}</h1>
    </main>
  )
}

export default function App() {
  const dispatch = useAppDispatch()

  // On page load, ask the server who is signed in (the cookie decides). Without this
  // the store would say "unknown" after every refresh, even for a signed-in user.
  useEffect(() => {
    getMe()
      .then((account) => dispatch(signedIn(account)))
      .catch(() => dispatch(signedOut()))
  }, [dispatch])

  return (
    <Routes>
      <Route path="/" element={<Home />} />
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route path="/forgot-password" element={<ForgotPasswordPage />} />
      <Route path="/reset-password" element={<ResetPasswordPage />} />
      <Route path="/settings" element={<RequireAuth><SettingsPage /></RequireAuth>} />
      <Route path="/delete-account" element={<RequireAuth><DeleteAccountPage /></RequireAuth>} />
      <Route path="*" element={<Placeholder title="הדף לא נמצא" />} />
    </Routes>
  )
}
