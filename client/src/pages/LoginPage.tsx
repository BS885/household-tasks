import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { getMe, login } from '../api/authApi'
import { LOGIN_FAILED, messageFor } from '../api/errorMessages'
import { useAppDispatch } from '../store/hooks'
import { signedIn } from '../store/authSlice'
import GoogleButton from '../components/GoogleButton'
import EmailConfirmedPage from './EmailConfirmedPage'
import './AuthPages.css'

export default function LoginPage() {
  const dispatch = useAppDispatch()
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  // The link in the confirmation email opens /login?emailConfirmed=1 (or 0).
  const confirmed = searchParams.get('emailConfirmed')

  // The server sends the browser to /login?google=0 when Google sign-in did not finish.
  // It never says why (for example an address that is not approved), so the text is the same for all.
  const googleFailed = searchParams.get('google') === '0'

  async function handleSubmit(event: FormEvent) {
    event.preventDefault() // stop the browser from reloading the page
    setError(null)
    setBusy(true)
    try {
      await login(email, password)
      // The cookie is set now. Ask who we are, and keep the answer in the store.
      dispatch(signedIn(await getMe()))
      navigate('/settings')
    } catch (failure) {
      setError(messageFor(failure, LOGIN_FAILED))
    } finally {
      setBusy(false)
    }
  }

  // Coming from the email link: show a full result page instead of the form.
  if (confirmed === '1' || confirmed === '0') {
    return <EmailConfirmedPage success={confirmed === '1'} />
  }

  return (
    <main className="auth-page">
      <h1>כניסה</h1>

      {searchParams.get('accountDeleted') === '1' && (
        <p className="notice" role="status">החשבון והנתונים שלו נמחקו.</p>
      )}

      {googleFailed && (
        <p className="error" role="alert">
          הכניסה עם Google לא הושלמה. אפשר לנסות שוב, או להיכנס עם מייל וסיסמה.
        </p>
      )}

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
          סיסמה
          <input
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
          />
        </label>

        {error && <p className="error" role="alert">{error}</p>}

        <button type="submit" disabled={busy}>
          {busy ? 'נכנסת…' : 'כניסה'}
        </button>
      </form>

      <p className="google-divider">או</p>
      <GoogleButton label="כניסה עם Google" />

      <p>
        <Link to="/register">הרשמה</Link> · <Link to="/forgot-password">שכחתי סיסמה</Link>
      </p>
    </main>
  )
}
