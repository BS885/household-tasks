import { Link } from 'react-router-dom'
import './AuthPages.css'

// Shown when the link in the confirmation email is opened (the server redirects to
// /login?emailConfirmed=1 or =0). The server decides which one; this page only displays it.
export default function EmailConfirmedPage({ success }: { success: boolean }) {
  return (
    <main className="auth-page result-page">
      <div className={success ? 'result-icon ok' : 'result-icon bad'} aria-hidden="true">
        {success ? '✓' : '!'}
      </div>

      {success ? (
        <>
          <h1>המייל אומת בהצלחה!</h1>
          <p>החשבון שלך מוכן. אפשר להיכנס למערכת.</p>
        </>
      ) : (
        <>
          <h1>לא הצלחנו לאמת את המייל</h1>
          <p>קישור האימות אינו תקין או שפג תוקפו.</p>
        </>
      )}

      {/* A plain link to /login without the parameter opens the normal sign-in form. */}
      <Link to="/login" className="button-link">
        {success ? 'כניסה למערכת' : 'חזרה לדף הכניסה'}
      </Link>
    </main>
  )
}
