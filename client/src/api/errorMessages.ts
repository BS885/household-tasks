import { ApiError } from './apiClient'

// The server sends error codes, never texts. This is where a code becomes Hebrew.
const CODE_MESSAGES: Record<string, string> = {
  EmailInvalid: 'כתובת המייל אינה תקינה.',
  PasswordInvalid: 'יש להזין סיסמה.',
  PasswordTooShort: 'הסיסמה קצרה מדי. נדרשים לפחות 10 תווים.',
  HouseholdNameRequired: 'יש להזין שם לבית.',
  HouseholdNameTooLong: 'שם הבית ארוך מדי.',
  CityTooLong: 'שם העיר ארוך מדי.',
  WindowDuplicated: 'אותו חלון זמן הופיע יותר מפעם אחת.',
  WindowStartRequired: 'בחלון זמן חסרה שעת התחלה.',
  WindowEndRequired: 'בחלון זמן חסרה שעת סיום.',
  WindowStartMustBeBeforeEnd: 'שעת ההתחלה חייבת להיות לפני שעת הסיום. חלון שעובר את חצות אינו נתמך.',
  WindowTypeInvalid: 'סוג חלון הזמן אינו תקין.',
  TimeWindowsInvalid: 'חלונות הזמן אינם תקינים.',
  ConfirmationEmailMismatch: 'כתובת המייל שהוקלדה אינה תואמת לכתובת של החשבון.',
  PasswordRequired: 'לחשבון הזה יש סיסמה. יש להקליד אותה כדי למחוק.',
  PasswordIncorrect: 'הסיסמה שגויה.',
  InvalidToken: 'קישור האיפוס אינו תקין או שפג תוקפו. אפשר לבקש קישור חדש.',
  HouseholdNameInvalid: 'יש להזין שם לבית (עד 100 תווים).',
}

export const PASSWORDS_DIFFER = 'הסיסמאות אינן זהות.'
export const LOGIN_FAILED = 'האימייל או הסיסמה שגויים, או שכתובת המייל עדיין לא אומתה.'
const TOO_MANY_REQUESTS = 'יותר מדי ניסיונות. נסי שוב בעוד כמה דקות.'
const NO_CONNECTION = 'אין חיבור לשרת. נסי שוב בעוד רגע.'
const UNKNOWN = 'משהו השתבש. נסי שוב.'

// Turns any failure into one Hebrew sentence for the screen.
// `unauthorizedMessage` is what a 401 means on this screen (on login it is a failed sign-in).
export function messageFor(error: unknown, unauthorizedMessage = UNKNOWN): string {
  if (!(error instanceof ApiError)) return UNKNOWN
  if (error.status === 0) return NO_CONNECTION
  if (error.status === 429) return TOO_MANY_REQUESTS
  if (error.status === 401) return unauthorizedMessage

  // Take the first code we know how to translate.
  for (const codes of Object.values(error.fieldCodes)) {
    for (const code of codes) {
      if (CODE_MESSAGES[code]) return CODE_MESSAGES[code]
    }
  }
  return UNKNOWN
}
