import { describe, expect, it } from 'vitest'
import type { Category, Transaction } from '../api'
import { filterTransactions, NO_FILTERS, parseAmount, sortTransactions, summarize } from './filters'
import { countExpenses } from './format'
import { calendarDays, daysPeriod, describePeriod, lengthOf, monthPeriod, shiftPeriod, today, yearPeriod } from './period'

describe('periods', () => {
  it('handles month lengths and leap years', () => {
    expect(monthPeriod(2028, 1)).toEqual({ kind: 'month', from: '2028-02-01', to: '2028-02-29' })
    expect(monthPeriod(2026, 12).from).toBe('2027-01-01')
  })
  it('orders the days and allows one day', () => {
    expect(daysPeriod('2026-12-24', '2026-12-20')).toEqual({ kind: 'days', from: '2026-12-20', to: '2026-12-24' })
    expect(lengthOf(daysPeriod('2026-12-24'))).toBe(1)
  })
  it('moves by the same kind of period', () => {
    expect(shiftPeriod(monthPeriod(2026, 0), -1)).toEqual(monthPeriod(2025, 11))
    expect(shiftPeriod(yearPeriod(2026), 1)).toEqual(yearPeriod(2027))
    expect(shiftPeriod(daysPeriod('2026-12-30', '2026-12-31'), 1)).toEqual(daysPeriod('2027-01-01', '2027-01-02'))
  })
  it('uses the local date as today', () => {
    expect(today(new Date(2026, 11, 29, 0, 5))).toBe('2026-12-29')
    expect(today(new Date(2026, 11, 29, 23, 55))).toBe('2026-12-29')
  })
  it('shows whole weeks from Monday', () => {
    const days = calendarDays(2026, 11)
    expect(days[0]).toBe('2026-11-30')
    expect(days.at(-1)).toBe('2027-01-03')
    expect(calendarDays(2027, 1)).toHaveLength(28)
  })
  it('describes periods', () => {
    expect(describePeriod(monthPeriod(2026, 11))).toBe('grudzień 2026')
  })
})

describe('transactions', () => {
  const categories = new Map<number, Category>([
    [1, { id: 1, name: 'Jedzenie', color: '#257de0' }],
    [2, { id: 2, name: 'Transport', color: '#f47230' }],
  ])
  const make = (id: number, categoryId: number | null, amount: number, day: string, description: string): Transaction =>
    ({ id, categoryId, amount, date: `${day}T10:00:00Z`, description })
  const all = [
    make(1, 1, 30, '2026-12-01', 'Zakupy w Żabce'),
    make(2, 2, 60, '2026-12-05', 'Bilet do Łodzi'),
    make(3, 1, 10, '2026-12-10', 'Biedronka zakupy'),
  ]
  const ids = (filters: Partial<typeof NO_FILTERS>) => filterTransactions(all, { ...NO_FILTERS, ...filters }).map(t => t.id)

  it('filters by each field and by all at once', () => {
    expect(ids({})).toEqual([1, 2, 3])
    expect(ids({ categoryIds: [1] })).toEqual([1, 3])
    expect(ids({ text: 'zabce ZAKUPY' })).toEqual([1])
    expect(ids({ text: 'lodzi' })).toEqual([2])
    expect(ids({ min: '10', max: '30,00' })).toEqual([1, 3])
    expect(ids({ from: '2026-12-05', to: '2026-12-10' })).toEqual([2, 3])
    expect(ids({ categoryIds: [1], min: '20', from: '2026-12-02' })).toEqual([])
  })
  it('sorts without changing the original list', () => {
    expect(sortTransactions(all, 'amount', true, categories).map(t => t.id)).toEqual([2, 1, 3])
    expect(all[0].id).toBe(1)
  })
  it('sums by category', () => {
    expect(summarize(all, categories).map(s => [s.name, s.total, s.share, s.count]))
      .toEqual([['Transport', 60, 0.6, 1], ['Jedzenie', 40, 0.4, 2]])
  })
  it('reads amounts', () => {
    expect(['12,50', '1 200.5', '0', 'abc', '1,234', '-5', ''].map(parseAmount)).toEqual([12.5, 1200.5, 0, null, null, null, null])
  })
  it('uses Polish plural forms', () => {
    expect([1, 2, 5, 12, 22].map(countExpenses)).toEqual(['1 wydatek', '2 wydatki', '5 wydatków', '12 wydatków', '22 wydatki'])
  })
})
