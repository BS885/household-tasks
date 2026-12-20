import { useEffect, useState } from 'react'
import './App.css'

type ServerStatus = 'בודק…' | 'תקין' | 'אין חיבור לשרת'

export default function App() {
  const [status, setStatus] = useState<ServerStatus>('בודק…')

  useEffect(() => {
    fetch('/health')
      .then((r) => (r.ok ? r.text() : Promise.reject()))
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
