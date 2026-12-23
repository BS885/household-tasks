import { useEffect, useState } from 'react'
import { Route, Routes } from 'react-router-dom'
import { api } from './api/apiClient'
import { getMe } from './api/authApi'
import RequireAuth from './components/RequireAuth'
import ForgotPasswordPage from './pages/ForgotPasswordPage'
import LoginPage from './pages/LoginPage'
import RegisterPage from './pages/RegisterPage'
import ResetPasswordPage from './pages/ResetPasswordPage'
import SettingsPage from './pages/SettingsPage'
import { signedIn, signedOut } from './store/authSlice'
import { useAppDispatch } from './store/hooks'
import './App.css'

type ServerStatus = 'בודק…' | 'תקין' | 'אין חיבור לשרת'

function Home() {
  const [status, setStatus] = useState<ServerStatus>('בודק…')

  useEffect(() => {
    api
      .get('/health')
      .then(() => setStatus('תקין'))
      .catch(() => setStatus('אין חיבור לשרת'))
  }, [])

  return (
    <main className="welcome">
      <h1>ניהול משימות הבית</h1>
      <p>מה עושים היום, ובאיזו שעה.</p>
      <p className="status">מצב השרת: {status}</p>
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
      <Route path="*" element={<Placeholder title="הדף לא נמצא" />} />
    </Routes>
  )
}
