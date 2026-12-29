import { useState, type FormEvent } from 'react'
import { api, ApiError, describeError, type Category, type Transaction } from '../api'
import { dayOf, parseAmount } from '../lib/filters'
import type { Day } from '../lib/period'
import { Modal } from './Modal'

interface Props {
  /** Transaction to edit, or null to add a new one. */
  transaction: Transaction | null
  defaultDay: Day
  categories: Category[]
  onClose: () => void
  onSaved: (transaction: Transaction) => void
}

const AUTO = 'auto'
// The API needs a few categories to choose from.
const MIN_CATEGORIES_FOR_AI = 3

export function TransactionDialog({ transaction, defaultDay, categories, onClose, onSaved }: Props) {
  const canUseAi = transaction === null && new Set(categories.map(c => c.name)).size >= MIN_CATEGORIES_FOR_AI
  const [amount, setAmount] = useState(transaction ? String(transaction.amount).replace('.', ',') : '')
  const [day, setDay] = useState(transaction ? dayOf(transaction) : defaultDay)
  const [description, setDescription] = useState(transaction?.description ?? '')
  const [category, setCategory] = useState(transaction ? String(transaction.categoryId ?? '') : canUseAi ? AUTO : '')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function save(value: number) {
    // Editing keeps the original time unless the day changes.
    const date = transaction && day === dayOf(transaction) ? transaction.date : `${day}T00:00:00Z`
    const data = { amount: value, date, description: description.trim() }
    if (transaction) return api.updateTransaction(transaction.id, data, Number(category))
    return category === AUTO ? api.addTransaction(data) : api.addTransactionManually(data, Number(category))
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    const value = parseAmount(amount)
    if (!value) {
      setError('Podaj kwotę większą od zera, np. 42,50.')
      return
    }
    setBusy(true)
    setError('')
    try {
      onSaved(await save(value))
    } catch (e) {
      if (e instanceof ApiError && e.problem.categories) {
        // AI could not decide or is unavailable: the user has to choose.
        setCategory('')
        setError(e.status === 422 ? 'AI nie umie dobrać kategorii. Wybierz ją z listy.' : 'AI jest teraz niedostępne. Wybierz kategorię z listy.')
      } else {
        setError(describeError(e))
      }
      setBusy(false)
    }
  }

  return (
    <Modal title={transaction ? 'Edytuj wydatek' : 'Nowy wydatek'} onClose={onClose}>
      <form onSubmit={submit}>
        <div className="row">
          <label>Kwota (zł)
            <input autoFocus required inputMode="decimal" placeholder="0,00" value={amount} onChange={e => setAmount(e.target.value)} />
          </label>
          <label>Data
            <input type="date" required value={day} onChange={e => setDay(e.target.value)} />
          </label>
        </div>
        <label>Opis
          <input required={category === AUTO} placeholder="np. bilet na pociąg" value={description} onChange={e => setDescription(e.target.value)} />
        </label>
        <label>Kategoria
          <select required value={category} onChange={e => setCategory(e.target.value)}>
            <option value="" disabled>Wybierz kategorię</option>
            {canUseAi && <option value={AUTO}>✨ Dobierz automatycznie (AI)</option>}
            {categories.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </label>
        {transaction === null && !canUseAi && (
          <p className="hint">Automatyczny wybór kategorii działa od {MIN_CATEGORIES_FOR_AI} kategorii.</p>
        )}
        {error && <p className="error" role="alert">{error}</p>}
        <footer>
          <button type="button" className="secondary" onClick={onClose}>Anuluj</button>
          <button className="primary" disabled={busy}>{busy ? 'Zapisuję…' : 'Zapisz'}</button>
        </footer>
      </form>
    </Modal>
  )
}
