import { useEffect, useRef, useState } from 'react'

interface GoogleId {
  initialize(options: { client_id: string; callback: (response: { credential: string }) => void }): void
  renderButton(parent: HTMLElement, options: Record<string, string | number>): void
}
declare global {
  interface Window { google?: { accounts: { id: GoogleId } } }
}

const CLIENT_ID = import.meta.env.VITE_GOOGLE_CLIENT_ID as string | undefined
const SCRIPT_URL = 'https://accounts.google.com/gsi/client'
let script: Promise<void> | undefined

function loadScript(): Promise<void> {
  script ??= new Promise((resolve, reject) => {
    const element = document.createElement('script')
    element.src = SCRIPT_URL
    element.onload = () => resolve()
    element.onerror = () => { script = undefined; reject(new Error('Google script failed to load')) }
    document.head.append(element)
  })
  return script
}

/** The official Google button. Calls `onToken` with an ID token that the API can verify. */
export function GoogleButton({ onToken }: { onToken: (idToken: string) => void }) {
  const container = useRef<HTMLDivElement>(null)
  const callback = useRef(onToken)
  const [failed, setFailed] = useState(false)
  useEffect(() => { callback.current = onToken })

  useEffect(() => {
    if (!CLIENT_ID) return
    loadScript().then(() => {
      if (!container.current) return
      window.google!.accounts.id.initialize({ client_id: CLIENT_ID, callback: r => callback.current(r.credential) })
      window.google!.accounts.id.renderButton(container.current, { theme: 'outline', size: 'large', width: 320, locale: 'pl' })
    }).catch(() => setFailed(true))
  }, [])

  if (!CLIENT_ID || failed) {
    return (
      <div className="google-off">
        <button type="button" className="secondary" disabled>Zaloguj przez Google</button>
        <small>{failed ? 'Nie udało się połączyć z Google.' : 'Wymaga ustawienia identyfikatora Google.'}</small>
      </div>
    )
  }
  return <div ref={container} className="google" />
}
