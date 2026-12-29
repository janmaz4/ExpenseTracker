import type { Category } from '../api'
import { NO_FILTERS, type Filters } from '../lib/filters'
import type { Period } from '../lib/period'

interface Props { filters: Filters; categories: Category[]; period: Period; onChange: (filters: Filters) => void }

export function FiltersBar({ filters, categories, period, onChange }: Props) {
  const set = (change: Partial<Filters>) => onChange({ ...filters, ...change })
  const active = JSON.stringify(filters) !== JSON.stringify(NO_FILTERS)

  function toggleCategory(id: number) {
    const selected = filters.categoryIds
    set({ categoryIds: selected.includes(id) ? selected.filter(c => c !== id) : [...selected, id] })
  }

  return (
    <section className="card filters" aria-label="Filtry">
      <div className="filter-fields">
        <label className="grow">Słowa w opisie
          <input type="search" placeholder="np. bilet pociąg" value={filters.text} onChange={e => set({ text: e.target.value })} />
        </label>
        <fieldset>
          <legend>Cena (zł)</legend>
          <input inputMode="decimal" placeholder="od" aria-label="Cena od" value={filters.min} onChange={e => set({ min: e.target.value })} />
          <span>–</span>
          <input inputMode="decimal" placeholder="do" aria-label="Cena do" value={filters.max} onChange={e => set({ max: e.target.value })} />
        </fieldset>
        {period.from !== period.to && (
          <fieldset className="dates">
            <legend>Data w tym okresie</legend>
            <input type="date" aria-label="Data od" min={period.from} max={period.to} value={filters.from} onChange={e => set({ from: e.target.value })} />
            <span>–</span>
            <input type="date" aria-label="Data do" min={period.from} max={period.to} value={filters.to} onChange={e => set({ to: e.target.value })} />
          </fieldset>
        )}
      </div>
      <div className="chips">
        {categories.map(c => (
          <button key={c.id} className="chip" aria-pressed={filters.categoryIds.includes(c.id)} onClick={() => toggleCategory(c.id)}>
            <i style={{ background: c.color }} />{c.name}
          </button>
        ))}
        {active && <button className="link" onClick={() => onChange(NO_FILTERS)}>Wyczyść filtry</button>}
      </div>
    </section>
  )
}
