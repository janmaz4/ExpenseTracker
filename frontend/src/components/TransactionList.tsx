import { useMemo, useState } from 'react'
import type { Category, Transaction } from '../api'
import { dayOf, sortTransactions, type SortKey } from '../lib/filters'
import { formatMoney } from '../lib/format'
import { formatDay } from '../lib/period'

interface Props {
  transactions: Transaction[]
  categories: Map<number, Category>
  onEdit: (transaction: Transaction) => void
  onDelete: (transaction: Transaction) => void
}

// Drawing thousands of rows at once is slow, so the rest is shown on demand.
const PAGE_SIZE = 100
const COLUMNS: [SortKey, string][] = [['date', 'Data'], ['description', 'Opis'], ['category', 'Kategoria'], ['amount', 'Kwota']]

export function TransactionList({ transactions, categories, onEdit, onDelete }: Props) {
  const [sort, setSort] = useState<{ key: SortKey; descending: boolean }>({ key: 'date', descending: true })
  const [limit, setLimit] = useState(PAGE_SIZE)
  const sorted = useMemo(() => sortTransactions(transactions, sort.key, sort.descending, categories), [transactions, sort, categories])

  const sortBy = (key: SortKey) =>
    setSort({ key, descending: key === sort.key ? !sort.descending : key === 'date' || key === 'amount' })

  return (
    <>
      <table>
        <thead>
          <tr>
            {COLUMNS.map(([key, name]) => (
              <th key={key} className={key} aria-sort={key !== sort.key ? undefined : sort.descending ? 'descending' : 'ascending'}>
                <button onClick={() => sortBy(key)}>{name}{key === sort.key && (sort.descending ? ' ↓' : ' ↑')}</button>
              </th>
            ))}
            <th><span className="sr-only">Akcje</span></th>
          </tr>
        </thead>
        <tbody>
          {sorted.slice(0, limit).map(t => {
            const category = categories.get(t.categoryId ?? 0)
            const name = t.description || 'Bez opisu'
            return (
              <tr key={t.id}>
                <td className="date">{formatDay(dayOf(t))}</td>
                <td className="description">{name}</td>
                <td className="category"><i style={{ background: category?.color ?? '#9c9c9c' }} />{category?.name ?? 'Bez kategorii'}</td>
                <td className="amount">{formatMoney(t.amount)}</td>
                <td className="actions">
                  <button className="icon" onClick={() => onEdit(t)} aria-label={`Edytuj: ${name}`} title="Edytuj">✎</button>
                  <button className="icon" onClick={() => onDelete(t)} aria-label={`Usuń: ${name}`} title="Usuń">🗑</button>
                </td>
              </tr>
            )
          })}
        </tbody>
      </table>
      {sorted.length > limit && (
        <button className="secondary more" onClick={() => setLimit(limit + PAGE_SIZE)}>Pokaż więcej ({sorted.length - limit})</button>
      )}
    </>
  )
}
