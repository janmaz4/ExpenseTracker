import { useState, type FormEvent } from 'react'
import { api, describeError, type Category } from '../api'
import { Modal } from './Modal'

interface Props { categories: Category[]; onChanged: () => Promise<void>; onClose: () => void }

export function CategoriesDialog({ categories, onChanged, onClose }: Props) {
  const [name, setName] = useState('')
  const [error, setError] = useState('')

  async function run(action: () => Promise<unknown>) {
    setError('')
    try {
      await action()
      await onChanged()
      return true
    } catch (e) {
      setError(describeError(e, { 409: 'Ta kategoria ma wydatki. Najpierw je usuń albo przenieś do innej.' }))
      return false
    }
  }

  async function add(event: FormEvent) {
    event.preventDefault()
    // The API picks a color that no other category uses.
    if (await run(() => api.addCategory(name.trim()))) setName('')
  }

  return (
    <Modal title="Kategorie" onClose={onClose}>
      <form className="add-category" onSubmit={add}>
        <input autoFocus required pattern=".*\S.*" placeholder="Nowa kategoria" aria-label="Nazwa nowej kategorii" value={name} onChange={e => setName(e.target.value)} />
        <button className="primary">Dodaj</button>
      </form>
      {error && <p className="error" role="alert">{error}</p>}
      <ul className="category-list">
        {categories.map(c => <CategoryRow key={`${c.id} ${c.name} ${c.color}`} category={c} run={run} />)}
      </ul>
      {categories.length === 0 && <p className="hint">Dodaj pierwszą kategorię, np. „Jedzenie”.</p>}
    </Modal>
  )
}

function CategoryRow({ category, run }: { category: Category; run: (action: () => Promise<unknown>) => Promise<boolean> }) {
  const [name, setName] = useState(category.name)
  const [color, setColor] = useState(category.color)
  const changed = name.trim() !== category.name || color !== category.color

  function save(event: FormEvent) {
    event.preventDefault()
    void run(() => api.updateCategory(category.id, name.trim(), color))
  }

  function remove() {
    if (confirm(`Usunąć kategorię „${category.name}”?`)) void run(() => api.deleteCategory(category.id))
  }

  return (
    <li>
      <form onSubmit={save}>
        <input type="color" value={color} aria-label={`Kolor: ${category.name}`} onChange={e => setColor(e.target.value)} />
        <input required pattern=".*\S.*" value={name} aria-label={`Nazwa: ${category.name}`} onChange={e => setName(e.target.value)} />
        <button className="secondary" disabled={!changed}>Zapisz</button>
        <button type="button" className="icon" onClick={remove} aria-label={`Usuń: ${category.name}`} title="Usuń">🗑</button>
      </form>
    </li>
  )
}
