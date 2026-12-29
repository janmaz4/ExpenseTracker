// Days are plain 'YYYY-MM-DD' strings: they compare correctly as text and do not depend on the time zone.
export type Day = string
export type PeriodKind = 'days' | 'month' | 'year'
export interface Period { kind: PeriodKind; from: Day; to: Day }

export const MONTHS = ['styczeń', 'luty', 'marzec', 'kwiecień', 'maj', 'czerwiec', 'lipiec', 'sierpień',
  'wrzesień', 'październik', 'listopad', 'grudzień']
export const WEEKDAYS = ['pn', 'wt', 'śr', 'cz', 'pt', 'so', 'nd']

const DAY_MS = 86_400_000
const format = (date: Date): Day => date.toISOString().slice(0, 10)
const parse = (day: Day) => new Date(`${day}T00:00:00Z`)

export const yearOf = (day: Day) => Number(day.slice(0, 4))
/** Month number counted from 0. */
export const monthOf = (day: Day) => Number(day.slice(5, 7)) - 1

export function today(now = new Date()): Day {
  return format(new Date(Date.UTC(now.getFullYear(), now.getMonth(), now.getDate())))
}

export const addDays = (day: Day, count: number): Day => format(new Date(parse(day).getTime() + count * DAY_MS))

/** Number of days in the period, including the first and the last one. */
export const lengthOf = ({ from, to }: Period) => (parse(to).getTime() - parse(from).getTime()) / DAY_MS + 1

/** Period of days in any order. */
export const daysPeriod = (a: Day, b: Day = a): Period => ({ kind: 'days', from: a < b ? a : b, to: a < b ? b : a })

/** `month` may be outside 0-11: it then moves to another year. */
export const monthPeriod = (year: number, month: number): Period => ({
  kind: 'month',
  from: format(new Date(Date.UTC(year, month, 1))),
  to: format(new Date(Date.UTC(year, month + 1, 0))),
})

export const yearPeriod = (year: number): Period => ({ kind: 'year', from: `${year}-01-01`, to: `${year}-12-31` })

/** The previous (-1) or next (1) period of the same length. */
export function shiftPeriod(period: Period, direction: 1 | -1): Period {
  const year = yearOf(period.from)
  if (period.kind === 'year') return yearPeriod(year + direction)
  if (period.kind === 'month') return monthPeriod(year, monthOf(period.from) + direction)
  const offset = lengthOf(period) * direction
  return daysPeriod(addDays(period.from, offset), addDays(period.to, offset))
}

export const formatDay = (day: Day) =>
  new Intl.DateTimeFormat('pl-PL', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' }).format(parse(day))

export function describePeriod(period: Period): string {
  if (period.kind === 'year') return `${yearOf(period.from)} rok`
  if (period.kind === 'month') return `${MONTHS[monthOf(period.from)]} ${yearOf(period.from)}`
  return period.from === period.to ? formatDay(period.from) : `${formatDay(period.from)} – ${formatDay(period.to)}`
}

/** Days shown for a month: whole weeks from Monday, so also some days of the neighboring months. */
export function calendarDays(year: number, month: number): Day[] {
  const { from, to } = monthPeriod(year, month)
  const start = addDays(from, -((parse(from).getUTCDay() + 6) % 7))
  const days: Day[] = []
  for (let day = start; day <= to || days.length % 7 !== 0; day = addDays(day, 1)) days.push(day)
  return days
}
