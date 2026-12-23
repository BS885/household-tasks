import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { resetPassword } from '../api/authApi'
import { PASSWORDS_DIFFER, messageFor } from '../api/errorMessages'
import './AuthPages.css'

// The link in the reset email opens /reset-password?userId=...&token=...
export default function ResetPasswordPage() {
  const [searchParams] = useSearchParams()
  const userId = searchParams.get('userId')
  const token = searchParams.get('token')

  const [password, setPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [done, setDone] = useState(false)
  const [busy, setBusy] = useState(false)

  // Someone opened the page without the link from the email.
  if (!userId || !token) {
    return (
      <main className="auth-page">
        <h1>איפוס סיסמה</h1>
        <p className="error">קישור האיפוס חסר או אינו שלם.</p>
        <p>
          <Link to="/forgot-password">בקשת קישור חדש</Link>
        </p>
      </main>
    )
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    if (password !== confirmPassword) {
      setError(PASSWORDS_DIFFER)
      return
    }
    setBusy(true)
    try {
      await resetPassword(userId!, token!, password)
      setDone(true)
    } catch (failure) {
      setError(messageFor(failure))
    } finally {
      setBusy(false)
    }
  }

  if (done) {
    return (
      <main className="auth-page result-page">
        <div className="result-icon ok" aria-hidden="true">✓</div>
        <h1>הסיסמה שונתה</h1>
        <p>אפשר להתחבר עם הסיסמה החדשה.</p>
        <Link to="/login" className="button-link">כניסה למערכת</Link>
      </main>
    )
  }

  return (
    <main className="auth-page">
      <h1>איפוס סיסמה</h1>

      <form onSubmit={handleSubmit}>
        <label>
          סיסמה חדשה (לפחות 10 תווים)
          <input
            type="password"
            autoComplete="new-password"
            minLength={10}
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
          />
        </label>
        <label>
          אימות סיסמה
          <input
            type="password"
            autoComplete="new-password"
            value={confirmPassword}
            onChange={(e) => setConfirmPassword(e.target.value)}
            required
          />
        </label>

        {error && <p className="error" role="alert">{error}</p>}

        <button type="submit" disabled={busy}>
          {busy ? 'שומרת…' : 'שמירת סיסמה'}
        </button>
      </form>

      {error && (
        <p>
          <Link to="/forgot-password">בקשת קישור חדש</Link>
        </p>
      )}
    </main>
  )
}
