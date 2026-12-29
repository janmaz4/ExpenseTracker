import { useEffect, useRef, useState } from 'react'
import {
  addDays, calendarDays, daysPeriod, describePeriod, formatDay, monthOf, monthPeriod, MONTHS, shiftPeriod, today, WEEKDAYS,
  yearOf, yearPeriod, type Day, type Period, type PeriodKind,
} from '../lib/period'

interface Props { period: Period; onChange: (period: Period) => void }

const TABS: [PeriodKind, string][] = [['days', 'Dni'], ['month', 'Miesiące'], ['year', 'Lata']]

function presets(): [string, Period][] {
  const now = today()
  return [
    ['Dziś', daysPeriod(now)],
    ['Wczoraj', daysPeriod(addDays(now, -1))],
    ['Ostatnie 7 dni', daysPeriod(addDays(now, -6), now)],
    ['Ostatnie 30 dni', daysPeriod(addDays(now, -29), now)],
    ['Ten miesiąc', monthPeriod(yearOf(now), monthOf(now))],
    ['Poprzedni miesiąc', monthPeriod(yearOf(now), monthOf(now) - 1)],
    ['Ten rok', yearPeriod(yearOf(now))],
  ]
}

const isSame = (a: Period, b: Period) => a.kind === b.kind && a.from === b.from && a.to === b.to

export function PeriodPicker({ period, onChange }: Props) {
  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!open) return
    const closeOutside = (e: PointerEvent) => { if (!root.current!.contains(e.target as Node)) setOpen(false) }
    const closeOnEscape = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false) }
    document.addEventListener('pointerdown', closeOutside)
    document.addEventListener('keydown', closeOnEscape)
    return () => {
      document.removeEventListener('pointerdown', closeOutside)
      document.removeEventListener('keydown', closeOnEscape)
    }
  }, [open])

  return (
    <div className="period" ref={root}>
      <button className="icon" onClick={() => onChange(shiftPeriod(period, -1))} aria-label="Poprzedni okres">‹</button>
      <button className="period-label" onClick={() => setOpen(!open)} aria-expanded={open}>
        <CalendarIcon />{describePeriod(period)}
      </button>
      <button className="icon" onClick={() => onChange(shiftPeriod(period, 1))} aria-label="Następny okres">›</button>
      {open && <Calendar period={period} onChange={onChange} onClose={() => setOpen(false)} />}
    </div>
  )
}

function Calendar({ period, onChange, onClose }: Props & { onClose: () => void }) {
  const [tab, setTab] = useState<PeriodKind>(period.kind === 'year' ? 'year' : 'days')
  const [year, setYear] = useState(yearOf(period.to))
  const [month, setMonth] = useState(monthOf(period.to))
  // First day of a range that is waiting for its last day.
  const [start, setStart] = useState<Day | null>(null)

  function choose(next: Period) {
    onChange(next)
    onClose()
  }

  function chooseDay(day: Day) {
    if (start === null) {
      setStart(day)
      onChange(daysPeriod(day))
    } else {
      choose(daysPeriod(start, day))
    }
  }

  function move(step: number) {
    if (tab === 'days') {
      const { from } = monthPeriod(year, month + step)
      setYear(yearOf(from))
      setMonth(monthOf(from))
    } else {
      setYear(year + step * (tab === 'year' ? 12 : 1))
    }
  }

  const firstYear = year - 9
  const heading = { days: `${MONTHS[month]} ${year}`, month: `${year}`, year: `${firstYear}–${firstYear + 11}` }[tab]

  return (
    <div className="calendar" role="dialog" aria-label="Wybór okresu">
      <ul className="presets">
        {presets().map(([name, value]) => (
          <li key={name}>
            <button className={isSame(value, period) ? 'selected' : ''} onClick={() => choose(value)}>{name}</button>
          </li>
        ))}
      </ul>
      <div className="calendar-main">
        <div className="segmented">
          {TABS.map(([kind, name]) => (
            <button key={kind} aria-pressed={tab === kind} onClick={() => { setTab(kind); setStart(null) }}>{name}</button>
          ))}
        </div>
        <div className="calendar-nav">
          <button className="icon" onClick={() => move(-1)} aria-label="Wstecz">‹</button>
          <strong>{heading}</strong>
          <button className="icon" onClick={() => move(1)} aria-label="Dalej">›</button>
        </div>
        {tab === 'days' && <DayGrid year={year} month={month} period={period} start={start} onChoose={chooseDay} />}
        {tab === 'month' && (
          <div className="big-grid">
            {MONTHS.map((name, i) => {
              const value = monthPeriod(year, i)
              return <button key={name} aria-pressed={isSame(value, period)} onClick={() => choose(value)}>{name}</button>
            })}
          </div>
        )}
        {tab === 'year' && (
          <div className="big-grid">
            {Array.from({ length: 12 }, (_, i) => yearPeriod(firstYear + i)).map(value => (
              <button key={value.from} aria-pressed={isSame(value, period)} onClick={() => choose(value)}>{yearOf(value.from)}</button>
            ))}
          </div>
        )}
        {tab === 'days' && (
          <p className="hint">{start ? 'Wybierz ostatni dzień albo zamknij, aby zostawić jeden.' : 'Kliknij pierwszy dzień okresu.'}</p>
        )}
      </div>
    </div>
  )
}

interface DayGridProps { year: number; month: number; period: Period; start: Day | null; onChoose: (day: Day) => void }

function DayGrid({ year, month, period, start, onChoose }: DayGridProps) {
  const [hovered, setHovered] = useState<Day | null>(null)
  const { from, to } = start && hovered ? daysPeriod(start, hovered) : period
  const now = today()

  function classOf(day: Day) {
    return [
      'day',
      monthOf(day) !== month && 'outside',
      day >= from && day <= to && 'in-range',
      day === from && 'first',
      day === to && 'last',
      day === now && 'today',
    ].filter(Boolean).join(' ')
  }

  return (
    <div className="day-grid" onPointerLeave={() => setHovered(null)}>
      {WEEKDAYS.map(name => <span key={name} className="weekday">{name}</span>)}
      {calendarDays(year, month).map(day => (
        <button key={day} className={classOf(day)} aria-label={formatDay(day)} aria-pressed={day >= from && day <= to}
          onPointerEnter={() => setHovered(day)} onClick={() => onChoose(day)}>
          <span>{Number(day.slice(8))}</span>
        </button>
      ))}
    </div>
  )
}

function CalendarIcon() {
  return (
    <svg viewBox="0 0 20 20" width="18" height="18" fill="none" stroke="currentColor" strokeWidth="1.6" aria-hidden="true">
      <rect x="2.5" y="4" width="15" height="13.5" rx="3" /><path d="M2.5 8.5h15M6.5 2v4M13.5 2v4" strokeLinecap="round" />
    </svg>
  )
}
