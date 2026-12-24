import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { ApiError } from '../api/apiClient'
import { deleteAccount } from '../api/accountApi'
import { messageFor } from '../api/errorMessages'
import { signedOut } from '../store/authSlice'
import { useAppDispatch } from '../store/hooks'
import './AuthPages.css'

export default function DeleteAccountPage() {
  const dispatch = useAppDispatch()
  const navigate = useNavigate()

  const [confirmEmail, setConfirmEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    setBusy(true)
    try {
      await deleteAccount(confirmEmail, password)
      // Go to the login page first, then update the store. The other order would let the guard of
      // this page send us to a plain /login before we could add the "account deleted" note.
      navigate('/login?accountDeleted=1')
      dispatch(signedOut())
    } catch (failure) {
      if (failure instanceof ApiError && failure.status === 401) {
        dispatch(signedOut()) // the session ended: the guard sends us to the login page
        return
      }
      setError(messageFor(failure))
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="auth-page">
      <h1>מחיקת חשבון</h1>

      <p className="error">
        המחיקה סופית ואי אפשר לבטל אותה. החשבון והבית שלך יימחקו, יחד עם כל הנתונים שלהם.
      </p>
      <p>
        כדאי להוריד קודם עותק של הנתונים, ממסך <Link to="/settings">ההגדרות</Link>.
      </p>

      <form onSubmit={handleSubmit}>
        <label>
          להמשך, הקלידי את כתובת המייל של החשבון
          <input
            type="email"
            autoComplete="off"
            value={confirmEmail}
            onChange={(e) => setConfirmEmail(e.target.value)}
            required
          />
        </label>
        <label>
          סיסמה (אם נכנסת עם סיסמה. אם נכנסת רק עם Google, אפשר להשאיר ריק)
          <input
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </label>

        {error && <p className="error" role="alert">{error}</p>}

        <button type="submit" className="danger-button" disabled={busy}>
          {busy ? 'מוחקת…' : 'מחיקת החשבון לצמיתות'}
        </button>
      </form>

      <p>
        <Link to="/settings">ביטול וחזרה להגדרות</Link>
      </p>
    </main>
  )
}
