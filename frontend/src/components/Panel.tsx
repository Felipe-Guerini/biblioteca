import { useEffect, useRef, type ReactNode } from 'react'

/** Painel que abre pela lateral. O <dialog> já cuida do foco e da tecla Esc. */
export function Panel({ title, open, onClose, children }: {
  title: string
  open: boolean
  onClose: () => void
  children: ReactNode
}) {
  const ref = useRef<HTMLDialogElement>(null)

  useEffect(() => {
    if (open && !ref.current?.open) ref.current?.showModal?.()
    if (!open && ref.current?.open) ref.current.close?.()
  }, [open])

  return (
    <dialog ref={ref} aria-label={title} onClose={onClose}>
      <header>
        <h3>{title}</h3>
        <button type="button" className="btn" onClick={onClose}>Fechar</button>
      </header>
      {open && children}
    </dialog>
  )
}
