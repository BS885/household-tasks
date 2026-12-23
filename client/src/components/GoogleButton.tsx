import './GoogleButton.css'

// A plain link, not a request made with axios. The browser leaves our page and goes to Google
// through the server, so there is no response for React to read and no CSRF token is needed.
// After Google, the server sends the browser back to one of our pages.
export default function GoogleButton({ label }: { label: string }) {
  return (
    <a href="/api/auth/google/start" className="google-button">
      {label}
    </a>
  )
}
