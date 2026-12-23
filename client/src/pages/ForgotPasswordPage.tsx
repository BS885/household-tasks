import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { forgotPassword } from '../api/authApi'
import { messageFor } from '../api/errorMessages'
import './AuthPages.css'

// Same answer whether or not the address has an account, so nobody can learn who has one.
const FORGOT_ACCEPTED = 'אם קיים חשבון עם הכתובת הזאת, יישלח אליו מייל לאיפוס הסיסמה.'

export default function ForgotPasswordPage() {
  const [email, setEmail] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [done, setDone] = useState(false)
  const [busy, setBusy] = useState(false)

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    setBusy(true)
    try {
      await forgotPassword(email)
      setDone(true)
    } catch (failure) {
      setError(messageFor(failure))
    } finally {
      setBusy(false)
    }
  }

  if (done) {
    return (
      <main className="auth-page">
        <h1>שכחתי סיסמה</h1>
        <p className="notice">{FORGOT_ACCEPTED}</p>
        <p>
          <Link to="/login">חזרה לכניסה</Link>
        </p>
      </main>
    )
  }

  return (
    <main className="auth-page">
      <h1>שכחתי סיסמה</h1>
      <p>נשלח אליך מייל עם קישור לבחירת סיסמה חדשה.</p>

      <form onSubmit={handleSubmit}>
        <label>
          מייל
          <input
            type="email"
            autoComplete="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            required
          />
        </label>

        {error && <p className="error" role="alert">{error}</p>}

        <button type="submit" disabled={busy}>
          {busy ? 'שולחת…' : 'שליחת קישור'}
        </button>
      </form>

      <p>
        <Link to="/login">חזרה לכניסה</Link>
      </p>
    </main>
  )
}
