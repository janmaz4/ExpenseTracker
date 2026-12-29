import type { Category, Transaction } from '../api'
import type { Day } from './period'

export type SortKey = 'date' | 'amount' | 'description' | 'category'

export interface Filters {
  categoryIds: number[]
  text: string
  min: string
  max: string
  from: Day | ''
  to: Day | ''
}

export const NO_FILTERS: Filters = { categoryIds: [], text: '', min: '', max: '', from: '', to: '' }

/** Reads an amount typed by the user, with a comma or a dot. Returns null when it is not a number. */
export function parseAmount(text: string): number | null {
  const normalized = text.replace(/\s/g, '').replace(',', '.')
  return /^\d+(\.\d{1,2})?$/.test(normalized) ? Number(normalized) : null
}

export const dayOf = (transaction: Transaction): Day => transaction.date.slice(0, 10)

// 'Łódź' and 'lodz' should match. NFD does not split 'ł', so it is replaced separately.
const normalize = (text: string) =>
  text.toLowerCase().normalize('NFD').replace(/\p{Diacritic}/gu, '').replaceAll('ł', 'l')

/** Keeps transactions that meet all filters. The description has to contain every given word. */
export function filterTransactions(transactions: Transaction[], filters: Filters): Transaction[] {
  const words = normalize(filters.text).split(/\s+/).filter(Boolean)
  const categoryIds = new Set(filters.categoryIds)
  const min = parseAmount(filters.min)
  const max = parseAmount(filters.max)
  return transactions.filter(t => {
    if (categoryIds.size > 0 && !categoryIds.has(t.categoryId ?? 0)) return false
    if (min !== null && t.amount < min) return false
    if (max !== null && t.amount > max) return false
    if (filters.from && dayOf(t) < filters.from) return false
    if (filters.to && dayOf(t) > filters.to) return false
    if (words.length === 0) return true
    const description = normalize(t.description)
    return words.every(word => description.includes(word))
  })
}

export function sortTransactions(transactions: Transaction[], key: SortKey, descending: boolean,
  categories: Map<number, Category>): Transaction[] {
  const nameOf = (t: Transaction) => categories.get(t.categoryId ?? 0)?.name ?? ''
  const compare: Record<SortKey, (a: Transaction, b: Transaction) => number> = {
    date: (a, b) => a.date.localeCompare(b.date),
    amount: (a, b) => a.amount - b.amount,
    description: (a, b) => a.description.localeCompare(b.description, 'pl'),
    category: (a, b) => nameOf(a).localeCompare(nameOf(b), 'pl'),
  }
  const direction = descending ? -1 : 1
  return transactions.toSorted((a, b) => direction * (compare[key](a, b) || a.id - b.id))
}

export interface Slice { id: number; name: string; color: string; total: number; count: number; share: number }

/** Sums amounts by category, largest first. */
export function summarize(transactions: Transaction[], categories: Map<number, Category>): Slice[] {
  const slices = new Map<number, Slice>()
  let sum = 0
  for (const t of transactions) {
    const id = t.categoryId ?? 0
    const { name, color } = categories.get(id) ?? { name: 'Bez kategorii', color: '#9c9c9c' }
    const slice = slices.get(id) ?? { id, name, color, total: 0, count: 0, share: 0 }
    slice.total += t.amount
    slice.count++
    sum += t.amount
    slices.set(id, slice)
  }
  return [...slices.values()]
    .map(s => ({ ...s, share: sum > 0 ? s.total / sum : 0 }))
    .sort((a, b) => b.total - a.total)
}
