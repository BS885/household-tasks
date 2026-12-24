import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { downloadExport } from '../api/accountApi'
import { ApiError } from '../api/apiClient'
import { logout } from '../api/authApi'
import { messageFor } from '../api/errorMessages'
import { getSettings, saveSettings, type HouseholdSettings, type WindowType } from '../api/settingsApi'
import { signedOut } from '../store/authSlice'
import { useAppDispatch } from '../store/hooks'
import './AuthPages.css'
import './SettingsPage.css'

// The four windows in the order they are shown. Saturday night has an end time only:
// it starts by itself when Shabbat ends.
const WINDOWS: { type: WindowType; label: string; hint?: string; hasStart: boolean }[] = [
  { type: 'Main', label: 'חלון ראשי', hasStart: true },
  { type: 'Evening', label: 'חלון ערב', hasStart: true },
  { type: 'FridayAndHolidayEve', label: 'חלון שישי וערב חג', hasStart: true },
  { type: 'SaturdayNight', label: 'חלון מוצאי שבת', hint: 'מתחיל בצאת השבת', hasStart: false },
]

// The form keeps times as "HH:mm" (what <input type="time"> uses). The server uses "HH:mm:ss".
type Times = { start: string; end: string }
type FormTimes = Record<WindowType, Times>

const toInput = (value: string | null) => (value ? value.slice(0, 5) : '')
const toServer = (value: string) => (value ? `${value}:00` : null)

function timesFrom(settings: HouseholdSettings): FormTimes {
  const result = {} as FormTimes
  for (const { type } of WINDOWS) {
    const found = settings.timeWindows.find((w) => w.type === type)
    result[type] = { start: toInput(found?.startTime ?? null), end: toInput(found?.endTime ?? null) }
  }
  return result
}

export default function SettingsPage() {
  const dispatch = useAppDispatch()
  const navigate = useNavigate()

  const [loaded, setLoaded] = useState(false)
  const [name, setName] = useState('')
  const [city, setCity] = useState('')
  const [times, setTimes] = useState<FormTimes | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [saved, setSaved] = useState(false)
  const [busy, setBusy] = useState(false)
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState<string | null>(null)

  function fill(settings: HouseholdSettings) {
    setName(settings.name)
    setCity(settings.city)
    setTimes(timesFrom(settings))
  }

  // If the session ended, the server answers 401: move to signed-out so the guard sends us to login.
  function handleFailure(failure: unknown) {
    if (failure instanceof ApiError && failure.status === 401) {
      dispatch(signedOut())
      return
    }
    setError(messageFor(failure))
  }

  useEffect(() => {
    getSettings()
      .then((settings) => {
        fill(settings)
        setLoaded(true)
      })
      .catch(handleFailure)
    // Runs once when the screen opens.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  function setTime(type: WindowType, part: keyof Times, value: string) {
    setSaved(false)
    setTimes((current) => (current ? { ...current, [type]: { ...current[type], [part]: value } } : current))
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    if (!times) return
    setError(null)
    setSaved(false)
    setBusy(true)
    try {
      const result = await saveSettings({
        name,
        city,
        timeWindows: WINDOWS.map(({ type, hasStart }) => ({
          type,
          startTime: hasStart ? toServer(times[type].start) : null,
          endTime: toServer(times[type].end),
        })),
      })
      fill(result) // show what the server really stored (for example, trimmed text)
      setSaved(true)
    } catch (failure) {
      handleFailure(failure)
    } finally {
      setBusy(false)
    }
  }

  async function handleExport() {
    setExportError(null)
    setExporting(true)
    try {
      await downloadExport()
    } catch (failure) {
      if (failure instanceof ApiError && failure.status === 401) {
        dispatch(signedOut())
        return
      }
      setExportError(messageFor(failure))
    } finally {
      setExporting(false)
    }
  }

  async function handleLogout() {
    try {
      await logout()
    } finally {
      dispatch(signedOut())
      navigate('/login')
    }
  }

  return (
    <main className="auth-page settings-page">
      <header className="settings-header">
        <h1>הגדרות</h1>
        <button type="button" onClick={handleLogout}>יציאה</button>
      </header>

      {!loaded && !error && <p>טוען…</p>}
      {!loaded && error && <p className="error" role="alert">{error}</p>}

      {loaded && times && (
        <form onSubmit={handleSubmit}>
          <label>
            שם הבית
            <input type="text" maxLength={100} value={name} onChange={(e) => { setName(e.target.value); setSaved(false) }} required />
          </label>
          <label>
            עיר
            <input type="text" maxLength={100} value={city} onChange={(e) => { setCity(e.target.value); setSaved(false) }} />
          </label>

          <h2>חלונות זמן</h2>
          <p>חלון שלא תמלאי יישאר ריק. אפשר למחוק חלון בניקוי שתי השעות.</p>

          {WINDOWS.map(({ type, label, hint, hasStart }) => (
            <fieldset key={type}>
              <legend>{label}</legend>
              {hint && <p className="hint">{hint}</p>}
              <div className="time-row">
                {hasStart && (
                  <label>
                    מתחיל
                    <input type="time" value={times[type].start} onChange={(e) => setTime(type, 'start', e.target.value)} />
                  </label>
                )}
                <label>
                  {hasStart ? 'מסתיים' : 'מסתיים עד'}
                  <input type="time" value={times[type].end} onChange={(e) => setTime(type, 'end', e.target.value)} />
                </label>
              </div>
            </fieldset>
          ))}

          {error && <p className="error" role="alert">{error}</p>}
          {saved && <p className="notice" role="status">ההגדרות נשמרו.</p>}

          <button type="submit" disabled={busy}>{busy ? 'שומרת…' : 'שמירה'}</button>
        </form>
      )}

      {loaded && (
        <section className="account-section">
          <h2>החשבון שלי</h2>
          <p>אפשר להוריד קובץ עם כל המידע ששמור עלייך ועל הבית.</p>
          <button type="button" onClick={handleExport} disabled={exporting}>
            {exporting ? 'מכינה…' : 'הורדת הנתונים שלי'}
          </button>
          {exportError && <p className="error" role="alert">{exportError}</p>}

          <p>
            <Link to="/delete-account">מחיקת החשבון</Link>
          </p>
        </section>
      )}
    </main>
  )
}
