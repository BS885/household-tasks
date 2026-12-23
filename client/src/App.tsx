import { useEffect, useState } from 'react'
import { Route, Routes } from 'react-router-dom'
import { api } from './api/apiClient'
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
  return (
    <Routes>
      <Route path="/" element={<Home />} />
      <Route path="/login" element={<Placeholder title="כניסה" />} />
      <Route path="/register" element={<Placeholder title="הרשמה" />} />
      <Route path="/reset-password" element={<Placeholder title="איפוס סיסמה" />} />
      <Route path="/settings" element={<Placeholder title="הגדרות" />} />
      <Route path="*" element={<Placeholder title="הדף לא נמצא" />} />
    </Routes>
  )
}
