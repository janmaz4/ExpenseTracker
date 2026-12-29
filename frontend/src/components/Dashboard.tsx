import { useCallback, useEffect, useMemo, useState } from 'react'
import { api, describeError, session, type Category, type Transaction, type User } from '../api'
import { filterTransactions, NO_FILTERS, summarize } from '../lib/filters'
import { countExpenses, formatMoney, formatPercent } from '../lib/format'
import { describePeriod, monthOf, monthPeriod, today, yearOf, type Period } from '../lib/period'
import { Logo } from './AuthPage'
import { CategoriesDialog } from './CategoriesDialog'
import { FiltersBar } from './FiltersBar'
import { PeriodPicker } from './PeriodPicker'
import { PieChart, type PieUnit } from './PieChart'
import { TransactionDialog } from './TransactionDialog'
import { TransactionList } from './TransactionList'

type Dialog = { type: 'categories' } | { type: 'transaction'; transaction: Transaction | null } | null

const currentMonth = () => monthPeriod(yearOf(today()), monthOf(today()))

export function Dashboard() {
  const [user, setUser] = useState<User | null>(null)
  const [categories, setCategories] = useState<Category[]>([])
  const [period, setPeriod] = useState(currentMonth)
  const [filters, setFilters] = useState(NO_FILTERS)
  const [unit, setUnit] = useState<PieUnit>('percent')
  const [dialog, setDialog] = useState<Dialog>(null)
  const [message, setMessage] = useState('')
  const { transactions, loading, error, reload } = useTransactions(period)

  const loadCategories = useCallback(async () => setCategories(await api.categories()), [])
  useEffect(() => {
    api.me().then(setUser).catch(() => {})
    loadCategories().catch(() => {})
  }, [loadCategories])

  useEffect(() => {
    if (!message) return
    const timer = setTimeout(() => setMessage(''), 5000)
    return () => clearTimeout(timer)
  }, [message])

  const categoriesById = useMemo(() => new Map(categories.map(c => [c.id, c])), [categories])
  // The API returns one period. Everything below works on it in the browser, without further requests.
  const visible = useMemo(() => filterTransactions(transactions, filters), [transactions, filters])
  const slices = useMemo(() => summarize(visible, categoriesById), [visible, categoriesById])
  const total = slices.reduce((sum, s) => sum + s.total, 0)

  function changePeriod(next: Period) {
    setPeriod(next)
    // Dates chosen for the previous period would hide everything.
    setFilters(f => ({ ...f, from: '', to: '' }))
  }

  function handleSaved(saved: Transaction) {
    setDialog(null)
    setMessage(`Zapisano w kategorii „${categoriesById.get(saved.categoryId ?? 0)?.name ?? '?'}”.`)
    reload()
  }

  async function remove(transaction: Transaction) {
    if (!confirm(`Usunąć „${transaction.description || 'wydatek'}” (${formatMoney(transaction.amount)})?`)) return
    try {
      await api.deleteTransaction(transaction.id)
      setMessage('Usunięto wydatek.')
    } catch (e) {
      setMessage(describeError(e))
    }
    reload()
  }

  return (
    <>
      <header className="topbar">
        <div className="brand"><Logo />Wydatki</div>
        <span className="user">{user?.username}</span>
        <button className="on-dark" onClick={() => setDialog({ type: 'categories' })}>Kategorie</button>
        <button className="on-dark" onClick={session.end}>Wyloguj</button>
      </header>

      <main className="dashboard">
        <div className="toolbar">
          <PeriodPicker period={period} onChange={changePeriod} />
          <button className="primary" disabled={categories.length === 0}
            onClick={() => setDialog({ type: 'transaction', transaction: null })}>+ Dodaj wydatek</button>
        </div>

        {categories.length === 0 && !loading && (
          <p className="info">Zacznij od dodania kategorii, najlepiej co najmniej trzech.{' '}
            <button className="link" onClick={() => setDialog({ type: 'categories' })}>Dodaj kategorie</button>
          </p>
        )}
        {error && <p className="error" role="alert">{error} <button className="link" onClick={reload}>Spróbuj ponownie</button></p>}

        <FiltersBar filters={filters} categories={categories} period={period} onChange={setFilters} />

        <div className={loading ? 'content loading' : 'content'} aria-busy={loading}>
          <section className="card summary">
            <div className="card-head">
              <h2>{describePeriod(period)}</h2>
              <div className="segmented">
                <button aria-pressed={unit === 'percent'} onClick={() => setUnit('percent')}>%</button>
                <button aria-pressed={unit === 'money'} onClick={() => setUnit('money')}>zł</button>
              </div>
            </div>
            <p className="total">{formatMoney(total)}</p>
            {slices.length > 0
              ? <>
                  <PieChart slices={slices} unit={unit} />
                  <ul className="legend">
                    {slices.map(s => (
                      <li key={s.id}>
                        <i style={{ background: s.color }} /><span>{s.name}</span>
                        <b>{unit === 'percent' ? formatPercent(s.share) : formatMoney(s.total)}</b>
                      </li>
                    ))}
                  </ul>
                </>
              : <p className="empty">Brak danych do wykresu.</p>}
          </section>

          <section className="card list">
            <div className="card-head"><h2>Lista wydatków</h2><span>{countExpenses(visible.length)}</span></div>
            {visible.length > 0
              ? <TransactionList transactions={visible} categories={categoriesById}
                  onEdit={transaction => setDialog({ type: 'transaction', transaction })} onDelete={remove} />
              : <p className="empty">{transactions.length > 0 ? 'Żaden wydatek nie pasuje do filtrów.' : 'Brak wydatków w tym okresie.'}</p>}
          </section>
        </div>
      </main>

      {dialog?.type === 'categories' && (
        <CategoriesDialog categories={categories} onChanged={loadCategories} onClose={() => setDialog(null)} />
      )}
      {dialog?.type === 'transaction' && (
        <TransactionDialog transaction={dialog.transaction} categories={categories}
          defaultDay={defaultDay(period)} onClose={() => setDialog(null)} onSaved={handleSaved} />
      )}
      {message && <div className="toast" role="status">{message}</div>}
    </>
  )
}

/** Today if it is in the period, so that a new expense appears on the list. */
function defaultDay(period: Period) {
  const now = today()
  return now >= period.from && now <= period.to ? now : period.to
}

function useTransactions(period: Period) {
  const [transactions, setTransactions] = useState<Transaction[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [version, setVersion] = useState(0)
  const { from, to } = period

  useEffect(() => {
    // Cancels the previous request, so that a slow answer cannot replace a newer one.
    const controller = new AbortController()
    setLoading(true)
    api.transactions(from, to, controller.signal)
      .then(result => { setTransactions(result); setError('') })
      .catch(e => { if (!controller.signal.aborted) { setTransactions([]); setError(describeError(e)) } })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [from, to, version])

  const reload = useCallback(() => setVersion(v => v + 1), [])
  return { transactions, loading, error, reload }
}
