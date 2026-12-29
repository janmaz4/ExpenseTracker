import { useEffect, useRef, type ReactNode } from 'react'

interface Props { title: string; onClose: () => void; children: ReactNode }

/** The browser's own dialog: it traps focus and closes with Escape. */
export function Modal({ title, onClose, children }: Props) {
  const dialog = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    const element = dialog.current!
    element.showModal()
    return () => element.close()
  }, [])

  return (
    <dialog ref={dialog} className="modal" aria-label={title} onCancel={e => { e.preventDefault(); onClose() }}>
      <header>
        <h2>{title}</h2>
        <button className="icon" onClick={onClose} aria-label="Zamknij">✕</button>
      </header>
      {children}
    </dialog>
  )
}
