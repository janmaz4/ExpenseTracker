import { StrictMode, useEffect, useState } from 'react'
import { createRoot } from 'react-dom/client'
import { session } from './api'
import { AuthPage } from './components/AuthPage'
import { Dashboard } from './components/Dashboard'
import './styles.css'

function App() {
  const [loggedIn, setLoggedIn] = useState(session.isActive)
  useEffect(() => session.onEnd(() => setLoggedIn(false)), [])

  function logIn(token: string) {
    session.start(token)
    setLoggedIn(true)
  }

  return loggedIn ? <Dashboard /> : <AuthPage onLogin={logIn} />
}

createRoot(document.getElementById('root')!).render(<StrictMode><App /></StrictMode>)
