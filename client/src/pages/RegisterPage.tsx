import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { register } from '../api/authApi'
import { PASSWORDS_DIFFER, messageFor } from '../api/errorMessages'
import GoogleButton from '../components/GoogleButton'
import './AuthPages.css'

// The server answers the same way for every email, approved or not, so that nobody can
// learn who is on the list. This text must stay as neutral as that answer.
const REGISTER_ACCEPTED = 'אם הכתובת מאושרת להרשמה, יישלח אליה מייל לאימות החשבון.'

export default function RegisterPage() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [householdName, setHouseholdName] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [done, setDone] = useState(false)
  const [busy, setBusy] = useState(false)

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    // Checked here, before anything is sent: a typo should not cost a request.
    if (password !== confirmPassword) {
      setError(PASSWORDS_DIFFER)
      return
    }
    setBusy(true)
    try {
      await register(email, password, householdName)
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
        <h1>הרשמה</h1>
        <p className="notice">{REGISTER_ACCEPTED}</p>
        <p>
          <Link to="/login">לדף הכניסה</Link>
        </p>
      </main>
    )
  }

  return (
    <main className="auth-page">
      <h1>הרשמה</h1>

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
        <label>
          סיסמה (לפחות 10 תווים)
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
        <label>
          שם הבית
          <input
            type="text"
            maxLength={100}
            value={householdName}
            onChange={(e) => setHouseholdName(e.target.value)}
            required
          />
        </label>

        {error && <p className="error" role="alert">{error}</p>}

        <button type="submit" disabled={busy}>
          {busy ? 'שולחת…' : 'הרשמה'}
        </button>
      </form>

      <p className="google-divider">או</p>
      <GoogleButton label="הרשמה עם Google" />

      <p>
        יש לך חשבון? <Link to="/login">כניסה</Link>
      </p>
    </main>
  )
}
