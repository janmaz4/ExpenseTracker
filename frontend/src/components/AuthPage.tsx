import { useState, type FormEvent } from 'react'
import { api, describeError } from '../api'
import { GoogleButton } from './GoogleButton'

type View = 'login' | 'register' | 'forgot' | 'reset'

const TITLES: Record<View, string> = {
  login: 'Zaloguj się', register: 'Załóż konto', forgot: 'Odzyskaj hasło', reset: 'Ustaw nowe hasło',
}
const SUBMIT: Record<View, string> = {
  login: 'Zaloguj', register: 'Zarejestruj', forgot: 'Wyślij kod', reset: 'Zmień hasło',
}
const ERRORS: Record<View, Record<number, string>> = {
  login: { 401: 'Zły e-mail lub hasło.', 423: 'Za dużo nieudanych prób. Spróbuj za 15 minut albo zresetuj hasło.' },
  register: { 400: 'Sprawdź e-mail i hasło (co najmniej 8 znaków).', 409: 'Konto z tym e-mailem już istnieje.' },
  forgot: { 503: 'Nie udało się wysłać e-maila. Spróbuj później.' },
  reset: { 400: 'Kod jest błędny, zużyty albo wygasł.' },
}
const GOOGLE_ERRORS = {
  401: 'Google nie potwierdził logowania.',
  409: 'Ten e-mail jest połączony z innym kontem Google.',
  503: 'Logowanie przez Google nie jest skonfigurowane w API.',
}

export function AuthPage({ onLogin }: { onLogin: (token: string) => void }) {
  const [view, setView] = useState<View>('login')
  const [email, setEmail] = useState('')
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [code, setCode] = useState('')
  const [error, setError] = useState('')
  const [info, setInfo] = useState('')
  const [busy, setBusy] = useState(false)

  function show(next: View, message = '') {
    setView(next)
    setInfo(message)
    setError('')
    setPassword('')
  }

  async function run(action: () => Promise<void>, messages: Record<number, string>) {
    setBusy(true)
    setError('')
    try {
      await action()
    } catch (e) {
      setError(describeError(e, messages))
    } finally {
      setBusy(false)
    }
  }

  const actions: Record<View, () => Promise<void>> = {
    login: async () => onLogin((await api.login(email, password)).token),
    register: async () => {
      await api.register(email, username, password)
      onLogin((await api.login(email, password)).token)
    },
    forgot: async () => {
      await api.forgotPassword(email)
      show('reset', 'Jeśli konto istnieje, wysłaliśmy na ten adres kod ważny 30 minut.')
    },
    reset: async () => {
      await api.resetPassword(code, password)
      show('login', 'Hasło zmienione. Zaloguj się nowym hasłem.')
    },
  }

  function submit(event: FormEvent) {
    event.preventDefault()
    void run(actions[view], ERRORS[view])
  }

  const logInWithGoogle = (idToken: string) =>
    void run(async () => onLogin((await api.loginWithGoogle(idToken)).token), GOOGLE_ERRORS)

  return (
    <main className="auth">
      <section className="auth-brand">
        <Logo />
        <h1>Wydatki</h1>
        <p>Wszystkie wydatki w jednym miejscu, z podziałem na kategorie i okresy.</p>
      </section>
      <section className="auth-form">
        <form onSubmit={submit}>
          <h2>{TITLES[view]}</h2>
          {info && <p className="info" role="status">{info}</p>}
          {view !== 'reset' && (
            <label>E-mail
              <input type="email" required autoComplete="email" value={email} onChange={e => setEmail(e.target.value)} />
            </label>
          )}
          {view === 'register' && (
            <label>Nazwa użytkownika
              <input required autoComplete="nickname" value={username} onChange={e => setUsername(e.target.value)} />
            </label>
          )}
          {view === 'reset' && (
            <label>Kod z e-maila
              <input required autoComplete="one-time-code" value={code} onChange={e => setCode(e.target.value)} />
            </label>
          )}
          {view !== 'forgot' && (
            <label>{view === 'reset' ? 'Nowe hasło' : 'Hasło'}
              <input type="password" required minLength={view === 'login' ? undefined : 8} maxLength={128}
                autoComplete={view === 'login' ? 'current-password' : 'new-password'}
                value={password} onChange={e => setPassword(e.target.value)} />
            </label>
          )}
          {error && <p className="error" role="alert">{error}</p>}
          <button className="primary" disabled={busy}>{busy ? 'Chwileczkę…' : SUBMIT[view]}</button>

          {(view === 'login' || view === 'register') && (
            <>
              <div className="divider">lub</div>
              <GoogleButton onToken={logInWithGoogle} />
            </>
          )}
          <nav>
            {view === 'login'
              ? <>
                  <button type="button" className="link" onClick={() => show('register')}>Załóż konto</button>
                  <button type="button" className="link" onClick={() => show('forgot')}>Nie pamiętam hasła</button>
                </>
              : <button type="button" className="link" onClick={() => show('login')}>Wróć do logowania</button>}
          </nav>
        </form>
      </section>
    </main>
  )
}

export function Logo() {
  return (
    <svg className="logo" viewBox="0 0 32 32" aria-hidden="true">
      <path d="M14 6v12h12A12 12 0 1 1 14 6z" fill="currentColor" />
      <path d="M18 3a11 11 0 0 1 11 11H18z" fill="currentColor" opacity=".55" />
    </svg>
  )
}
